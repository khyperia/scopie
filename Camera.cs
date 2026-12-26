using Avalonia;
using Avalonia.Threading;
using static Scopie.ExceptionReporter;
using static Scopie.LibQhy;

namespace Scopie;

internal record struct ScanResult(string Id, string Model);
internal record struct ChipInfo(double ChipWidth, double ChipHeight, uint ImageWidth, uint ImageHeight, double PixelWidth, double PixelHeight, uint BitsPerPixel);
internal record struct EffectiveArea(uint EffectiveStartX, uint EffectiveStartY, uint EffectiveSizeX, uint EffectiveSizeY);

internal interface ICamera : IDisposable
{
    ScanResult CameraId { get; }
    ImageProcessor ImageProcessor { get; }
    event Action<bool, uint>? OnExposureRemainingUpdated;
    event Action<List<CameraControlValue>>? OnControlsUpdated;
    bool Exposing { set; }
    Task Init();
    Task<ChipInfo> GetChipInfoAsync();
    Task<EffectiveArea> GetEffectiveAreaAsync();
    Task<string> GetFastReadoutStatusAsync();
    Task<string> GetSdkVersionAsync();
    Task<string> GetFirmwareVersionAsync();
    Task<string> GetFpgaVersionAsync();
    Task HardwareCrop(PixelRect rect);
    Task ResetHardwareCrop();
    void SetControl(CameraControl control, double value);
}

internal sealed class Camera(ScanResult cameraId, StreamMode streamMode) : ICamera
{
    public static readonly List<Camera> AllCameras = [];
    public static event Action? AllCamerasChanged;

    public ScanResult CameraId => cameraId;
    public ImageProcessor ImageProcessor { get; } = new();
    private readonly Threadling _threadling = new(null);
    private readonly List<CameraControl> _cameraControls = [];
    private CameraControl? _exposureCameraControl;
    private IntPtr _qhyHandle;
    private byte[]? _imgBuffer;
    private bool _exposing;
    private bool _isCaptureActive;

    public event Action<bool, uint>? OnExposureRemainingUpdated;
    public event Action<List<CameraControlValue>>? OnControlsUpdated;

    static Camera()
    {
        Check(InitQHYCCDResource());
    }

    public bool Exposing
    {
        set => _threadling.Do(() => _exposing = value);
    }

    public void Dispose()
    {
        _threadling.Dispose();
        ImageProcessor.Dispose();
        AllCameras.Remove(this);
        AllCamerasChanged?.Invoke();
    }

    public static List<ScanResult> Scan()
    {
        var scan = ScanQHYCCD();
        if (scan > int.MaxValue)
            Check(scan);
        List<ScanResult> result = [];
        var buffer = new byte[256];
        for (var i = 0u; i < scan; i++)
        {
            Array.Clear(buffer);
            Check(GetQHYCCDId(i, buffer));
            var id = Ext.ByteArrayToString(buffer);
            Array.Clear(buffer);
            Check(GetQHYCCDModel(id, buffer));
            var model = Ext.ByteArrayToString(buffer);
            result.Add(new ScanResult(id, model));
        }

        return result;
    }

    public async Task Init()
    {
        await _threadling.Do(() => InitCamera(cameraId));
        _threadling.IdleAction = IdleAction;
        AllCameras.Add(this);
        AllCamerasChanged?.Invoke();
    }

    public Task<ChipInfo> GetChipInfoAsync()
    {
        return _threadling.Do(GetChipInfo);
    }

    private ChipInfo GetChipInfo()
    {
        Check(GetQHYCCDChipInfo(_qhyHandle, out var chipWidth, out var chipHeight, out var imageWidth, out var imageHeight, out var pixelWidth, out var pixelHeight, out var bitsPerPixel));
        return new(chipWidth, chipHeight, imageWidth, imageHeight, pixelWidth, pixelHeight, bitsPerPixel);
    }

    public Task<EffectiveArea> GetEffectiveAreaAsync()
    {
        return _threadling.Do(GetEffectiveArea);
    }

