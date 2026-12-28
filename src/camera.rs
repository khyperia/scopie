use std::{
    ffi::{CStr, CString},
    fs::File,
    ops::{Deref, DerefMut},
    path::Path,
    time::Duration,
};

use anyhow::{Context, bail};
use eframe::egui::{self, Color32, ColorImage, TextureOptions};

use crate::{
    CroppableImage, Cx, Rect, Vec2, libqhyccd,
    threadling::{IdleResult, Threadling},
};

#[link(name = "qhyccd")]
unsafe extern "C" {}

const LIVE_POLL_RATE: Duration = Duration::from_secs(1);

struct QhyccdScannedCamera {
    id: String,
    model: String,
    id_cstr: CString,
}

pub struct QhyccdScanner {
    has_init: bool,
    camera_ids: Vec<QhyccdScannedCamera>,
}

impl QhyccdScanner {
    pub fn new() -> Self {
        Self {
            has_init: false,
            camera_ids: vec![],
        }
    }

    pub fn ui(&mut self, ui: &mut egui::Ui, cx: &mut Cx<'_>, cameras: &mut Vec<Camera>) {
        if ui.button("scan for cameras").clicked() {
            cx.ck(self.scan());
        }
        for id in &self.camera_ids {
            if ui.button(("open ", &id.model)).clicked() {
                let ecx: &egui::Context = ui;
                match Camera::new(ecx.clone(), id, StreamMode::Single) {
                    Ok(camera) => cameras.push(camera),
                    Err(e) => cx.perr(e),
                }
            }
            if ui.button(("open ", &id.model, " (live)")).clicked() {
                let ecx: &egui::Context = ui;
                match Camera::new(ecx.clone(), id, StreamMode::Live) {
                    Ok(camera) => cameras.push(camera),
                    Err(e) => cx.perr(e),
                }
            }
        }
    }

    fn scan(&mut self) -> anyhow::Result<()> {
        if !self.has_init {
            unsafe {
                let init_result = libqhyccd::InitQHYCCDResource();
                if init_result == 0 {
                    self.has_init = true;
                } else {
                    bail!("InitQHYCCDResource returned {init_result}");
                }
            }
        }
        if self.has_init {
            unsafe {
                let scan_result = libqhyccd::ScanQHYCCD();
                if scan_result > i32::MAX.cast_unsigned() {
                    bail!("ScanQHYCCD returned {scan_result}");
                }
                self.camera_ids.clear();
                for index in 0..scan_result {
                    let mut buffer = [0; 256];
                    let id_result = libqhyccd::GetQHYCCDId(index, (&raw mut buffer).cast());
                    if id_result != 0 {
                        bail!("GetQHYCCDId returned {id_result}");
                    }
                    let buffer_null_term = buffer
                        .iter()
                        .position(|c| *c == 0)
                        .map_or(&buffer[..], |nul| &buffer[..nul]);
                    let id = String::from_utf8_lossy(buffer_null_term).into_owned();
                    let id_cstr = CString::new(&*id).context("cstring from id string")?;
                    let model_result = libqhyccd::GetQHYCCDModel(
                        id_cstr.as_ptr().cast_mut(),
                        (&raw mut buffer).cast(),
                    );
                    if model_result != 0 {
                        bail!("GetQHYCCDModel returned {model_result}");
                    }
                    let buffer_null_term = buffer
                        .iter()
                        .position(|c| *c == 0)
                        .map_or(&buffer[..], |nul| &buffer[..nul]);
                    let model = String::from_utf8_lossy(buffer_null_term).into_owned();
                    self.camera_ids
                        .push(QhyccdScannedCamera { id, model, id_cstr });
                }
            }
        }
        Ok(())
    }
}

pub struct Camera {
    camera: CameraInner,
    threadling: Threadling<CameraSt, CameraInner>,
}

pub struct CameraInner {
    id: String,
    controls: Vec<CameraControl>,
    sdk_version: String,
    firmware_version: String,
    fpga_version: String,
    fast_readout_status: String,
    chipw: f64,
    chiph: f64,
    imagew: u32,
    imageh: u32,
    pixelw: f64,
    pixelh: f64,
    bpp: u32,
    effective_area: Rect<u32>,
    overscan_area: Rect<u32>,
    roi_area: Rect<u32>,
    exposing_desired: bool,
    exposure_active: bool,
    saving: bool,
    sort_stretch: bool,
    image: Option<DeviceImage>,
    texture: CroppableImage,
}

struct CameraSt {
    handle: *mut libqhyccd::qhyccd_handle,
    img_buffer: Vec<u16>,
    stream_mode: StreamMode,
    exposing_desired: bool,
    exposure_active: bool,
    sequence_number_generator: u64,
}

enum StreamMode {
    Single,
    Live,
}

impl Deref for Camera {
    type Target = CameraInner;

    fn deref(&self) -> &Self::Target {
        &self.camera
    }
}

impl DerefMut for Camera {
    fn deref_mut(&mut self) -> &mut Self::Target {
        &mut self.camera
    }
}

macro_rules! check_qhy {
    ($expr:expr) => {
        let res = $expr;
        if res != 0 {
            bail!(concat!(stringify!($expr), " returned {res}"));
        }
    };
}

