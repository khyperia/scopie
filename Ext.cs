using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Layout;
using static Scopie.ExceptionReporter;
using static Scopie.Ext;

namespace Scopie;

internal static class Ext
{
    public static ToggleSwitch Toggle(string name, Action<bool> checkedChange)
    {
        var result = new ToggleSwitch { OnContent = name, OffContent = name };
        result.IsCheckedChanged += (_, _) =>
        {
            if (result.IsChecked is { } isChecked)
                checkedChange(isChecked);
        };
        return result;
    }

    public static ToggleSwitch FailableToggle(string name, Func<bool, bool> checkedChange)
    {
        var result = new ToggleSwitch { OnContent = name, OffContent = name };
        var reentrant = false;
        result.IsCheckedChanged += (_, _) =>
        {
            if (reentrant)
                return;
            reentrant = true;
            try
            {
                if (result.IsChecked is { } isChecked)
                {
                    var newValue = checkedChange(isChecked);
                    if (newValue != isChecked)
                    {
                        result.IsChecked = newValue;
                    }
                }
            }
            finally
            {
                reentrant = false;
            }
        };
        return result;
    }

    public static Button Button(string name, Action click)
    {
        var result = new Button { Content = name };
        result.Click += (_, _) => click();
        return result;
    }

    public static TabItem Tab(string name, object content)
    {
        var tab = new TabItem
        {
            Content = content
        };
        var button = Button("X", () =>
        {
            if (tab.Parent is ItemsControl control)
            {
                control.Items.Remove(tab);
            }
        });
        button[DockPanel.DockProperty] = Dock.Right;
        tab.Header = new DockPanel
        {
            Children =
            {
                button,
                new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center },
            }
        };
        return tab;
    }

    public static StackPanel StringButtonInput(string buttonName, Func<string, Task> onSet)
    {
        var first = new TextBox();
        var button = new Button { Content = buttonName };
        button.Click += (_, _) =>
        {
            if (first.Text is { } text)
                Try(onSet(text));
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                first,
                button
            }
        };
    }

    public delegate bool TryParse<T>(string s, CultureInfo c, out T res);

    public static StackPanel ParsedInput(string buttonName, Action<int> onSet, string? placeholder = null) => ParsedInput(buttonName, int.TryParse, onSet, placeholder);
    public static StackPanel ParsedInput(string buttonName, Action<uint> onSet, string? placeholder = null) => ParsedInput(buttonName, uint.TryParse, onSet, placeholder);
    public static StackPanel ParsedInput(string buttonName, Action<float> onSet, string? placeholder = null) => ParsedInput(buttonName, float.TryParse, onSet, placeholder);
    public static StackPanel ParsedInput(string buttonName, Action<double> onSet, string? placeholder = null) => ParsedInput(buttonName, double.TryParse, onSet, placeholder);

    private static StackPanel ParsedInput<T>(string buttonName, TryParse<T> parse, Action<T> onSet, string? placeholder)
    {
        var text = new TextBox();
        var button = new Button { Content = buttonName };
        if (placeholder is { } pl)
            text.PlaceholderText = pl;
        text.TextChanged += TextChanged;
        button.Click += (_, _) =>
        {
            if (text.Text is { } t && parse(t, CultureInfo.InvariantCulture, out var value))
                onSet(value);
        };
        TextChanged(null, new TextChangedEventArgs(null));

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                text,
                button
            }
        };

        void TextChanged(object? sender, TextChangedEventArgs e)
        {
            button.IsEnabled = text.Text is { } t && parse(t, CultureInfo.InvariantCulture, out _);
        }
    }

    public static StackPanel DoubleAngleInput(string buttonName, Func<Angle, Angle, Task> onSet, (string, string)? placeholder = null) => DoubleParsedInputAsync(buttonName, Angle.TryParse, onSet, placeholder);
    public static StackPanel DoubleNumberInput(string buttonName, Func<double, double, Task> onSet, (string, string)? placeholder = null) => DoubleParsedInputAsync(buttonName, double.TryParse, onSet, placeholder);

    private static StackPanel DoubleParsedInputAsync<T>(string buttonName, TryParse<T> parse, Func<T, T, Task> onSet, (string, string)? placeholder)
    {
        var first = new TextBox();
        var second = new TextBox();
        var button = new Button { Content = buttonName };
        var reentrant = false;
        if (placeholder is var (pl1, pl2))
        {
            first.PlaceholderText = pl1;
            second.PlaceholderText = pl2;
        }
        first.TextChanged += TextChanged;
        second.TextChanged += TextChanged;
        button.Click += (_, _) =>
        {
            if (first.Text is { } ft && parse(ft, CultureInfo.InvariantCulture, out var f) && second.Text is { } st && parse(st, CultureInfo.InvariantCulture, out var s))
                Try(onSet(f, s));
        };
        TextChanged(null, new TextChangedEventArgs(null));

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                first,
                second,
                button
            }
        };

        void TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (reentrant)
                return;
            try
            {
                reentrant = true;
                var firstText = first.Text;
                if (firstText != null)
                {
                    var idx = firstText.IndexOf(',');
                    if (idx != -1)
                    {
                        first.Text = firstText[..idx].Trim();
                        second.Text = firstText[(idx + 1)..].Trim();
                        if (first.IsFocused)
                            second.Focus();
                    }
                }

                button.IsEnabled = first.Text is { } ft && parse(ft, CultureInfo.InvariantCulture, out _) && second.Text is { } st && parse(st, CultureInfo.InvariantCulture, out _);
            }
            finally
            {
                reentrant = false;
            }
        }
    }

    public static StackPanel CameraSelector(string prefix, Action<CameraUiBag> onSelect)
    {
        var groupName = Guid.NewGuid().ToString();
        CameraUiBag? mostRecentlySelected = null;
        var stackPanel = new StackPanel();
        stackPanel.AttachedToLogicalTree += (_, _) =>
        {
            Refresh();
            CameraUiBag.AllCamerasChanged += Refresh;
        };
        stackPanel.DetachedFromLogicalTree += (_, _) => CameraUiBag.AllCamerasChanged -= Refresh;
        return stackPanel;

        void Refresh()
        {
            stackPanel.Children.Clear();
            foreach (var camera in CameraUiBag.AllCameras)
            {
                var radio = new RadioButton { GroupName = groupName, Content = prefix + camera.Camera.CameraId.Id, IsChecked = camera == mostRecentlySelected };
                radio.IsCheckedChanged += (_, _) =>
                {
                    if (radio.IsChecked is true && mostRecentlySelected != camera)
                    {
                        mostRecentlySelected = camera;
                        onSelect(camera);
                    }
                };
                stackPanel.Children.Add(radio);
            }
        }
    }

    public static StackPanel MountSelector(string prefix, Action<Mount> onSelect)
    {
        var groupName = Guid.NewGuid().ToString();
        Mount? mostRecentlySelected = null;
        var stackPanel = new StackPanel();
        stackPanel.AttachedToLogicalTree += (_, _) =>
        {
            Refresh();
            Mount.AllMountsChanged += Refresh;
        };
        stackPanel.DetachedFromLogicalTree += (_, _) => Mount.AllMountsChanged -= Refresh;
        return stackPanel;

        void Refresh()
        {
            stackPanel.Children.Clear();
            foreach (var mount in Mount.AllMounts)
            {
                var radio = new RadioButton { GroupName = groupName, Content = prefix + mount.Name, IsChecked = mount == mostRecentlySelected };
                radio.IsCheckedChanged += (_, _) =>
                {
                    if (radio.IsChecked is true && mostRecentlySelected != mount)
                    {
                        mostRecentlySelected = mount;
                        onSelect(mount);
                    }
                };
                stackPanel.Children.Add(radio);
            }
        }
    }

    public static string ByteArrayToString(byte[] array)
    {
        var index = Array.IndexOf(array, 0);
        if (index >= 0)
        {
            return Encoding.UTF8.GetString(array, 0, index);
        }
        else
        {
            return Encoding.UTF8.GetString(array);
        }
    }

    public static int Mod(this int x, int y) => x >= 0 ? x % y : x % y + Math.Abs(y);
    public static double Mod(this double x, double y) => x >= 0 ? x % y : x % y + Math.Abs(y);

    public static async Task<SemaphoreDisposer> AcquireAsync(this SemaphoreSlim semaphore)
    {
        await semaphore.WaitAsync();
        return new SemaphoreDisposer(semaphore);
    }

    internal struct SemaphoreDisposer(SemaphoreSlim semaphore) : IDisposable
    {
        public readonly void Dispose() => semaphore.Release();
    }

    private static double GreenwichSiderealTime(DateTime utcNow)
    {
        const int daysPer100Years = 36524;
        const long ticksPerDay = 864000000000L;
        // 12 hours ahead of specified epoch, because the algorithm expects the julian date to end in 0.5, not 0.0,
        // so do the subtraction from 12 hours ahead then add 0.5 days
        var epoch = new DateTime(2000, 1, 2, 0, 0, 0);
        var tickDiff = utcNow.Ticks - epoch.Ticks;
        var wholeDays = Math.DivRem(tickDiff, ticksPerDay, out var remainder);
        var julianOffsetFromEpoch = wholeDays + 0.5;
        var centuries = tickDiff / (double)(ticksPerDay * daysPer100Years);
        var result = 6.697374558 +
                     0.06570982439425051 * julianOffsetFromEpoch +
                     24.0 / ticksPerDay * 1.002737909 * remainder +
                     0.000025862 * (centuries * centuries);
        return Mod(result, 24);
    }

    private static Angle LocalSiderealTime(DateTime utcNow, Angle longitude) =>
        Angle.FromHours(Mod(GreenwichSiderealTime(utcNow) + longitude.Degrees / 15, 24));

    public static (Angle az, Angle alt) RaDecToAzAlt(DateTime utcNow, Angle lat, Angle lon, Angle ra, Angle dec)
    {
        var localSiderealTime = LocalSiderealTime(utcNow, lon);
        var hourAngle = localSiderealTime - ra;
        var (haSin, haCos) = hourAngle.SinCos();
        var (latSin, latCos) = lat.SinCos();
        var (decSin, decCos) = dec.SinCos();
        var az = Math.Atan2(-haSin * decCos, latCos * decSin - latSin * decCos * haCos);
        var alt = Math.Asin(decSin * latSin + decCos * latCos * haCos);
        return (Angle.FromRadians(az), Angle.FromRadians(alt));
    }
}