    private EffectiveArea GetEffectiveArea()
    {
        Check(GetQHYCCDEffectiveArea(_qhyHandle, out var effectiveStartX, out var effectiveStartY, out var effectiveSizeX, out var effectiveSizeY));
        return new(effectiveStartX, effectiveStartY, effectiveSizeX, effectiveSizeY);
    }

    public Task<string> GetFastReadoutStatusAsync()
    {
        return _threadling.Do(GetFastReadoutStatus);
    }

    private string GetFastReadoutStatus()
    {
        var canFastReadout = IsQHYCCDControlAvailable(_qhyHandle, ControlId.CONTROL_SPEED) == 0;
        if (canFastReadout)
        {
            Check(GetQHYCCDParamMinMaxStep(_qhyHandle, ControlId.CONTROL_SPEED, out var min, out var max, out var step));
            return $"camera supports fast readout at speeds: {min}-{max} (step={step})";
        }

        Check(GetQHYCCDNumberOfReadModes(_qhyHandle, out var modes));
        var buffer = new byte[256];
        return string.Join(" - ", Enumerable.Range(0, (int)modes)
            .Select(i =>
            {
                Array.Clear(buffer);
                Check(GetQHYCCDReadModeName(_qhyHandle, (uint)i, buffer));
                var mode = Ext.ByteArrayToString(buffer);
                return $"camera read mode {i} = {mode}";
            }));
    }

    private void InitCamera(ScanResult camera)
    {
        _qhyHandle = OpenQHYCCD(camera.Id);
        var streamModeInt = streamMode switch
        {
            StreamMode.Single => (byte)0,
            StreamMode.Live => (byte)1,
            _ => throw new ArgumentOutOfRangeException(nameof(streamMode)),
        };
        Check(SetQHYCCDStreamMode(_qhyHandle, streamModeInt));
        Check(InitQHYCCD(_qhyHandle));

        if (IsQHYCCDControlAvailable(_qhyHandle, ControlId.CAM_Sensor_ULVO_Status) == 0)
        {
            var status = GetQHYCCDParam(_qhyHandle, ControlId.CAM_Sensor_ULVO_Status);
            if (status is not 2 and not 9)
                throw new Exception($"CamSensorUlvoStatus = {status}");
        }

        if (IsQHYCCDControlAvailable(_qhyHandle, ControlId.CAM_16BITS) == 0)
            Check(SetQHYCCDBitsMode(_qhyHandle, 16));

        Check(SetQHYCCDBinMode(_qhyHandle, 1, 1));
        var memLength = GetQHYCCDMemLength(_qhyHandle);
        _imgBuffer = new byte[memLength];

        var bayerType = IsQHYCCDControlAvailable(_qhyHandle, ControlId.CAM_COLOR);
        if (bayerType == 0)
            throw new Exception($"IsQHYCCDControlAvailable(CAM_COLOR) = {bayerType}");

        _cameraControls.Clear();
        foreach (var controlId in Enum.GetValues<ControlId>())
        {
            if (CameraControl.TryGet(_qhyHandle, controlId, out var control))
            {
                _cameraControls.Add(control);
                if (controlId == ControlId.CONTROL_EXPOSURE)
                    _exposureCameraControl = control;
            }
        }
    }

    public Task<string> GetSdkVersionAsync()
    {
        return _threadling.Do(GetSdkVersion);
    }

    private static string GetSdkVersion()
    {
        Check(GetQHYCCDSDKVersion(out var year, out var month, out var day, out var subday));
        return $"{year}-{month}-{day}-{subday}";
    }

    public Task<string> GetFirmwareVersionAsync()
    {
        return _threadling.Do(() => GetFirmwareVersion(_qhyHandle));
    }

    private static string GetFirmwareVersion(IntPtr handle)
    {
        var versionBuf = new byte[10];
        Check(GetQHYCCDFWVersion(handle, versionBuf));
        var ver = versionBuf[0] >> 4;
        // taken from nina and the qhyccd pdf
        var version = ver < 9 ? Convert.ToString(ver + 16) + "-" + Convert.ToString(versionBuf[0] & -241) + "-" + Convert.ToString(versionBuf[1]) : Convert.ToString(ver) + "-" + Convert.ToString(versionBuf[0] & -241) + "-" + Convert.ToString(versionBuf[1]);
        return version;
    }