impl Camera {
    fn new(
        ecx: egui::Context,
        id: &QhyccdScannedCamera,
        stream_mode: StreamMode,
    ) -> anyhow::Result<Self> {
        let sdk_version = unsafe {
            let mut year = 0;
            let mut month = 0;
            let mut day = 0;
            let mut subday = 0;
            check_qhy!(libqhyccd::GetQHYCCDSDKVersion(
                &mut year,
                &mut month,
                &mut day,
                &mut subday
            ));
            format!("{year}-{month}-{day}-{subday}")
        };

        let id_cstr = id.id_cstr.clone();
        let ecx2 = ecx.clone();
        let threadling = Threadling::new(
            ecx,
            move || unsafe {
                let handle = libqhyccd::OpenQHYCCD(id_cstr.as_ptr().cast_mut());
                if handle.is_null() {
                    bail!("OpenQHYCCD returned null");
                }
                let mode = match stream_mode {
                    StreamMode::Single => 0,
                    StreamMode::Live => 1,
                };
                check_qhy!(libqhyccd::SetQHYCCDStreamMode(handle, mode));
                check_qhy!(libqhyccd::InitQHYCCD(handle));

                if libqhyccd::IsQHYCCDControlAvailable(
                    handle,
                    libqhyccd::CONTROL_ID::CAM_Sensor_ULVO_Status,
                ) == 0
                {
                    let status = libqhyccd::GetQHYCCDParam(
                        handle,
                        libqhyccd::CONTROL_ID::CAM_Sensor_ULVO_Status,
                    );
                    if !matches!(status, 2.0 | 9.0) {
                        bail!("CamSensorUlvoStatus = {status}");
                    }
                }

                if libqhyccd::IsQHYCCDControlAvailable(handle, libqhyccd::CONTROL_ID::CAM_16BITS)
                    != 0
                {
                    bail!("CAM_16BITS unavailable");
                }

                let bayer_type =
                    libqhyccd::IsQHYCCDControlAvailable(handle, libqhyccd::CONTROL_ID::CAM_COLOR);
                if bayer_type == 0 {
                    bail!("IsQHYCCDControlAvailable(CAM_COLOR) = {bayer_type}");
                }

                check_qhy!(libqhyccd::SetQHYCCDBitsMode(handle, 16));
                check_qhy!(libqhyccd::SetQHYCCDBinMode(handle, 1, 1));

                let mem_length = libqhyccd::GetQHYCCDMemLength(handle);
                let img_buffer = vec![0u16; (mem_length as usize).div_ceil(2)];

                Ok(CameraSt {
                    handle,
                    img_buffer,
                    stream_mode,
                    exposing_desired: false,
                    exposure_active: false,
                    sequence_number_generator: 0,
                })
            },
            |cam| {
                let old_active = cam.exposure_active;
                let old_desired = cam.exposing_desired;
                let mut exposure_remaining =
                    unsafe { libqhyccd::GetQHYCCDExposureRemaining(cam.handle) };
                let (img, idle_result) = cam.logic_exposure(&mut exposure_remaining)?;
                let exposure_active = if cam.exposure_active != old_active {
                    Some(cam.exposure_active)
                } else {
                    None
                };
                let exposing_desired = if cam.exposing_desired != old_desired {
                    Some(cam.exposing_desired)
                } else {
                    None
                };
                let ui_thread =
                    if img.is_some() || exposure_active.is_some() || exposing_desired.is_some() {
                        Some((img, exposure_active, exposing_desired))
                    } else {
                        None
                    };
                Ok((ui_thread, idle_result))
            },
            move |st: &mut CameraInner, cx, (image, exposure_active, exposing_desired)| {
                if let Some(image) = image {
                    cx.ck(st.on_image_get(&ecx2, image));
                }
                if let Some(exposure_active) = exposure_active {
                    st.exposure_active = exposure_active;
                }
                if let Some(exposing_desired) = exposing_desired {
                    st.exposing_desired = exposing_desired;
                }
            },
        );
        threadling.interact(
            |cam| unsafe {
                Ok(CONTROLS
                    .iter()
                    .filter(|&&(id, _)| libqhyccd::IsQHYCCDControlAvailable(cam.handle, id) == 0)
                    .map(|&(id, name)| CameraControl::new(cam.handle, id, name))
                    .collect())
            },
            |st, _ui, res| st.controls = res,
        );
        threadling.interact(
            |cam| unsafe {
                let mut buf = [0u8; 10];
                check_qhy!(libqhyccd::GetQHYCCDFWVersion(cam.handle, &raw mut buf[0]));
                let major = buf[0] >> 4;
                let major = if major <= 9 { major + 16 } else { major };
                let minor = buf[0] & 0xf;
                let patch = buf[1];
                Ok(format!("{major}-{minor}-{patch}"))
            },
            |st, _ui, res| st.firmware_version = res,
        );
        threadling.interact(
            |cam| unsafe {
                Ok((0..)
                    .filter_map(|i| {
                        let mut buf = [0; 4];
                        if libqhyccd::GetQHYCCDFPGAVersion(cam.handle, i as u8, &raw mut buf[0])
                            == 0
                        {
                            Some(format!("{}-{}-{}-{},", buf[0], buf[1], buf[2], buf[3]))
                        } else {
                            None
                        }
                    })
                    .collect())
            },
            |st, _ui, res| st.fpga_version = res,
        );
        threadling.interact(
            |cam| unsafe {
                let can_fast_readout = libqhyccd::IsQHYCCDControlAvailable(
                    cam.handle,
                    libqhyccd::CONTROL_ID::CONTROL_SPEED,
                ) == 0;
                if can_fast_readout {
                    let mut min = 0.0;
                    let mut max = 0.0;
                    let mut step = 0.0;
                    check_qhy!(libqhyccd::GetQHYCCDParamMinMaxStep(
                        cam.handle,
                        libqhyccd::CONTROL_ID::CONTROL_SPEED,
                        &mut min,
                        &mut max,
                        &mut step
                    ));
                    Ok(format!(
                        "camera supports fast readout at speeds: {min}-{max} (step={step})"
                    ))
                } else {
                    let mut modes = 0;
                    check_qhy!(libqhyccd::GetQHYCCDNumberOfReadModes(
                        cam.handle, &mut modes
                    ));
                    let mut res = String::new();
                    for mode in 0..modes {
                        let mut buffer = [0; 256];
                        check_qhy!(libqhyccd::GetQHYCCDReadModeName(
                            cam.handle,
                            mode,
                            (&raw mut buffer).cast()
                        ));
                        let name = CStr::from_bytes_until_nul(&buffer)
                            .context("GetQHYCCDReadModeName from_bytes_until_nul")?;
                        if mode != 0 {
                            res.push_str(", ");
                        }
                        res.push_str(&format!(
                            "camera read mode {mode} = {}",
                            name.to_string_lossy()
                        ));
                    }
                    Ok(res)
                }
            },
            |st, _ui, res| st.fast_readout_status = res,
        );
        threadling.interact(
            |cam| unsafe {
                let mut chipw = 0.0;
                let mut chiph = 0.0;
                let mut imagew = 0;
                let mut imageh = 0;
                let mut pixelw = 0.0;
                let mut pixelh = 0.0;
                let mut bpp = 0;
                check_qhy!(libqhyccd::GetQHYCCDChipInfo(
                    cam.handle,
                    &mut chipw,
                    &mut chiph,
                    &mut imagew,
                    &mut imageh,
                    &mut pixelw,
                    &mut pixelh,
                    &mut bpp
                ));
                Ok((chipw, chiph, imagew, imageh, pixelw, pixelh, bpp))
            },
            |st, _ui, res| {
                (
                    st.chipw, st.chiph, st.imagew, st.imageh, st.pixelw, st.pixelh, st.bpp,
                ) = res
            },
        );
        threadling.interact(
            |cam| unsafe {
                let mut effective_start_x = 0;
                let mut effective_start_y = 0;
                let mut effective_size_x = 0;
                let mut effective_size_y = 0;
                check_qhy!(libqhyccd::GetQHYCCDEffectiveArea(
                    cam.handle,
                    &mut effective_start_x,
                    &mut effective_start_y,
                    &mut effective_size_x,
                    &mut effective_size_y,
                ));
                Ok(Rect {
                    start: Vec2 {
                        x: effective_start_x,
                        y: effective_start_y,
                    },
                    size: Vec2 {
                        x: effective_size_x,
                        y: effective_size_y,
                    },
                })
            },
            |st, _ui, res| st.effective_area = res,
        );
        threadling.interact(
            |cam| unsafe {
                let mut overscan_start_x = 0;
                let mut overscan_start_y = 0;
                let mut overscan_size_x = 0;
                let mut overscan_size_y = 0;
                check_qhy!(libqhyccd::GetQHYCCDOverScanArea(
                    cam.handle,
                    &mut overscan_start_x,
                    &mut overscan_start_y,
                    &mut overscan_size_x,
                    &mut overscan_size_y,
                ));
                Ok(Rect {
                    start: Vec2 {
                        x: overscan_start_x,
                        y: overscan_start_y,
                    },
                    size: Vec2 {
                        x: overscan_size_x,
                        y: overscan_size_y,
                    },
                })
            },
            |st, _ui, res| st.overscan_area = res,
        );
        threadling.interact(|cam| cam.current_roi(), |st, _ui, res| st.roi_area = res);
        let camera = CameraInner {
            id: id.id.clone(),
            controls: vec![],
            sdk_version,
            firmware_version: String::new(),
            fpga_version: String::new(),
            fast_readout_status: String::new(),
            chipw: 0.0,
            chiph: 0.0,
            imagew: 0,
            imageh: 0,
            pixelw: 0.0,
            pixelh: 0.0,
            bpp: 0,
            effective_area: Rect {
                start: Vec2 { x: 0, y: 0 },
                size: Vec2 { x: 0, y: 0 },
            },
            overscan_area: Rect {
                start: Vec2 { x: 0, y: 0 },
                size: Vec2 { x: 0, y: 0 },
            },
            roi_area: Rect {
                start: Vec2 { x: 0, y: 0 },
                size: Vec2 { x: 0, y: 0 },
            },
            exposing_desired: false,
            exposure_active: false,
            saving: false,
            sort_stretch: false,
            image: None,
            texture: CroppableImage {
                scene_rect: egui::Rect::ZERO,
                url: None,
                texture: None,
            },
        };
        Ok(Self { camera, threadling })
    }