internal sealed class FFT2d(uint width, uint height)
{
    private readonly FFT _fftX = new(width);
    private readonly FFT _fftY = new(height);

    public void Run(DeviceImage<ushort> input, DeviceImage<Complex> output)
    {
        for (var y = 0u; y < input.Height; y++)
            _fftX.RunX(input, output, y);
        for (var x = 0u; x < input.Width; x++)
            _fftY.RunY(output, output, x);
    }

    public void Run(DeviceImage<Complex> input, DeviceImage<Complex> output)
    {
        for (var y = 0u; y < input.Height; y++)
            _fftX.RunX(input, output, y);
        for (var x = 0u; x < input.Width; x++)
            _fftY.RunY(output, output, x);
    }

    // Note: There is a strong tendency to align the noise patterns rather than the data patterns in astronomy images (i.e. returns nearly 0,0 offset).
    // Must resolve this somehow before this is useful.
    public Double2 Register(StackPanel stackPanel, TestTab.DebugPushEnumerable<DeviceImage> pushEnumerable, DeviceImage<ushort> from, DeviceImage<ushort> to)
    {
        Buttu("left pre", from);
        Buttu("right pre", to);
        var fftFrom = new DeviceImage<Complex>(new Complex[from.Width * from.Height], from.Width, from.Height);
        var fftTo = new DeviceImage<Complex>(new Complex[to.Width * to.Height], to.Width, to.Height);
        Run(from, fftFrom);
        Run(to, fftTo);
        Butt("left fft", fftTo);
        Butt("right fft", fftTo);
        AutocorrelationMultiply(fftFrom.Data, fftTo.Data);
        Butt("multiplied", fftFrom);
        Run(fftFrom, fftFrom);
        // fftFrom[0, 0] = fftFrom.Data.Average(v => v.Magnitude);
        Butt("inverted", fftFrom);
        return FindPeak(fftFrom);

        void Buttu(string name, DeviceImage<ushort> thing)
        {
            var tmp = new DeviceImage<ushort>(new ushort[thing.Width * thing.Height], thing.Width, thing.Height);
            Array.Copy(thing.Data, tmp.Data, thing.Data.Length);
            stackPanel.Children.Add(Button(name, () => pushEnumerable.Push(tmp)));
        }

        void Butt(string name, DeviceImage<Complex> thing)
        {
            var tmp = new DeviceImage<Complex>(new Complex[thing.Width * thing.Height], thing.Width, thing.Height);
            Array.Copy(thing.Data, tmp.Data, thing.Data.Length);
            stackPanel.Children.Add(Button(name, () => pushEnumerable.Push(TestTab.ComplexToReal(tmp))));
        }
    }

