using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MathNet.Numerics.LinearAlgebra;
using static Scopie.Ext;

namespace Scopie;

internal sealed class GuiderSettings
{
    public double MaximumBrightnessPercent = 0.9;
    public double TrackedStarSearchRadius = 20;
    public double TrackedStarMaxShiftDistance = 10;
    public uint TrackedStarParabolaFitRadius = 2;
    public double TrackedStarSigmaRejection = 5;
}

internal sealed class TrackedStar(GuiderSettings guiderSettings, double initialX, double initialY)
{
    private readonly GuiderSettings _guiderSettings = guiderSettings;
    public double X = initialX;
    public double Y = initialY;

    public (uint minX, uint maxX, uint minY, uint maxY) ParabolaBox;

    public bool Update(DeviceImage imageGeneric, [MaybeNullWhen(true)] out string failureReason, out double sigma)
    {
        if (imageGeneric is not DeviceImage<ushort> image)
            throw new Exception("TrackedStar only operates on ushort images");
        MaxSearchBox(image, X, Y, _guiderSettings.TrackedStarSearchRadius, out var maxPoint, out var edgeStats);
        var brightPercent = (double)image[maxPoint.x, maxPoint.y] / ushort.MaxValue;
        var peak = FitParabola(image, maxPoint.x, maxPoint.y, _guiderSettings.TrackedStarParabolaFitRadius);
        sigma = (peak.peakValue - edgeStats.Mean) / edgeStats.Stdev;
        if (brightPercent > _guiderSettings.MaximumBrightnessPercent)
        {
            failureReason = $"too bright ({brightPercent * 100:F1}%)";
            return false;
        }
        if (sigma < _guiderSettings.TrackedStarSigmaRejection)
        {
            failureReason = $"bad sigma ({sigma:F2})";
            return false;
        }
        var fitParabolaDistance = Dist(maxPoint.x, maxPoint.y, peak.x, peak.y);
        if (fitParabolaDistance > _guiderSettings.TrackedStarParabolaFitRadius)
        {
            failureReason = $"fit parabola too far ({fitParabolaDistance:F2})";
            return false;
        }
        var shiftDistance = Dist(X, Y, peak.x, peak.y);
        if (shiftDistance > _guiderSettings.TrackedStarMaxShiftDistance)
        {
            failureReason = $"star shifted too far ({shiftDistance:F2})";
            return false;
        }

        failureReason = null;
        X = peak.x;
        Y = peak.y;
        return true;

        static double Dist(double x1, double y1, double x2, double y2)
        {
            var x = x2 - x1;
            var y = y2 - y1;
            return Math.Sqrt(x * x + y * y);
        }
    }

    private static void MaxSearchBox(DeviceImage<ushort> image, double guessX, double guessY, double searchRadius, out (uint x, uint y) coords, out MeanStdev edge)
    {
        var searchBox = BoxDouble(image.Width, image.Height, guessX, guessY, searchRadius);
        edge = new MeanStdev();
        var value = ushort.MinValue;
        coords = (0, 0);
        for (var y = searchBox.minY; y < searchBox.maxY; y++)
        {
            for (var x = searchBox.minX; x < searchBox.maxX; x++)
            {
                var v = image[x, y];
                if (v > value)
                {
                    value = v;
                    coords = (x, y);
                }
                if (x == searchBox.minX || x + 1 == searchBox.maxX || y == searchBox.minY || y + 1 == searchBox.maxY)
                    edge.Feed(v);
            }
        }
    }

    // for debug viz
    public (uint minX, uint maxX, uint minY, uint maxY) SearchBox(uint width, uint height) => BoxDouble(width, height, X, Y, _guiderSettings.TrackedStarSearchRadius);

    private static (uint minX, uint maxX, uint minY, uint maxY) BoxDouble(uint width, uint height, double centerX, double centerY, double radius)
    {
        return (
            ClampDouble(centerX - radius, width),
            ClampDouble(centerX + radius, width),
            ClampDouble(centerY - radius, height),
            ClampDouble(centerY + radius, height)
        );

        static uint ClampDouble(double value, uint size)
        {
            if (value < 0)
                return 0;
            var val = (uint)Math.Ceiling(value);
            return val > size ? size : val;
        }
    }

