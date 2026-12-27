using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Scopie.ExceptionReporter;
using static Scopie.Ext;

namespace Scopie;

internal sealed class CameraControlUi(ICamera camera)
{
    private readonly StackPanel _controlsStackPanel = new();
    private List<CameraControlValue> _cameraControls = [];
    private readonly ProgressBar _exposureRemaining = new();

    public static async Task<TabItem> Create(ICamera camera)
    {
        var self = new CameraControlUi(camera);
        var croppableImage = camera.ImageProcessor.CreateDisplay();

        var (chipWidth, chipHeight, imageWidth, imageHeight, pixelWidth, pixelHeight, bitsPerPixel) = await camera.GetChipInfoAsync();
        var (effectiveStartX, effectiveStartY, effectiveSizeX, effectiveSizeY) = await camera.GetEffectiveAreaAsync();

        var stackPanel = new StackPanel();
        stackPanel.Children.Add(new TextBlock { Text = camera.CameraId.Id });
        stackPanel.Children.Add(new TextBlock { Text = $"sdk version: {await camera.GetSdkVersionAsync()}" });
        stackPanel.Children.Add(new TextBlock { Text = $"firmware version: {await camera.GetFirmwareVersionAsync()}" });
        stackPanel.Children.Add(new TextBlock { Text = $"fpga version: {await camera.GetFpgaVersionAsync()}" });
        stackPanel.Children.Add(new TextBlock { Text = $"chip size: {chipWidth} - {chipHeight}" });
        stackPanel.Children.Add(new TextBlock { Text = $"image size: {imageWidth} - {imageHeight}" });
        stackPanel.Children.Add(new TextBlock { Text = $"pixel size: {pixelWidth} - {pixelHeight}" });
        stackPanel.Children.Add(new TextBlock { Text = $"bits/pixel: {bitsPerPixel}" });
        stackPanel.Children.Add(new TextBlock { Text = $"effective area: x={effectiveStartX} y={effectiveStartY} w={effectiveSizeX} h={effectiveSizeY}" });
        stackPanel.Children.Add(new TextBlock { Text = await camera.GetFastReadoutStatusAsync() });
        stackPanel.Children.Add(self._exposureRemaining);
        stackPanel.Children.Add(Toggle("Exposing", v => camera.Exposing = v));
        if (camera is DebugCamera debugCamera)
        {
            stackPanel.Children.Add(Button("Debug expose", () => debugCamera.Push(1)));
            stackPanel.Children.Add(Button("Debug 100 expose", () => debugCamera.Push(100)));
        }
        // TODO: Save folder
        stackPanel.Children.Add(Toggle("Save", v => camera.ImageProcessor.Save = v));
        stackPanel.Children.Add(Toggle("Sort stretch", v => camera.ImageProcessor.SortStretch = v));
        stackPanel.Children.Add(Toggle("Histogram", v =>
        {
            if (v)
                croppableImage.Children.Add(camera.ImageProcessor.CreateHistogram());
            else
                for (int i = croppableImage.Children.Count - 1; i >= 0; i--)
                    if (croppableImage.Children[i] is HistogramDisplay)
                        croppableImage.Children.RemoveAt(i);
        }));
        stackPanel.Children.Add(Button("Reset crop", () =>
        {
            croppableImage.ResetCrop();
            Try(camera.ResetHardwareCrop());
        }));
        stackPanel.Children.Add(Button("Hardware crop", () => Try(camera.HardwareCrop(croppableImage.CurrentCrop))));

        stackPanel.AttachedToLogicalTree += (_, _) =>
        {
            camera.OnExposureRemainingUpdated += self.OnExposureRemainingUpdated;
            camera.OnControlsUpdated += self.OnControlsUpdated;
        };
        stackPanel.DetachedFromLogicalTree += (_, _) =>
        {
            camera.OnExposureRemainingUpdated -= self.OnExposureRemainingUpdated;
            camera.OnControlsUpdated -= self.OnControlsUpdated;
        };

        _ = new Platesolver(stackPanel, () => camera.ImageProcessor.Raw);

        stackPanel.Children.Add(self._controlsStackPanel);

        return Tab(
            camera.CameraId.Id,
            new DockPanel
            {
                LastChildFill = true,
                Children =
                {
                    new ScrollViewer {
                        Content = stackPanel,
                        [DockPanel.DockProperty] = Dock.Left
                    },
                    croppableImage,
                }
            }
        );
    }

    private void OnExposureRemainingUpdated(bool isCaptureActive, uint exposureRemaining)
    {
        if (!isCaptureActive && exposureRemaining == 0)
        {
            _exposureRemaining.ShowProgressText = false;
            _exposureRemaining.Value = 0;
            _exposureRemaining.Foreground = Brushes.Gray;
        }
        else
        {
            _exposureRemaining.ShowProgressText = true;
            _exposureRemaining.Value = 100 - (int)exposureRemaining;
            _exposureRemaining.Foreground = isCaptureActive ? Brushes.LightCoral : Brushes.Gray;
        }
    }

    private void OnControlsUpdated(List<CameraControlValue> obj)
    {
        _cameraControls = obj;
        UpdateControls();
    }

    private void UpdateControls()
    {
        if (_controlsStackPanel.Children.Count > _cameraControls.Count)
            _controlsStackPanel.Children.RemoveRange(_cameraControls.Count, _controlsStackPanel.Children.Count - _cameraControls.Count);

        while (_controlsStackPanel.Children.Count < _cameraControls.Count)
        {
            var index = _controlsStackPanel.Children.Count;
            var horiz = new StackPanel { Orientation = Orientation.Horizontal };
            horiz.Children.Add(new TextBlock());
            var textBox = new TextBox();
            textBox.KeyDown += (_, args) =>
            {
                if (textBox.IsFocused && args.Key == Key.Enter && TrySetControl(index, textBox.Text))
                    textBox.Text = "";
            };
            horiz.Children.Add(textBox);
            _controlsStackPanel.Children.Add(horiz);
        }

        for (var i = 0; i < _cameraControls.Count; i++)
        {
            var control = _cameraControls[i];
            var horiz = (StackPanel)_controlsStackPanel.Children[i];
            var label = (TextBlock)horiz.Children[0];
            var textBox = (TextBox)horiz.Children[1];
            label.Text = control.CameraControl.Description;
            textBox.PlaceholderText = control.Value;
        }
    }

    private bool TrySetControl(int controlIndex, string? text)
    {
        if (!double.TryParse(text, CultureInfo.InvariantCulture, out var v))
            return false;
        if (controlIndex >= _cameraControls.Count)
            return false;
        var c = _cameraControls[controlIndex];
        camera.SetControl(c.CameraControl, v);
        return true;
    }
}