    pub fn ui(&mut self, ui: &mut egui::Ui, _cx: &mut Cx<'_>) {
        egui::Panel::left("camera control").show(ui, |ui| {
            egui::ScrollArea::vertical().show(ui, |ui| {
                ui.label(&self.id);
                ui.label(format!("sdk version {}", self.sdk_version));
                ui.label(format!("firmware version {}", self.firmware_version));
                ui.label(format!("fpga version {}", self.fpga_version));
                ui.label(format!("chip size {} - {}", self.chipw, self.chiph));
                ui.label(format!("image size {} - {}", self.imagew, self.imageh));
                ui.label(format!("pixel size {} - {}", self.pixelw, self.pixelh));
                ui.label(format!("bits/pixel {}", self.bpp));
                ui.label(format!(
                    "effective area x={} y={} w={} h={}",
                    self.effective_area.start.x,
                    self.effective_area.start.y,
                    self.effective_area.size.x,
                    self.effective_area.size.y
                ));
                ui.label(format!(
                    "overscan area x={} y={} w={} h={}",
                    self.overscan_area.start.x,
                    self.overscan_area.start.y,
                    self.overscan_area.size.x,
                    self.overscan_area.size.y
                ));
                ui.label(format!(
                    "roi area x={} y={} w={} h={}",
                    self.roi_area.start.x,
                    self.roi_area.start.y,
                    self.roi_area.size.x,
                    self.roi_area.size.y
                ));
                ui.label(&self.fast_readout_status);

                // TODO: init bool or something?? idek
                if self.imagew == 0 {
                    return;
                }

                let old_exposing = self.exposing_desired;
                ui.toggle_value(&mut self.exposing_desired, "exposing");
                if self.exposing_desired != old_exposing {
                    let v = self.exposing_desired;
                    self.threadling.oneshot(move |cam| cam.exposing_desired = v);
                }
                let old_saving = self.saving;
                ui.toggle_value(&mut self.saving, "save");
                if !old_saving && self.saving {
                    self.save();
                }
                ui.toggle_value(&mut self.sort_stretch, "sort stretch");

                if ui.button("reset hardware crop").clicked() {
                    let rect = Rect {
                        start: Vec2 { x: 0, y: 0 },
                        size: Vec2 {
                            x: self.imagew,
                            y: self.imageh,
                        },
                    };
                    self.hardware_crop(rect);
                }
                if ui.button("hardware crop").clicked() {}

                egui::Grid::new("controls").show(ui, |ui| {
                    for control in &mut self.camera.controls {
                        ui.label(control.control_name);
                        ui.label(control.current_value.to_string());
                        let rsp = ui.text_edit_singleline(&mut control.input_text);
                        if rsp.lost_focus()
                            && ui.input(|i| i.key_pressed(egui::Key::Enter))
                            && let Ok(value) = control.input_text.parse()
                        {
                            let control_id = control.control_id;
                            self.threadling.interact(
                                move |cam| {
                                    set_control(cam.handle, control_id, value)?;
                                    Ok(get_control(cam.handle, control_id))
                                },
                                move |st, _ui, res| {
                                    for c in &mut st.controls {
                                        if c.control_id == control_id {
                                            c.current_value = res;
                                        }
                                    }
                                },
                            );
                        }
                        ui.end_row();
                    }
                });
            })
        });
        egui::CentralPanel::no_frame().show(ui, |ui| self.texture.ui(ui));
    }