    private static (uint minX, uint maxX, uint minY, uint maxY) BoxInt(uint width, uint height, uint centerX, uint centerY, uint radius)
    {
        return (
            ClampInt(centerX, true, radius, width),
            ClampInt(centerX, false, radius, width),
            ClampInt(centerY, true, radius, height),
            ClampInt(centerY, false, radius, height)
        );

        static uint ClampInt(uint center, bool sub, uint radius, uint size)
        {
            if (sub)
            {
                if (center < radius)
                    return 0;
                return center - radius;
            }
            var v = center + radius + 1;
            return v > size ? size : v;
        }
    }

    private (double x, double y, double peakValue) FitParabola(DeviceImage<ushort> image, uint centerX, uint centerY, uint radius)
    {
        var box = BoxInt(image.Width, image.Height, centerX, centerY, radius);
        ParabolaBox = box;
        var rows = (box.maxX - box.minX) * (box.maxY - box.minY);
        var matrix = CreateMatrix.Dense((int)rows, 4, new double[rows * 4]);
        var vector = CreateVector.Dense(new double[rows]);
        var rowIndex = 0;
        for (var y = box.minY; y < box.maxY; y++)
        {
            for (var x = box.minX; x < box.maxX; x++)
            {
                var v = image[x, y];
                var dx = (double)x - centerX;
                var dy = (double)y - centerY;
                matrix[rowIndex, 0] = dx;
                matrix[rowIndex, 1] = dy;
                matrix[rowIndex, 2] = -(dx * dx + dy * dy);
                matrix[rowIndex, 3] = 1;
                vector[rowIndex] = v;
                rowIndex++;
            }
        }
        // [x, y, -(x^2+y^2), 1] * result = [value]
        var result = matrix.PseudoInverse() * vector;
        var val_2ac = result[0];
        var val_2ad = result[1];
        var val_a = result[2];
        var val_off = result[3];
        var c = val_2ac / (2.0 * val_a);
        var d = val_2ad / (2.0 * val_a);
        var peakValue = c * val_2ac + d * val_2ad + -(c * c + d * d) * val_a + val_off;
        return (centerX + c, centerY + d, peakValue);
    }
}

internal sealed class TrackedStarUi
{
    private readonly List<TextBlock> _textBlocks = [];
    public readonly TrackedStar TrackedStar;

    public (double x, double y)? ReferencePosition;

    public bool MostRecentIsValid;
    public string? FailureReason;
    public double Sigma;

    public TrackedStarUi(TrackedStar trackedStar)
    {
        TrackedStar = trackedStar;
        // TODO: Add way to update the guess of tracked stars
        // TODO: Button to temp disable
        // TODO: Button to re-enable?
    }

    public void AddToGrid(Grid grid)
    {
        while (grid.ColumnDefinitions.Count < 6)
            grid.ColumnDefinitions.Add(new());
        int row = grid.Children.Count > 0 ? grid.Children.Max(Grid.GetRow) + 1 : 0;
        for (int i = 0; i < 6; i++)
        {
            var text = new TextBlock();
            Grid.SetRow(text, row);
            Grid.SetColumn(text, i);
            _textBlocks.Add(text);
        }
        UpdateMainThread();
        grid.RowDefinitions.Add(new());
        grid.Children.AddRange(_textBlocks);
    }

    public void RemoveFromGrid(Grid grid)
    {
        if (_textBlocks.Count == 0)
            return;
        var row = Grid.GetRow(_textBlocks[0]);
        grid.Children.RemoveAll(_textBlocks);
        grid.RowDefinitions.RemoveAt(grid.RowDefinitions.Count - 1);
        _textBlocks.Clear();
        foreach (var c in grid.Children)
        {
            var cur = Grid.GetRow(c);
            if (cur > row)
                Grid.SetRow(c, cur - 1);
        }
    }

