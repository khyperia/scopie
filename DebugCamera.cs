using Avalonia;

namespace Scopie;

internal sealed class DebugCamera : ICamera
{
    private readonly DeviceImage[] _debugImages;
    private readonly Timer _timer;
    private int _currentIndex;

    public DebugCamera(DeviceImage[] debugImages)
    {
        _debugImages = debugImages;
        _timer = new Timer(TimerCallback, null, Timeout.Infinite, 100);
    }

    public ImageProcessor ImageProcessor { get; } = new();

    public void Dispose()
    {
        ImageProcessor.Dispose();
    }

    public ScanResult CameraId => new("debug", "debug");

    public event Action<bool, uint>? OnExposureRemainingUpdated { add { } remove { } }

    public event Action<List<CameraControlValue>>? OnControlsUpdated { add { } remove { } }

    public bool Exposing
    {
        set
        {
            _timer.Change(value ? 0 : Timeout.Infinite, 100);
        }
    }

    public Task Init()
    {
        return Task.CompletedTask;
    }

    public Task<ChipInfo> GetChipInfoAsync()
    {
        return Task.FromResult(new ChipInfo(_debugImages[_currentIndex].Width, _debugImages[_currentIndex].Height, _debugImages[_currentIndex].Width, _debugImages[_currentIndex].Height, 1.0, 1.0, (uint)_debugImages[_currentIndex].Metadata.BitsPerPixel));
    }

    public Task<EffectiveArea> GetEffectiveAreaAsync()
    {
        return Task.FromResult(new EffectiveArea(0u, 0u, _debugImages[_currentIndex].Width, _debugImages[_currentIndex].Height));
    }

    public Task<string> GetFastReadoutStatusAsync()
    {
        return Task.FromResult("fast readout status");
    }

    public Task<string> GetSdkVersionAsync()
    {
        return Task.FromResult("1.0");
    }

    public Task<string> GetFirmwareVersionAsync()
    {
        return Task.FromResult("1.0");
    }

    public Task<string> GetFpgaVersionAsync()
    {
        return Task.FromResult("1.0");
    }

    public Task HardwareCrop(PixelRect rect)
    {
        return Task.CompletedTask;
    }

    public Task ResetHardwareCrop()
    {
        return Task.CompletedTask;
    }

    public void SetControl(CameraControl control, double value)
    {
    }

    private void TimerCallback(object? state)
    {
        Push(1);
    }

    public void Push(int n)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            for (var i = 0; i < n; i++)
            {
                Thread.Sleep(1);
                ImageProcessor.OnNewImage(_debugImages[_currentIndex].WidthMetadata(new DeviceImageMetadata(DateTime.Now)));
                _currentIndex = (_currentIndex + 1).Mod(_debugImages.Length);
            }
        });
    }
}