    private static void AutocorrelationMultiply(Complex[] left, Complex[] right)
    {
        Debug.Assert(left.Length == right.Length);
        for (var i = 0; i < left.Length; i++)
            left[i] *= Complex.Conjugate(right[i]);
    }

    private static Double2 FindPeak(DeviceImage<Complex> image)
    {
        var max = Max(image.Data);
        var xInt = max % (int)image.Width;
        var yInt = max / (int)image.Width;
        var center = Index(image, xInt, yInt);
        var x = xInt + CenterOfParabola(Index(image, xInt - 1, yInt), center, Index(image, xInt + 1, yInt));
        var y = yInt + CenterOfParabola(Index(image, xInt, yInt - 1), center, Index(image, xInt, yInt + 1));
        if (x > image.Width / 2.0)
            x -= image.Width;
        if (y > image.Height / 2.0)
            y -= image.Height;
        return new(x, y);

        static int Max(Complex[] data)
        {
            var maxValue = double.MinValue;
            var index = -1;
            for (var i = 0; i < data.Length; i++)
            {
                var v = data[i];
                var v2 = v.Real * v.Real + v.Imaginary * v.Imaginary;
                if (v2 > maxValue)
                {
                    maxValue = v2;
                    index = i;
                }
            }
            return index;
        }

        static double Index(DeviceImage<Complex> image, int x, int y)
        {
            x = x.Mod((int)image.Width);
            y = y.Mod((int)image.Height);
            return image[(uint)x, (uint)y].Magnitude;
        }

        // given three points:
        // (-1, n)
        // (0, z)
        // (1, p)
        // return the X coordinate of the center of the parabola going through the three points
        static double CenterOfParabola(double n, double z, double p) => (n - p) / (2 * (n + p - 2 * z));
    }
}