    public static bool TryCreate(GuiderSettings guiderSettings, DeviceImage image, double x, double y, [MaybeNullWhen(false)] out TrackedStarUi trackedStar, [MaybeNullWhen(true)] out string failureReason)
    {
        trackedStar = new TrackedStarUi(new TrackedStar(guiderSettings, x, y));
        trackedStar.UpdateThreaded(image);
        failureReason = trackedStar.FailureReason;
        return trackedStar.MostRecentIsValid;
    }

    public void UpdateThreaded(DeviceImage image)
    {
        // TODO: If too many failures in a row, disable this tracked star
        MostRecentIsValid = TrackedStar.Update(image, out FailureReason, out Sigma);
    }

    public void UpdateMainThread()
    {
        if (_textBlocks.Count == 0)
            return;
        _textBlocks[0].Text = $"{TrackedStar.X:F2}";
        _textBlocks[1].Text = $"{TrackedStar.Y:F2}";
        _textBlocks[2].Text = $"{Sigma:F1}σ";
        if (OffsetToReference is { x: var refX, y: var refY })
        {
            _textBlocks[3].Text = $"{refX:F2}";
            _textBlocks[4].Text = $"{refY:F2}";
        }
        else
        {
            _textBlocks[3].Text = $"???";
            _textBlocks[4].Text = $"???";
        }
        if (!MostRecentIsValid)
        {
            _textBlocks[5].Text = FailureReason;
        }
        else
        {
            _textBlocks[5].Text = "";
        }
    }

    public (double x, double y)? OffsetToReference =>
        this is { MostRecentIsValid: true, ReferencePosition: { x: var ox, y: var oy } }
            ? (TrackedStar.X - ox, TrackedStar.Y - oy)
            : null;

    public string Description
    {
        get
        {
            var s = $"{TrackedStar.X:F2}, {TrackedStar.Y:F2} {Sigma:F1}σ";
            if (!MostRecentIsValid)
                s += " - " + FailureReason;
            if (OffsetToReference is { x: var refX, y: var refY })
                s += $" off:{refX:F2}, {refY:F2}";
            return s;
        }
    }
}