    public Task<string> GetFpgaVersionAsync()
    {
        return _threadling.Do(() => GetFpgaVersion(_qhyHandle));
    }

    private static string GetFpgaVersion(IntPtr handle)
    {
        var version = "";
        var buf = new byte[4];

        for (byte i = 0; i <= 3; i++)
        {
            if (GetQHYCCDFPGAVersion(handle, i, buf) == 0)
            {
                if (i > 0)
                    version += ", ";
                version += i + ": " + Convert.ToString(buf[0]) + "-" + Convert.ToString(buf[1]) + "-" + Convert.ToString(buf[2]) + "-" + Convert.ToString(buf[3]);
            }
            else
                break;
        }

        return version;
    }

    public Task HardwareCrop(PixelRect rect)
    {
        return _threadling.Do(() =>
        {
            Check(GetQHYCCDCurrentROI(_qhyHandle, out var oldStartX, out var oldStartY, out var oldSizeX, out var oldSizeY));
            Console.WriteLine($"Changing crop from {oldStartX},{oldStartY}-{oldSizeX},{oldSizeY} to {oldStartX + (uint)rect.X},{oldStartY + (uint)rect.Y}-{(uint)rect.Width},{(uint)rect.Height}");
            if (rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0 || (uint)rect.X + rect.Width > oldSizeX || (uint)rect.Y + rect.Height > oldSizeY)
                throw new Exception("Invalid new hardware crop size");
            Check(SetQHYCCDResolution(_qhyHandle, oldStartX + (uint)rect.X, oldStartY + (uint)rect.Y, (uint)rect.Width, (uint)rect.Height));
        });
    }

    public Task ResetHardwareCrop()
    {
        return _threadling.Do(() =>
        {
            var chipInfo = GetChipInfo();
            Console.WriteLine($"Resetting crop to {chipInfo.ImageWidth},{chipInfo.ImageHeight}");
            Check(SetQHYCCDResolution(_qhyHandle, 0, 0, chipInfo.ImageWidth, chipInfo.ImageHeight));
        });
    }

    private IdleActionResult IdleAction()
    {
        IdleActionResult sleepTime;
        var exposureRemaining = GetQHYCCDExposureRemaining(_qhyHandle);
        switch (streamMode)
        {
            case StreamMode.Single:
                if (_exposing || _isCaptureActive)
                {
                    // TODO: Progress bar (GetQHYCCDExposureRemaining)
                    // GetQHYCCDExposureRemaining might return percentage, not time? (from google)
                    var image = ExposeSingle(ref exposureRemaining);
                    if (image is { })
                    {
                        ImageProcessor.OnNewImage(image);
                        sleepTime = IdleActionResult.LoopImmediately;
                    }
                    else if (_exposureCameraControl is { } exposure)
                    {
                        var exposureSeconds = exposure.Value;
                        var secondsRemaining = exposureRemaining * exposureSeconds / 100;
                        var sleepTimeSeconds = Math.Clamp(secondsRemaining - 0.01, 0.01, 1.0);
                        sleepTime = IdleActionResult.WaitWithTimeout(TimeSpan.FromSeconds(sleepTimeSeconds));
                    }
                    else
                    {
                        // must be debug camera
                        sleepTime = IdleActionResult.WaitWithTimeout(TimeSpan.FromSeconds(1));
                    }
                }
                else
                {
                    sleepTime = IdleActionResult.WaitWithTimeout(TimeSpan.FromSeconds(1));
                }
                break;
            case StreamMode.Live:
                if (_exposing != _isCaptureActive)
                {
                    if (_exposing)
                        Check(BeginQHYCCDLive(_qhyHandle));
                    else
                        Check(StopQHYCCDLive(_qhyHandle));
                    _isCaptureActive = _exposing;
                }
                if (_exposing)
                {
                    var image = ExposeLive();
                    if (image is { })
                    {
                        ImageProcessor.OnNewImage(image);
                        sleepTime = IdleActionResult.LoopImmediately; // TODO
                    }
                    else
                    {
                        sleepTime = IdleActionResult.WaitWithTimeout(TimeSpan.FromSeconds(0.1)); // TODO
                    }
                }
                else
                {
                    sleepTime = IdleActionResult.WaitWithTimeout(TimeSpan.FromSeconds(1));
                }
                break;
            default: throw new ArgumentOutOfRangeException(nameof(streamMode));
        }

        List<CameraControlValue> values = [with(_cameraControls.Count)];
        foreach (var control in _cameraControls)
        {
            values.Add(new CameraControlValue(control));
        }
        var isCaptureActive = _isCaptureActive;
        Dispatcher.UIThread.Post(() =>
        {
            OnExposureRemainingUpdated?.Invoke(isCaptureActive, exposureRemaining);
            OnControlsUpdated?.Invoke(values);
        });

        return sleepTime;
    }