    pub fn logic(&mut self, _ctx: &egui::Context, cx: &mut Cx<'_>) {
        self.threadling.pump(&mut self.camera, cx);
    }

    fn hardware_crop(&mut self, rect: Rect<u32>) {
        self.threadling.interact(
            |cam| {
                cam.hardware_crop(rect)?;
                cam.current_roi()
            },
            |st, _, res| st.roi_area = res,
        )
    }

    fn save(&self) {
        let mut encoder =
            png::Encoder::new(File::create(path)?, img.size.0 as u32, img.size.1 as u32);
        encoder.set_color(png::ColorType::Grayscale);
        encoder.set_depth(png::BitDepth::Sixteen);
        let mut writer = encoder.write_header()?;
        let mut output = vec![0; img.size.0 * img.size.1 * 2];
        let data = img.data();
        for i in 0..(img.size.0 * img.size.1) {
            output[i * 2] = (data[i] >> 8) as u8;
            output[i * 2 + 1] = (data[i]) as u8;
        }
        writer.write_image_data(&output)?;
    }
}

pub fn write_png(path: impl std::io::Write, img: &DeviceImage) -> anyhow::Result<()> {
    let mut encoder = png::Encoder::new(path, img.width, img.height);
    encoder.set_color(png::ColorType::Grayscale);
    encoder.set_depth(png::BitDepth::Sixteen);
    let mut writer = encoder.write_header()?;
    let data: Vec<u8> = img
        .img_buffer
        .iter()
        .copied()
        .flat_map(u16::to_ne_bytes)
        .collect();
    writer.write_image_data(&data);
    Ok(())
}