internal sealed class Guider : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1);
    private readonly TextBlock _semaphoreStatus = new();
    private readonly DockPanel _dockPanel = new();
    private readonly ToggleSwitch _guidingEnabled = new() { OnContent = "guiding enabled", OffContent = "guiding disabled" };
    private readonly TextBlock _currentPixelOffsetLabel = new() { Text = "pixel offset:" };
    private readonly TextBlock _currentSkyOffsetLabel = new() { Text = "offset:" };
    private readonly TextBlock _calibrationRaLabel = new() { Text = "RA: uncalibrated" };
    private readonly TextBlock _calibrationDecLabel = new() { Text = "Dec: uncalibrated" };
    private readonly TextBlock _calibrationMatrixLabel = new() { Text = "Calibration matrix" };
    public readonly GuiderSettings GuiderSettings = new();
    private readonly Grid _starListPanel = new() { ColumnSpacing = 5 };
    private readonly ToggleSwitch _addStarToggle = new() { OnContent = "Click to add star", OffContent = "Add star" };
    private readonly ToggleSwitch _removeStarToggle = new() { OnContent = "Click to remove star", OffContent = "Remove star" };
    private GuiderOverlay? _guiderOverlay;
    private CameraUiBag? _camera;
    private Mount? _mount;
    private Double2 _currentOffset;

    public readonly List<TrackedStarUi> TrackedStars = [];

    // how many pixels moving one arcsecond in RA/Dec moves the image
    private Double2 _calibrationRa;
    private Double2 _calibrationDec;

    public TabItem Init()
    {
        var stackPanel = new StackPanel();

        stackPanel.Children.Add(CameraSelector("view ", SelectCamera));
        stackPanel.Children.Add(MountSelector("use mount ", m => _mount = m));

        stackPanel.Children.Add(Button("Reset crop", () =>
        {
            foreach (var child in _dockPanel.Children)
                if (child is CroppableImage croppableImage)
                    croppableImage.ResetCrop();
        }));

        stackPanel.Children.Add(_semaphoreStatus);
        stackPanel.Children.Add(ParsedInput("Autoscan", Autoscan, "nr stars"));
        stackPanel.Children.Add(Toggle("Reference frame", SetReferenceFrame));
        stackPanel.Children.Add(_guidingEnabled);
        stackPanel.Children.Add(new TextBlock { Text = "rate(arcsec/sec), time(sec)" });
        stackPanel.Children.Add(DoubleNumberInput("VSlew RA", (rate, time) => DoVariableSlew(true, rate, time), ("arcsec/sec", "sec")));
        stackPanel.Children.Add(DoubleNumberInput("VSlew Dec", (rate, time) => DoVariableSlew(false, rate, time), ("arcsec/sec", "sec")));
        stackPanel.Children.Add(_currentPixelOffsetLabel);
        stackPanel.Children.Add(_currentSkyOffsetLabel);
        /*
        stackPanel.Children.Add(DoubleNumberInput("Calibrate RA", (rate, time) => Calibrate(true, rate, time)));
        stackPanel.Children.Add(DoubleNumberInput("Calibrate Dec", (rate, time) => Calibrate(false, rate, time)));
        stackPanel.Children.Add(DoubleNumberInput("Calibrate both", CalibrateBoth));
        */
        stackPanel.Children.Add(_calibrationRaLabel);
        stackPanel.Children.Add(_calibrationDecLabel);
        stackPanel.Children.Add(_calibrationMatrixLabel);
        foreach (var field in GuiderSettings.GetType().GetFields())
        {
            var tb = new TextBlock { Text = $"{field.GetValue(GuiderSettings)}" };
            StackPanel sp;
            if (field.FieldType == typeof(uint))
                sp = ParsedInput(field.Name, (Action<uint>)F);
            else if (field.FieldType == typeof(double))
                sp = ParsedInput(field.Name, (Action<double>)F);
            else
                throw new ArgumentOutOfRangeException($"type {field.FieldType} on field {field} not implemented");
            sp.Children.Insert(0, tb);
            stackPanel.Children.Add(sp);

            void F<T>(T t)
            {
                field.SetValue(GuiderSettings, t);
                tb.Text = $"{t}";
                Redraw();
            }
        }
        stackPanel.Children.Add(_starListPanel);
        stackPanel.Children.Add(_addStarToggle);
        stackPanel.Children.Add(_removeStarToggle);
        stackPanel.Children.Add(Button("Remove failing", RemoveFailing));

        _dockPanel.LastChildFill = true;
        _dockPanel.Children.Clear();
        var scrollViewer = new ScrollViewer { Content = stackPanel, [DockPanel.DockProperty] = Dock.Left };
        _dockPanel.Children.Add(scrollViewer);

        Redraw();

        return Tab("Guider", _dockPanel);
    }

    private async Task<Locker> LockAsync()
    {
        await _semaphore.WaitAsync();
        _semaphoreStatus.Text = "status: running";
        return new Locker(this);
    }

    private struct Locker(Guider guider) : IDisposable
    {
        public readonly void Dispose()
        {
            guider._semaphoreStatus.Text = "status: waiting";
            guider._semaphore.Release();
        }
    }

    private async Task DoVariableSlew(bool ra, double arcsecondsPerSecond, double seconds)
    {
        if (_mount == null)
            return;
        using (await LockAsync())
        {
            await _mount.VariableSlewCommand(ra, arcsecondsPerSecond);
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            await _mount.VariableSlewCommand(ra, 0);
        }
    }

    /*
    private async Task CalibrateBoth(double arcsecondsPerSecond, double seconds)
    {
        await Calibrate(true, arcsecondsPerSecond, seconds);
        await Task.Delay(TimeSpan.FromSeconds(1));
        await Calibrate(false, arcsecondsPerSecond, seconds);
    }

    private async Task Calibrate(bool ra, double arcsecondsPerSecond, double seconds)
    {
        if (_mount == null)
            return;
        using (await LockAsync())
        {
            // TODO: RA sensitivity adjustment based on current Dec
            var start = _currentOffset;
            await _mount.VariableSlewCommand(ra, arcsecondsPerSecond);
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            await _mount.VariableSlewCommand(ra, 0);
            await Task.Delay(TimeSpan.FromSeconds(1));
            var finish = await WaitForNextOffset();
            var arcseconds = arcsecondsPerSecond * seconds;
            // pixels per arcsecond
            var deltaX = (finish.X - start.X) / arcseconds;
            var deltaY = (finish.Y - start.Y) / arcseconds;
            var l = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
            // deltaX /= l;
            // deltaY /= l;
            if (ra)
            {
                var theta = Math.Atan2(deltaY, deltaX);
                _calibrationRa = new(deltaX, deltaY);
                _calibrationRaLabel.Text = $"RA calibration: {1 / deltaX:F3}, {1 / deltaY:F3}, l={1 / l:F3} \u03B8={theta * (360 / Math.Tau):F3}";
            }
            else
            {
                var theta = Math.Atan2(-deltaX, deltaY); // rotate dec display by 90 degrees to align it with ra
                _calibrationDec = new(deltaX, deltaY);
                _calibrationDecLabel.Text = $"Dec calibration: {1 / deltaX:F3}, {1 / deltaY:F3}, l={1 / l:F3} \u03B8={theta * (360 / Math.Tau):F3}";
            }
            var matrix = CalibrationMatrix;
            _calibrationMatrixLabel.Text = $"Calibration matrix:\n{matrix.A:F3}, {matrix.B:F3}\n{matrix.C:F3}, {matrix.D:F3}";
            await _mount.VariableSlewCommand(ra, -arcsecondsPerSecond);
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            await _mount.VariableSlewCommand(ra, 0);
        }
    }
    */

    private Matrix2x2 CalibrationMatrix
    {
        get
        {
            var mat = new Matrix2x2(_calibrationRa.X, _calibrationDec.X, _calibrationRa.Y, _calibrationDec.Y);
            return mat.Inverse;
        }
    }

    // private Task<(double x, double y)> WaitForNextOffset()
    // {
    //     if (_feeder is not { } feeder)
    //         return Task.FromResult(_currentOffset);

    //     TaskCompletionSource<(double x, double y)> tcs = new();
    //     feeder.MoveNext += FeederOnMoveNext;
    //     return tcs.Task;

    //     void FeederOnMoveNext((double x, double y) obj)
    //     {
    //         feeder.MoveNext -= FeederOnMoveNext;
    //         tcs.SetResult(obj);
    //     }
    // }

    private void SetReferenceFrame(bool enabled)
    {
        _currentOffset = default;
        if (enabled)
        {
            foreach (var star in TrackedStars)
                star.ReferencePosition = (star.TrackedStar.X, star.TrackedStar.Y);
        }
        else
        {
            foreach (var star in TrackedStars)
                star.ReferencePosition = null;
        }
        Redraw();
    }

    private void Autoscan(int numberOfStars)
    {
        if (_camera?.Camera.Current is DeviceImage<ushort> image)
            Autoscan(image, numberOfStars);
    }

    private void Autoscan(DeviceImage<ushort> image, int numberOfStars)
    {
        foreach (var star in TrackedStars)
            star.RemoveFromGrid(_starListPanel);
        TrackedStars.Clear();

        var step = Math.Max((int)GuiderSettings.TrackedStarMaxShiftDistance, 4);
        List<TrackedStarUi> stars = [];
        for (int y = 0; y < image.Height; y += step)
            for (int x = 0; x < image.Width; x += step)
                if (TrackedStarUi.TryCreate(GuiderSettings, image, x, y, out var result, out var failureReason))
                    if (stars.All(s => s.TrackedStar.ParabolaBox != result.TrackedStar.ParabolaBox))
                        stars.Add(result);
        Console.WriteLine(stars[0].Sigma);
        stars.Sort((l, r) => r.Sigma.CompareTo(l.Sigma));
        if (stars.Count > numberOfStars)
            stars.RemoveRange(numberOfStars, stars.Count - numberOfStars);

        foreach (var star in stars)
        {
            TrackedStars.Add(star);
            star.AddToGrid(_starListPanel);
        }
        Redraw();
    }

    private void TryAddStarAt(DeviceImage image, double x, double y)
    {
        if (TrackedStarUi.TryCreate(GuiderSettings, image, x, y, out var result, out var failureReason))
        {
            Console.WriteLine($"Added star at {x:F2} {y:F2}: {failureReason}");
            TrackedStars.Add(result);
            result.AddToGrid(_starListPanel);
            Redraw();
        }
        else
        {
            Console.WriteLine($"Failed to add star at {x:F2} {y:F2}: {failureReason}");
        }
    }

    private void RemoveStarAt(double coordsX, double coordsY)
    {
        var closestDistance = double.MaxValue;
        TrackedStarUi? closest = null;
        foreach (var star in TrackedStars)
        {
            var offX = star.TrackedStar.X - coordsX;
            var offY = star.TrackedStar.Y - coordsY;
            var dist = Math.Sqrt(offX * offX + offY * offY);
            if (dist < closestDistance)
            {
                closestDistance = dist;
                closest = star;
            }
        }
        if (closest == null)
            return;
        TrackedStars.Remove(closest);
        closest.RemoveFromGrid(_starListPanel);
        Redraw();
    }

    private void RemoveFailing()
    {
        var remove = TrackedStars.Where(s => !s.MostRecentIsValid).ToList();
        foreach (var star in remove)
        {
            TrackedStars.Remove(star);
            star.RemoveFromGrid(_starListPanel);
        }
    }

    private void OnNewOffsetFeedThreaded(Double2 current)
    {
        // TODO: go!
    }

    private void Redraw()
    {
        foreach (var trackedStar in TrackedStars)
        {
            trackedStar.UpdateMainThread();
        }
        _guiderOverlay?.InvalidateVisual();

        _currentPixelOffsetLabel.Text = $"pixel offset: {_currentOffset.X:F3}, {_currentOffset.Y:F3}";

        if (Math.Abs(_calibrationRa.X) + Math.Abs(_calibrationRa.Y) > 0.001 &&
            Math.Abs(_calibrationDec.X) + Math.Abs(_calibrationDec.Y) > 0.001)
        {
            var (x, y) = CalibrationMatrix * _currentOffset;
            _currentSkyOffsetLabel.Text = $"offset: RA={Angle.FromDegrees(x / (60 * 60)).FormatDegrees()}, Dec={Angle.FromDegrees(y / (60 * 60)).FormatDegrees()}";
            if (_mount != null && _guidingEnabled.IsChecked == true)
            {
                return;
            }
        }

        if (_guidingEnabled.IsChecked == true)
        {
            _guidingEnabled.IsChecked = false;
        }
    }

    private void CameraOnMoveNext(DeviceImage image)
    {
        foreach (var trackedStar in TrackedStars)
        {
            trackedStar.UpdateThreaded(image);
        }

        var diffX = 0.0;
        var diffY = 0.0;
        var count = 0;
        foreach (var star in TrackedStars)
        {
            if (star.OffsetToReference is { x: var x, y: var y })
            {
                diffX += x;
                diffY += y;
                count++;
            }
        }
        if (count > 0)
        {
            var offset = new Double2(diffX / count, diffY / count);
            OnNewOffsetFeedThreaded(offset);
            Dispatcher.UIThread.Post(() =>
            {
                _currentOffset = offset;
                Redraw();
            });
        }
        else
        {
            Dispatcher.UIThread.Post(Redraw);
        }
    }

    private void SelectCamera(CameraUiBag camera)
    {
        _dockPanel.Children.RemoveRange(1, _dockPanel.Children.Count - 1);
        var croppableImage = BitmapDisplay.Create(camera.BitmapProcessor);
        croppableImage.Children.Add(_guiderOverlay = new GuiderOverlay(this, croppableImage));
        croppableImage.AddHandler(InputElement.PointerPressedEvent, (_, args) =>
        {
            if (_addStarToggle.IsChecked is true && camera.Camera.Current is { } current)
            {
                args.Handled = true;
                _addStarToggle.IsChecked = false;
                var position = args.GetPosition(croppableImage.ImageToScreenReference);
                var coords = position * croppableImage.ImageToScreen.Invert();
                TryAddStarAt(current, coords.X, coords.Y);
            }
            else if (_removeStarToggle.IsChecked is true)
            {
                args.Handled = true;
                _removeStarToggle.IsChecked = false;
                var position = args.GetPosition(croppableImage.ImageToScreenReference);
                var coords = position * croppableImage.ImageToScreen.Invert();
                RemoveStarAt(coords.X, coords.Y);
            }
        }, routes: RoutingStrategies.Tunnel);
        _dockPanel.Children.Add(croppableImage);
        if (_camera is { } c)
            c.Camera.MoveNext -= CameraOnMoveNext;
        foreach (var star in TrackedStars)
            star.RemoveFromGrid(_starListPanel);
        TrackedStars.Clear();
        _camera = camera;
        _camera.Camera.MoveNext += CameraOnMoveNext;
    }

    public void Dispose()
    {
        if (_camera is { } camera)
            camera.Camera.MoveNext -= CameraOnMoveNext;
        _semaphore.Dispose();
    }
}

