mod camera;
#[allow(non_camel_case_types, dead_code)]
mod libqhyccd;
mod threadling;

use eframe::egui::{self, TextureOptions};

use crate::camera::{Camera, QhyccdScanner};

fn main() {
    env_logger::init();
    let options = eframe::NativeOptions::default();
    let res = eframe::run_native(
        "scopie",
        options,
        Box::new(|cc| Ok(Box::new(Scopie::new(cc)))),
    );
    match res {
        Ok(()) => (),
        Err(e) => eprintln!("error running eframe: {e}"),
    }
}

#[derive(Eq, PartialEq)]
enum Tab {
    Scanner,
    Camera(usize),
    Debug,
}

struct Scopie {
    err: String,
    selected_tab: Tab,
    scanner: QhyccdScanner,
    cameras: Vec<Camera>,
    debug: CroppableImage,
}

impl Scopie {
    fn new(cc: &eframe::CreationContext<'_>) -> Self {
        egui_extras::install_image_loaders(&cc.egui_ctx);
        let debug = CroppableImage {
            scene_rect: egui::Rect::ZERO,
            url: Some("file:///home/khyperia/me/scopie/telescope.2019-11-21.19-39-54.png"),
            texture: None,
        };
        Self {
            err: String::new(),
            selected_tab: Tab::Scanner,
            scanner: QhyccdScanner::new(),
            cameras: vec![],
            debug,
        }
    }
}

impl eframe::App for Scopie {
    fn logic(&mut self, ctx: &egui::Context, frame: &mut eframe::Frame) {
        let mut cx = Cx {
            frame,
            err: &mut self.err,
        };
        for camera in &mut self.cameras {
            camera.logic(ctx, &mut cx);
        }
    }

    fn ui(&mut self, ui: &mut egui::Ui, frame: &mut eframe::Frame) {
        egui::CentralPanel::default().show(ui, |ui| {
            ui.horizontal(|ui| {
                ui.selectable_value(&mut self.selected_tab, Tab::Scanner, "scanner");
                for i in 0..self.cameras.len() {
                    ui.selectable_value(
                        &mut self.selected_tab,
                        Tab::Camera(i),
                        format!("camera {i}"),
                    );
                }
                ui.selectable_value(&mut self.selected_tab, Tab::Debug, "debug");
            });
            ui.separator();
            let mut cx = Cx {
                frame,
                err: &mut self.err,
            };
            match self.selected_tab {
                Tab::Scanner => self.scanner.ui(ui, &mut cx, &mut self.cameras),
                Tab::Camera(i) => match self.cameras.get_mut(i) {
                    Some(c) => c.ui(ui, &mut cx),
                    None => {
                        self.selected_tab = Tab::Scanner;
                        ui.request_repaint();
                    }
                },
                Tab::Debug => self.debug.ui(ui),
            };
        });
    }
}

struct Cx<'a> {
    pub frame: &'a mut eframe::Frame,
    pub err: &'a mut String,
}

impl Cx<'_> {
    fn ck(&mut self, res: anyhow::Result<()>) {
        match res {
            Ok(()) => (),
            Err(e) => self.perr(e),
        }
    }

    fn perr(&mut self, e: anyhow::Error) {
        *self.err = e.to_string();
    }
}

struct Vec2<T> {
    x: T,
    y: T,
}

struct Rect<T> {
    start: Vec2<T>,
    size: Vec2<T>,
}

struct CroppableImage {
    scene_rect: egui::Rect,
    url: Option<&'static str>,
    texture: Option<egui::TextureHandle>,
}

impl CroppableImage {
    fn ui(&mut self, ui: &mut egui::Ui) {
        let image: egui::ImageSource = if let Some(texture) = &self.texture {
            texture.into()
        } else if let Some(url) = self.url {
            url.into()
        } else {
            return;
        };
        ui.label(self.scene_rect.to_string());
        let rsp = egui::Scene::new()
            .scroll_zooms(true)
            .zoom_range(1.0..=f32::INFINITY)
            .show(ui, &mut self.scene_rect, |ui| {
                ui.add(egui::Image::new(image).texture_options(TextureOptions::NEAREST))
            });
        let image_pos = rsp.inner.rect;
        let image_center = image_pos.center();
        let scene_center = self.scene_rect.center();
        self.scene_rect = self.scene_rect.translate(egui::Vec2 {
            x: if self.scene_rect.width() >= image_pos.width() {
                image_center.x - scene_center.x
            } else if self.scene_rect.min.x < image_pos.min.x {
                image_pos.min.x - self.scene_rect.min.x
            } else if self.scene_rect.max.x > image_pos.max.x {
                image_pos.max.x - self.scene_rect.max.x
            } else {
                0.0
            },
            y: if self.scene_rect.height() >= image_pos.height() {
                image_center.y - scene_center.y
            } else if self.scene_rect.min.y < image_pos.min.y {
                image_pos.min.y - self.scene_rect.min.y
            } else if self.scene_rect.max.y > image_pos.max.y {
                image_pos.max.y - self.scene_rect.max.y
            } else {
                0.0
            },
        });
    }
}
