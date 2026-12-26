using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Layout;
using static Scopie.ExceptionReporter;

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