pub fn read_png(path: impl AsRef<Path>) -> anyhow::Result<DeviceImage> {
    let mut decoder = png::Decoder::new(std::io::BufReader::new(File::open(path)?));
    decoder.set_transformations(png::Transformations::IDENTITY);
    let mut reader = decoder.read_info()?;
    let info = reader.info();
    assert_eq!(info.bit_depth, png::BitDepth::Sixteen);
    assert_eq!(info.color_type, png::ColorType::Grayscale);
    let width = info.width;
    let height = info.height;
    let mut buf = vec![0; reader.output_buffer_size().unwrap()];
    reader.next_frame(&mut buf)?;
    let mut buf16 = vec![0; width as usize * height as usize];
    for i in 0..buf16.len() {
        buf16[i] = u16::from(buf[i * 2]) << 8 | u16::from(buf[i * 2 + 1]);
    }
    let img_buffer = buf
        .into_iter()
        .array_chunks()
        .map(u16::from_ne_bytes)
        .collect();
    Ok(DeviceImage {
        sequence_number: 0,
        width,
        height,
        img_buffer,
    })
}

impl CameraInner {
    fn on_image_get(&mut self, ctx: &egui::Context, image: DeviceImage) -> anyhow::Result<()> {
        let name = format!("{}", image.sequence_number);
        let resolution = [image.width as usize, image.height as usize];
        let pixels = image
            .img_buffer
            .iter()
            .map(|&v| Color32::from_gray((v >> 8) as u8))
            .collect();
        let image_data = ColorImage::new(resolution, pixels);
        let options = TextureOptions::NEAREST;
        self.image = Some(image);
        self.texture.texture = Some(ctx.load_texture(name, image_data, options));
        Ok(())
    }
}

impl CameraSt {
    fn logic_exposure(
        &mut self,
        exposure_remaining: &mut u32,
    ) -> anyhow::Result<(Option<DeviceImage>, IdleResult)> {
        unsafe {
            if let StreamMode::Live = self.stream_mode
                && !self.exposing_desired
                && self.exposure_active
            {
                self.exposure_active = false;
                check_qhy!(libqhyccd::StopQHYCCDLive(self.handle));
            }
            self.try_begin_exposure(exposure_remaining)?;
            if !self.exposure_active {
                return Ok((None, IdleResult::WaitForNextEvent));
            }
            let mut width = 0;
            let mut height = 0;
            let mut bpp = 0;
            let mut channels = 0;
            match self.stream_mode {
                StreamMode::Single => {
                    self.exposure_active = false;
                    let res = libqhyccd::GetQHYCCDSingleFrame(
                        self.handle,
                        &mut width,
                        &mut height,
                        &mut bpp,
                        &mut channels,
                        self.img_buffer.as_mut_ptr().cast(),
                    );
                    match res {
                        0 => (),
                        _ => bail!("GetQHYCCDSingleFrame returned {res}"),
                    }
                }
                StreamMode::Live => {
                    let res = libqhyccd::GetQHYCCDLiveFrame(
                        self.handle,
                        &mut width,
                        &mut height,
                        &mut bpp,
                        &mut channels,
                        self.img_buffer.as_mut_ptr().cast(),
                    );
                    match res {
                        0 => (),
                        u32::MAX => {
                            return Ok((None, IdleResult::WaitWithTimeout(LIVE_POLL_RATE)));
                        }
                        _ => bail!("GetQHYCCDLiveFrame returned {res}"),
                    }
                }
            }

            if channels != 16 {
                bail!("image result must have one channel")
            }

            if bpp != 16 {
                bail!("image result must be 16 bits/pixel")
            }

            let idle_result = match self.stream_mode {
                StreamMode::Single => {
                    self.try_begin_exposure(exposure_remaining)?;
                    if *exposure_remaining == 0 {
                        IdleResult::LoopImmediately
                    } else {
                        let exposure_seconds =
                            get_control(self.handle, libqhyccd::CONTROL_ID::CONTROL_EXPOSURE);
                        let seconds_remaining =
                            f64::from(*exposure_remaining) * exposure_seconds / 100.0;
                        let sleep_time_seconds = (seconds_remaining - 0.01).clamp(0.01, 1.0);
                        IdleResult::WaitWithTimeout(Duration::from_secs_f64(sleep_time_seconds))
                    }
                }
                StreamMode::Live => IdleResult::LoopImmediately,
            };

            let img_buffer =
                self.img_buffer[0..((width as usize) * (height as usize) * 2)].to_vec();

            let sequence_number = self.sequence_number_generator + 1;
            self.sequence_number_generator = sequence_number;

            let image = DeviceImage {
                sequence_number,
                width,
                height,
                img_buffer,
            };

            Ok((Some(image), idle_result))
        }
    }