internal sealed class FFT
{
    private readonly uint _width;
    private readonly uint[] _bitReverseDest;
    private readonly Complex[] _twiddles;
    private readonly Complex[] _buffer;

    public FFT(uint width)
    {
        Debug.Assert(BitOperations.IsPow2(width));
        _width = width;
        var bits = BitOperations.Log2(width);
        _bitReverseDest = BuildBitReverse(width, bits);
        _twiddles = BuildTwiddles(width, bits);
        _buffer = new Complex[width];
    }

    private static uint[] BuildBitReverse(uint width, int bits)
    {
        var result = new uint[width];
        for (var j = 1u; j < result.Length; j++)
            result[j] = BitReverse(j, bits);
        return result;
    }

    private static uint BitReverse(uint n, int bits)
    {
        var reversedN = n;
        var count = bits - 1;

        n >>= 1;
        while (n > 0)
        {
            reversedN = (reversedN << 1) | (n & 1);
            count--;
            n >>= 1;
        }

        return (reversedN << count) & ((1u << bits) - 1);
    }

    private static Complex[] BuildTwiddles(uint width, int logn)
    {
        var j = 0;
        var result = new Complex[(logn - 1) * width / 2];
        for (var N = 2; N <= width; N <<= 1)
        {
            for (var k = 0; k < N / 2; k++)
            {
                var term = -2 * MathF.PI * k / N;
                var (sin, cos) = MathF.SinCos(term);
                var twiddle = new Complex(cos, sin);
                result[j++] = twiddle;
            }
        }

        return result;
    }

