use std::{sync::mpsc, time::Duration};

use eframe::egui;

use crate::Cx;

#[expect(clippy::type_complexity)]
pub struct Threadling<ThreadCx, UiCx> {
    send: mpsc::Sender<
        Box<
            dyn Send
                + FnOnce(
                    &mpsc::Sender<Box<dyn FnOnce(&mut UiCx, &mut Cx<'_>) + Send>>,
                    &mut bool,
                    &mut ThreadCx,
                ) -> bool,
        >,
    >,
    recv: mpsc::Receiver<Box<dyn FnOnce(&mut UiCx, &mut Cx<'_>) + Send>>,
    thread: std::thread::JoinHandle<()>,
}

pub enum IdleResult {
    LoopImmediately,
    WaitForNextEvent,
    WaitWithTimeout(Duration),
}

impl<ThreadCx: 'static, UiCx: 'static> Threadling<ThreadCx, UiCx> {
    pub fn new<UiIdle: Send + 'static>(
        waker: egui::Context,
        icx: impl FnOnce() -> anyhow::Result<ThreadCx> + Send + 'static,
        mut idle: impl FnMut(&mut ThreadCx) -> anyhow::Result<(Option<UiIdle>, IdleResult)>
        + Send
        + 'static,
        ui_idle: impl FnOnce(&mut UiCx, &mut Cx, UiIdle) + Send + Clone + 'static,
    ) -> Self {
        let (send, trecv) = mpsc::channel::<
            Box<
                dyn Send
                    + FnOnce(
                        &mpsc::Sender<Box<dyn FnOnce(&mut UiCx, &mut Cx<'_>) + Send>>,
                        &mut bool,
                        &mut ThreadCx,
                    ) -> bool,
            >,
        >();
        let (tsend, recv) = mpsc::channel::<Box<dyn FnOnce(&mut UiCx, &mut Cx<'_>) + Send>>();
        let thread = std::thread::spawn(move || {
            let mut cx = match icx() {
                Ok(cx) => cx,
                Err(e) => {
                    let _ = tsend.send(Box::new(|_, cx| {
                        cx.perr(e);
                    }));
                    waker.request_repaint();
                    return;
                }
            };
            let mut sent = false;
            'outer: loop {
                'inner: loop {
                    match trecv.try_recv() {
                        Ok(f) => {
                            if !f(&tsend, &mut sent, &mut cx) {
                                break 'outer;
                            }
                        }
                        Err(mpsc::TryRecvError::Empty) => break 'inner,
                        Err(mpsc::TryRecvError::Disconnected) => break 'outer,
                    }
                }
                match idle(&mut cx) {
                    Ok((ui_res, idle_res)) => {
                        if let Some(ui_res) = ui_res {
                            let ui_idle2 = ui_idle.clone();
                            if tsend
                                .send(Box::new(move |uicx, cx| ui_idle2(uicx, cx, ui_res)))
                                .is_err()
                            {
                                break;
                            }
                            sent = true;
                        }
                        if sent {
                            waker.request_repaint();
                            sent = false;
                        }
                        match idle_res {
                            IdleResult::LoopImmediately => (),
                            IdleResult::WaitForNextEvent => match trecv.recv() {
                                Ok(f) => {
                                    if !f(&tsend, &mut sent, &mut cx) {
                                        break;
                                    }
                                }
                                Err(mpsc::RecvError) => break,
                            },
                            IdleResult::WaitWithTimeout(timeout) => {
                                match trecv.recv_timeout(timeout) {
                                    Ok(f) => {
                                        if !f(&tsend, &mut sent, &mut cx) {
                                            break;
                                        }
                                    }
                                    Err(mpsc::RecvTimeoutError::Timeout) => (),
                                    Err(mpsc::RecvTimeoutError::Disconnected) => break,
                                }
                            }
                        }
                    }
                    Err(e) => {
                        let _ = tsend.send(Box::new(move |_, cx| cx.perr(e)));
                        waker.request_repaint();
                        break;
                    }
                }
            }
        });
        Self { send, recv, thread }
    }

    pub fn interact<T: Send + 'static>(
        &self,
        thread: impl FnOnce(&mut ThreadCx) -> anyhow::Result<T> + Send + 'static,
        ui: impl FnOnce(&mut UiCx, &mut Cx, T) + Send + 'static,
    ) {
        self.send
            .send(Box::new(move |send, sent, cx| {
                let res = thread(cx);
                *sent = true;
                send.send(Box::new(move |uicx, cx| match res {
                    Ok(res) => ui(uicx, cx, res),
                    Err(e) => cx.perr(e),
                }))
                .is_ok()
            }))
            .unwrap()
    }

    pub fn oneshot(&self, thread: impl FnOnce(&mut ThreadCx) + Send + 'static) {
        self.send
            .send(Box::new(move |_, _, cx| {
                thread(cx);
                true
            }))
            .unwrap()
    }

    pub fn pump(&self, uicx: &mut UiCx, cx: &mut Cx<'_>) {
        loop {
            match self.recv.try_recv() {
                Ok(f) => f(uicx, cx),
                Err(mpsc::TryRecvError::Empty) => (),
                Err(mpsc::TryRecvError::Disconnected) => (),
            }
        }
    }

    pub fn join(self) {
        drop(self.send);
        drop(self.recv);
        self.thread.join().unwrap()
    }
}