    fn try_begin_exposure(&mut self, exposure_remaining: &mut u32) -> anyhow::Result<()> {
        unsafe {
            if !self.exposing_desired || self.exposure_active {
                return Ok(());
            }
            let res = match self.stream_mode {
                StreamMode::Single => {
                    let res = libqhyccd::ExpQHYCCDSingleFrame(self.handle);
                    *exposure_remaining = libqhyccd::GetQHYCCDExposureRemaining(self.handle);
                    res
                }
                StreamMode::Live => libqhyccd::BeginQHYCCDLive(self.handle),
            };
            const QHYCCD_READ_DIRECTLY: u32 = 0x2001;
            if res != 0 && res != QHYCCD_READ_DIRECTLY {
                self.exposing_desired = false;
                bail!("ExpQHYCCDSingleFrame returned {res}");
            }
            self.exposure_active = true;
            Ok(())
        }
    }

    fn current_roi(&mut self) -> anyhow::Result<Rect<u32>> {
        unsafe {
            let mut start_x = 0;
            let mut start_y = 0;
            let mut size_x = 0;
            let mut size_y = 0;
            check_qhy!(libqhyccd::GetQHYCCDCurrentROI(
                self.handle,
                &mut start_x,
                &mut start_y,
                &mut size_x,
                &mut size_y
            ));
            Ok(Rect {
                start: Vec2 {
                    x: start_x,
                    y: start_y,
                },
                size: Vec2 {
                    x: size_x,
                    y: size_y,
                },
            })
        }
    }

    fn hardware_crop(&mut self, rect: Rect<u32>) -> anyhow::Result<()> {
        unsafe {
            check_qhy!(libqhyccd::SetQHYCCDResolution(
                self.handle,
                rect.start.x,
                rect.start.y,
                rect.size.x,
                rect.size.y
            ));
            // self.roi_area = self.current_roi()?;
            Ok(())
        }
    }
}

struct DeviceImage {
    sequence_number: u64,
    width: u32,
    height: u32,
    img_buffer: Vec<u16>,
}

struct CameraControl {
    control_name: &'static str,
    control_id: libqhyccd::CONTROL_ID,
    has_min_max_step: bool,
    min: f64,
    max: f64,
    step: f64,
    current_value: f64,
    input_text: String,
}

impl CameraControl {
    fn new(
        handle: *mut libqhyccd::qhyccd_handle,
        control_id: libqhyccd::CONTROL_ID,
        control_name: &'static str,
    ) -> Self {
        unsafe {
            let mut result = Self {
                control_name,
                control_id,
                has_min_max_step: false,
                min: 0.0,
                max: 0.0,
                step: 0.0,
                current_value: 0.0,
                input_text: String::new(),
            };
            result.has_min_max_step = libqhyccd::GetQHYCCDParamMinMaxStep(
                handle,
                control_id,
                &mut result.min,
                &mut result.max,
                &mut result.step,
            ) != 0;
            if control_id == libqhyccd::CONTROL_ID::CONTROL_EXPOSURE {
                result.min /= EXPOSURE_FACTOR;
                result.max /= EXPOSURE_FACTOR;
                result.step /= EXPOSURE_FACTOR;
            }
            result.current_value = get_control(handle, control_id);
            result
        }
    }
}

fn get_control(handle: *mut libqhyccd::qhyccd_handle, control_id: libqhyccd::CONTROL_ID) -> f64 {
    unsafe {
        let mut value = libqhyccd::GetQHYCCDParam(handle, control_id);
        if control_id == libqhyccd::CONTROL_ID::CONTROL_EXPOSURE {
            value /= EXPOSURE_FACTOR;
        }
        value
    }
}

fn set_control(
    handle: *mut libqhyccd::qhyccd_handle,
    control_id: libqhyccd::CONTROL_ID,
    mut value: f64,
) -> anyhow::Result<()> {
    if control_id == libqhyccd::CONTROL_ID::CONTROL_EXPOSURE {
        value *= EXPOSURE_FACTOR;
    }
    unsafe {
        check_qhy!(libqhyccd::SetQHYCCDParam(handle, control_id, value));
        Ok(())
    }
}

const EXPOSURE_FACTOR: f64 = 1_000_000.0;