    private DeviceImage? ExposeSingle(ref uint exposureRemaining)
    {
        void StartExpSingle(ref uint exposureRemaining)
        {
            var expResult = ExpQHYCCDSingleFrame(_qhyHandle);
            const int QHYCCD_READ_DIRECTLY = 0x2001;
            if (expResult != QHYCCD_READ_DIRECTLY)
                Check(expResult);

            exposureRemaining = GetQHYCCDExposureRemaining(_qhyHandle);
            _isCaptureActive = true;
        }

        if (!_isCaptureActive)
        {
            StartExpSingle(ref exposureRemaining);
        }

        if (exposureRemaining != 0)
        {
            return null;
        }

        Dispatcher.UIThread.Post(() => OnExposureRemainingUpdated?.Invoke(true, 0));

        _isCaptureActive = false;
        Check(GetQHYCCDSingleFrame(_qhyHandle, out var width, out var height, out var bpp, out var channels, _imgBuffer ?? throw new InvalidOperationException()));

        var meta = new DeviceImageMetadata(DateTime.Now);

        if (channels != 1)
        {
            throw new Exception($"Only single-channel images supported: channels={channels}");
        }

        if (bpp == 8)
        {
            var result = new byte[width * height];
            Array.Copy(_imgBuffer, result, result.Length);
            if (_exposing)
                StartExpSingle(ref exposureRemaining);
            return new DeviceImage<byte>(result, width, height, meta);
        }

        if (bpp == 16)
        {
            var result = new ushort[width * height];
            Buffer.BlockCopy(_imgBuffer, 0, result, 0, result.Length * sizeof(ushort));
            if (_exposing)
                StartExpSingle(ref exposureRemaining);
            return new DeviceImage<ushort>(result, width, height, meta);
        }

        throw new Exception($"Only 8 and 16bpp images supported: bpp={bpp}");
    }

    private DeviceImage? ExposeLive()
    {
        var resultCode = GetQHYCCDLiveFrame(_qhyHandle, out var width, out var height, out var bpp, out var channels, _imgBuffer ?? throw new InvalidOperationException());
        if (resultCode == uint.MaxValue)
            return null;
        Check(resultCode);

        var meta = new DeviceImageMetadata(DateTime.UtcNow);

        if (channels != 1)
        {
            throw new Exception($"Only single-channel images supported: channels={channels}");
        }

        if (bpp == 8)
        {
            var result = new byte[width * height];
            Array.Copy(_imgBuffer, result, result.Length);
            return new DeviceImage<byte>(result, width, height, meta);
        }

        if (bpp == 16)
        {
            var result = new ushort[width * height];
            Buffer.BlockCopy(_imgBuffer, 0, result, 0, result.Length * sizeof(ushort));
            return new DeviceImage<ushort>(result, width, height, meta);
        }

        throw new Exception($"Only 8 and 16bpp images supported: bpp={bpp}");
    }

    public void SetControl(CameraControl control, double value)
    {
        Try(_threadling.Do(() => control.Value = value));
    }
}

enum StreamMode { Single, Live }