    public void RunX(DeviceImage<ushort> input, DeviceImage<Complex> output, uint y)
    {
        Debug.Assert(input.Width == _width);
        Debug.Assert(output.Width == _width);

        for (var j = 0u; j < _width; j++)
            _buffer[j] = input[_bitReverseDest[j], y];

        InnerLoop(_buffer, _twiddles, _width);

        for (var i = 0u; i < _width; i++)
            output[i, y] = _buffer[i] * (2.0f / _width);
    }

    public void RunY(DeviceImage<ushort> input, DeviceImage<Complex> output, uint x)
    {
        Debug.Assert(input.Height == _width);
        Debug.Assert(output.Height == _width);

        for (var j = 0u; j < _width; j++)
            _buffer[j] = input[x, _bitReverseDest[j]];

        InnerLoop(_buffer, _twiddles, _width);

        for (var i = 0u; i < _width; i++)
            output[x, i] = _buffer[i] * (2.0f / _width);
    }

    public void RunX(DeviceImage<Complex> input, DeviceImage<Complex> output, uint y)
    {
        Debug.Assert(input.Width == _width);
        Debug.Assert(output.Width == _width);

        for (var j = 0u; j < _width; j++)
            _buffer[j] = input[_bitReverseDest[j], y];

        InnerLoop(_buffer, _twiddles, _width);

        for (var i = 0u; i < _width; i++)
            output[i, y] = _buffer[i] * (2.0f / _width);
    }

    public void RunY(DeviceImage<Complex> input, DeviceImage<Complex> output, uint x)
    {
        Debug.Assert(input.Height == _width);
        Debug.Assert(output.Height == _width);

        for (var j = 0u; j < _width; j++)
            _buffer[j] = input[x, _bitReverseDest[j]];

        InnerLoop(_buffer, _twiddles, _width);

        for (var i = 0u; i < _width; i++)
            output[x, i] = _buffer[i] * (2.0f / _width);
    }

    public void Run(Complex[] input, Complex[] output)
    {
        Debug.Assert(input.Length == _width);
        Debug.Assert(output.Length == _width);

        for (var j = 0u; j < _width; j++)
            _buffer[j] = input[_bitReverseDest[j]];

        InnerLoop(_buffer, _twiddles, _width);

        for (var i = 0u; i < _width; i++)
            output[i] = _buffer[i] * (2.0f / _width);
    }

    private static void InnerLoop(Complex[] buffer, Complex[] twiddles, uint width)
    {
        var twiddleIndex = 0;
        for (var N = 2; N <= width; N <<= 1)
        {
            for (var i = 0; i < width; i += N)
            {
                for (var k = 0; k < N / 2; k++)
                {
                    var evenIndex = i + k;
                    var oddIndex = i + k + N / 2;
                    var even = buffer[evenIndex];
                    var odd = buffer[oddIndex];

                    var exp = twiddles[twiddleIndex + k] * odd;

                    buffer[evenIndex] = even + exp;
                    buffer[oddIndex] = even - exp;
                }
            }

            twiddleIndex += N / 2;
        }
    }
}

internal struct MeanStdev
{
    private int _count;
    private double _mean;
    private double _m2;

    public readonly double Mean => _mean;
    public readonly double Variance => _m2 / _count;
    public readonly double Stdev => Math.Sqrt(Variance);

    public void Feed(double item)
    {
        _count += 1;
        var delta = item - _mean;
        _mean += delta / _count;
        var delta2 = item - _mean;
        _m2 += delta * delta2;
    }
}

internal readonly record struct Double2(double X, double Y);

internal readonly record struct Matrix2x2(double A, double B, double C, double D)
{
    public static Double2 operator *(Matrix2x2 l, Double2 r) =>
        new(l.A * r.X + l.B * r.Y, l.C * r.X + l.D * r.Y);

    public readonly Matrix2x2 Inverse
    {
        get
        {
            var det = A * D - B * C;
            return Math.Abs(det) < 0.00000001 ? this : new Matrix2x2(D / det, -B / det, -C / det, A / det);
        }
    }
}