static CONTROLS: [(libqhyccd::CONTROL_ID, &str); 106] = [
    (
        libqhyccd::CONTROL_ID::CONTROL_BRIGHTNESS,
        "CONTROL_BRIGHTNESS",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_CONTRAST, "CONTROL_CONTRAST"),
    (libqhyccd::CONTROL_ID::CONTROL_WBR, "CONTROL_WBR"),
    (libqhyccd::CONTROL_ID::CONTROL_WBB, "CONTROL_WBB"),
    (libqhyccd::CONTROL_ID::CONTROL_WBG, "CONTROL_WBG"),
    (libqhyccd::CONTROL_ID::CONTROL_GAMMA, "CONTROL_GAMMA"),
    (libqhyccd::CONTROL_ID::CONTROL_GAIN, "CONTROL_GAIN"),
    (libqhyccd::CONTROL_ID::CONTROL_OFFSET, "CONTROL_OFFSET"),
    (libqhyccd::CONTROL_ID::CONTROL_EXPOSURE, "CONTROL_EXPOSURE"),
    (libqhyccd::CONTROL_ID::CONTROL_SPEED, "CONTROL_SPEED"),
    (
        libqhyccd::CONTROL_ID::CONTROL_TRANSFERBIT,
        "CONTROL_TRANSFERBIT",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_CHANNELS, "CONTROL_CHANNELS"),
    (
        libqhyccd::CONTROL_ID::CONTROL_USBTRAFFIC,
        "CONTROL_USBTRAFFIC",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_ROWNOISERE,
        "CONTROL_ROWNOISERE",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_CURTEMP, "CONTROL_CURTEMP"),
    (libqhyccd::CONTROL_ID::CONTROL_CURPWM, "CONTROL_CURPWM"),
    (libqhyccd::CONTROL_ID::CONTROL_MANULPWM, "CONTROL_MANULPWM"),
    (libqhyccd::CONTROL_ID::CONTROL_CFWPORT, "CONTROL_CFWPORT"),
    (libqhyccd::CONTROL_ID::CONTROL_COOLER, "CONTROL_COOLER"),
    (libqhyccd::CONTROL_ID::CONTROL_ST4PORT, "CONTROL_ST4PORT"),
    (libqhyccd::CONTROL_ID::CAM_COLOR, "CAM_COLOR"),
    (libqhyccd::CONTROL_ID::CAM_BIN1X1MODE, "CAM_BIN1X1MODE"),
    (libqhyccd::CONTROL_ID::CAM_BIN2X2MODE, "CAM_BIN2X2MODE"),
    (libqhyccd::CONTROL_ID::CAM_BIN3X3MODE, "CAM_BIN3X3MODE"),
    (libqhyccd::CONTROL_ID::CAM_BIN4X4MODE, "CAM_BIN4X4MODE"),
    (
        libqhyccd::CONTROL_ID::CAM_MECHANICALSHUTTER,
        "CAM_MECHANICALSHUTTER",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_TRIGER_INTERFACE,
        "CAM_TRIGER_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_TECOVERPROTECT_INTERFACE,
        "CAM_TECOVERPROTECT_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_SINGNALCLAMP_INTERFACE,
        "CAM_SINGNALCLAMP_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_FINETONE_INTERFACE,
        "CAM_FINETONE_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_SHUTTERMOTORHEATING_INTERFACE,
        "CAM_SHUTTERMOTORHEATING_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_CALIBRATEFPN_INTERFACE,
        "CAM_CALIBRATEFPN_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_CHIPTEMPERATURESENSOR_INTERFACE,
        "CAM_CHIPTEMPERATURESENSOR_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_USBREADOUTSLOWEST_INTERFACE,
        "CAM_USBREADOUTSLOWEST_INTERFACE",
    ),
    (libqhyccd::CONTROL_ID::CAM_8BITS, "CAM_8BITS"),
    (libqhyccd::CONTROL_ID::CAM_16BITS, "CAM_16BITS"),
    (libqhyccd::CONTROL_ID::CAM_GPS, "CAM_GPS"),
    (
        libqhyccd::CONTROL_ID::CAM_IGNOREOVERSCAN_INTERFACE,
        "CAM_IGNOREOVERSCAN_INTERFACE",
    ),
    (
        libqhyccd::CONTROL_ID::QHYCCD_3A_AUTOEXPOSURE,
        "QHYCCD_3A_AUTOEXPOSURE",
    ),
    (
        libqhyccd::CONTROL_ID::QHYCCD_3A_AUTOFOCUS,
        "QHYCCD_3A_AUTOFOCUS",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_AMPV, "CONTROL_AMPV"),
    (libqhyccd::CONTROL_ID::CONTROL_VCAM, "CONTROL_VCAM"),
    (libqhyccd::CONTROL_ID::CAM_VIEW_MODE, "CAM_VIEW_MODE"),
    (
        libqhyccd::CONTROL_ID::CONTROL_CFWSLOTSNUM,
        "CONTROL_CFWSLOTSNUM",
    ),
    (libqhyccd::CONTROL_ID::IS_EXPOSING_DONE, "IS_EXPOSING_DONE"),
    (libqhyccd::CONTROL_ID::ScreenStretchB, "ScreenStretchB"),
    (libqhyccd::CONTROL_ID::ScreenStretchW, "ScreenStretchW"),
    (libqhyccd::CONTROL_ID::CONTROL_DDR, "CONTROL_DDR"),
    (
        libqhyccd::CONTROL_ID::CAM_LIGHT_PERFORMANCE_MODE,
        "CAM_LIGHT_PERFORMANCE_MODE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_QHY5II_GUIDE_MODE,
        "CAM_QHY5II_GUIDE_MODE",
    ),
    (
        libqhyccd::CONTROL_ID::DDR_BUFFER_CAPACITY,
        "DDR_BUFFER_CAPACITY",
    ),
    (
        libqhyccd::CONTROL_ID::DDR_BUFFER_READ_THRESHOLD,
        "DDR_BUFFER_READ_THRESHOLD",
    ),
    (libqhyccd::CONTROL_ID::DefaultGain, "DefaultGain"),
    (libqhyccd::CONTROL_ID::DefaultOffset, "DefaultOffset"),
    (
        libqhyccd::CONTROL_ID::OutputDataActualBits,
        "OutputDataActualBits",
    ),
    (
        libqhyccd::CONTROL_ID::OutputDataAlignment,
        "OutputDataAlignment",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_SINGLEFRAMEMODE,
        "CAM_SINGLEFRAMEMODE",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_LIVEVIDEOMODE,
        "CAM_LIVEVIDEOMODE",
    ),
    (libqhyccd::CONTROL_ID::CAM_IS_COLOR, "CAM_IS_COLOR"),
    (
        libqhyccd::CONTROL_ID::hasHardwareFrameCounter,
        "hasHardwareFrameCounter",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_MAX_ID_Error,
        "CONTROL_MAX_ID_Error",
    ),
    (libqhyccd::CONTROL_ID::CAM_HUMIDITY, "CAM_HUMIDITY"),
    (libqhyccd::CONTROL_ID::CAM_PRESSURE, "CAM_PRESSURE"),
    (
        libqhyccd::CONTROL_ID::CONTROL_VACUUM_PUMP,
        "CONTROL_VACUUM_PUMP",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_SensorChamberCycle_PUMP,
        "CONTROL_SensorChamberCycle_PUMP",
    ),
    (libqhyccd::CONTROL_ID::CAM_32BITS, "CAM_32BITS"),
    (
        libqhyccd::CONTROL_ID::CAM_Sensor_ULVO_Status,
        "CAM_Sensor_ULVO_Status",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_SensorPhaseReTrain,
        "CAM_SensorPhaseReTrain",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_InitConfigFromFlash,
        "CAM_InitConfigFromFlash",
    ),
    (libqhyccd::CONTROL_ID::CAM_TRIGER_MODE, "CAM_TRIGER_MODE"),
    (libqhyccd::CONTROL_ID::CAM_TRIGER_OUT, "CAM_TRIGER_OUT"),
    (libqhyccd::CONTROL_ID::CAM_BURST_MODE, "CAM_BURST_MODE"),
    (
        libqhyccd::CONTROL_ID::CAM_SPEAKER_LED_ALARM,
        "CAM_SPEAKER_LED_ALARM",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_WATCH_DOG_FPGA,
        "CAM_WATCH_DOG_FPGA",
    ),
    (libqhyccd::CONTROL_ID::CAM_BIN6X6MODE, "CAM_BIN6X6MODE"),
    (libqhyccd::CONTROL_ID::CAM_BIN8X8MODE, "CAM_BIN8X8MODE"),
    (
        libqhyccd::CONTROL_ID::CAM_GlobalSensorGPSLED,
        "CAM_GlobalSensorGPSLED",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_ImgProc, "CONTROL_ImgProc"),
    (
        libqhyccd::CONTROL_ID::CONTROL_RemoveRBI,
        "CONTROL_RemoveRBI",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_GlobalReset,
        "CONTROL_GlobalReset",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_FrameDetect,
        "CONTROL_FrameDetect",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_GainDBConversion,
        "CAM_GainDBConversion",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_CurveSystemGain,
        "CAM_CurveSystemGain",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_CurveFullWell,
        "CAM_CurveFullWell",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_CurveReadoutNoise,
        "CAM_CurveReadoutNoise",
    ),
    (
        libqhyccd::CONTROL_ID::CAM_UseAverageBinning,
        "CAM_UseAverageBinning",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_OUTSIDE_PUMP_V2,
        "CONTROL_OUTSIDE_PUMP_V2",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOEXPOSURE,
        "CONTROL_AUTOEXPOSURE",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOEXPTargetBrightness,
        "CONTROL_AUTOEXPTargetBrightness",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOEXPSampleArea,
        "CONTROL_AUTOEXPSampleArea",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOEXPexpMaxMS,
        "CONTROL_AUTOEXPexpMaxMS",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOEXPgainMax,
        "CONTROL_AUTOEXPgainMax",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_Error_Led,
        "CONTROL_Error_Led",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_HEATINGBOARD,
        "CONTROL_HEATINGBOARD",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_CAA_ROTATOR,
        "CONTROL_CAA_ROTATOR",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_MAX_ID, "CONTROL_MAX_ID"),
    (
        libqhyccd::CONTROL_ID::CONTROL_AUTOWHITEBALANCE,
        "CONTROL_AUTOWHITEBALANCE",
    ),
    (
        libqhyccd::CONTROL_ID::CONTROL_ImageStabilization,
        "CONTROL_ImageStabilization",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_GAINdB, "CONTROL_GAINdB"),
    (libqhyccd::CONTROL_ID::CONTROL_DPC, "CONTROL_DPC"),
    (
        libqhyccd::CONTROL_ID::CONTROL_DPC_value,
        "CONTROL_DPC_value",
    ),
    (libqhyccd::CONTROL_ID::CONTROL_HDR, "CONTROL_HDR"),
    (libqhyccd::CONTROL_ID::CONTROL_HDR_L_k, "CONTROL_HDR_L_k"),
    (libqhyccd::CONTROL_ID::CONTROL_HDR_L_b, "CONTROL_HDR_L_b"),
    (libqhyccd::CONTROL_ID::CONTROL_HDR_x, "CONTROL_HDR_x"),
    (
        libqhyccd::CONTROL_ID::CONTROL_HDR_showKB,
        "CONTROL_HDR_showKB",
    ),
];