internal class GuiderOverlay : Control
{
    private readonly Guider _guider;
    private readonly CroppableImage _image;

    public GuiderOverlay(Guider guider, CroppableImage image)
    {
        _guider = guider;
        _image = image;
        ClipToBounds = true;
    }

    private static readonly IBrush RedBrush = Brush.Parse("#ff0000");
    private static readonly IPen RedPen = new Pen(Brush.Parse("#ff0000"));
    private static readonly IPen BluePen = new Pen(Brush.Parse("#0000ff"));

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var imageToScreen = _image.ImageToScreen;
        var imageSize = _image.FullSize;
        foreach (var star in _guider.TrackedStars)
        {
            var actual = new Point(star.TrackedStar.X, star.TrackedStar.Y) * imageToScreen;
            const double size = 10;
            const double sizeRoot2 = 1.414 * size;
            context.DrawLine(RedPen, new Point(actual.X - size, actual.Y), new Point(actual.X + size, actual.Y));
            context.DrawLine(RedPen, new Point(actual.X, actual.Y - size), new Point(actual.X, actual.Y + size));
            if (star.ReferencePosition is { } refPos)
            {
                var reference = new Point(refPos.x, refPos.y) * imageToScreen;
                context.DrawLine(BluePen, new Point(reference.X - sizeRoot2, reference.Y - sizeRoot2), new Point(reference.X + sizeRoot2, reference.Y + sizeRoot2));
                context.DrawLine(BluePen, new Point(reference.X - sizeRoot2, reference.Y + sizeRoot2), new Point(reference.X + sizeRoot2, reference.Y - sizeRoot2));
            }
            var searchBox = star.TrackedStar.SearchBox((uint)imageSize.Width, (uint)imageSize.Height);
            var searchRect = new Rect(new Point(searchBox.minX - 0.5, searchBox.minY - 0.5) * imageToScreen, new Point(searchBox.maxX - 0.5, searchBox.maxY - 0.5) * imageToScreen);
            context.DrawRectangle(RedPen, searchRect);
            var parabolaBox = star.TrackedStar.ParabolaBox;
            var parabolaRect = new Rect(new Point(parabolaBox.minX - 0.5, parabolaBox.minY - 0.5) * imageToScreen, new Point(parabolaBox.maxX - 0.5, parabolaBox.maxY - 0.5) * imageToScreen);
            context.DrawRectangle(RedPen, parabolaRect);
            var description = new FormattedText(star.Description, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12, RedBrush);
            context.DrawText(description, new Point(actual.X - description.Width / 2, actual.Y + size + 1));
        }
    }
}
