using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using WatneyAstrometry.Core;
using WatneyAstrometry.Core.QuadDb;
using WatneyAstrometry.Core.Types;
using static Scopie.ExceptionReporter;

namespace Scopie;

internal sealed class Platesolver
{
    private readonly Solver _solver;
    private readonly TextBlock _results;
    private readonly TextBlock _extraResults;
    private readonly TextBlock _resultsAzAlt;
    private readonly StackPanel _copy;
    private (Angle ra, Angle dec)? _coords;

    public (Angle ra, Angle dec)? LatestSolve => _coords;

    public Platesolver(StackPanel stackPanel, Func<DeviceImage?> getDeviceImage)
    {
        string Db([CallerFilePath] string? s = null) => Path.Combine(Path.GetDirectoryName(s) ?? throw new(), "watneyqdb-00-07-20-v3");
        _solver = new Solver().UseQuadDatabase(new CompactQuadDatabase().UseDataSource(Db()));

        var platesolve = new Button { Content = "Platesolve" };
        platesolve.Click += (_, _) =>
        {
            var image = getDeviceImage();
            if (image != null)
                Try(PlatesolveWrapper(platesolve, image));
        };
        stackPanel.Children.Add(platesolve);
        _results = new TextBlock { Text = "[platesolve results]", IsVisible = false };
        stackPanel.Children.Add(_results);
        _extraResults = new TextBlock { Text = "[platesolve results]", IsVisible = false };
        stackPanel.Children.Add(_extraResults);
        _results.PointerPressed += (_, _) => { _extraResults.IsVisible = !_extraResults.IsVisible; };
        _resultsAzAlt = new TextBlock { Text = "[platesolve alt/az]", IsVisible = false };
        stackPanel.Children.Add(_resultsAzAlt);
        var copy = new Button { Content = "copy" };
        copy.Click += (_, _) =>
        {
            if (_coords.HasValue && Clipboard() is { } clip)
                Try(clip.SetTextAsync(_coords.Value.ra.FormatHours() + "," + _coords.Value.dec.FormatDegrees()));
        };
        var copyRa = new Button { Content = "copy RA" };
        copyRa.Click += (_, _) =>
        {
            if (_coords.HasValue && Clipboard() is { } clip)
                Try(clip.SetTextAsync(_coords.Value.ra.FormatHours()));
        };
        var copyDec = new Button { Content = "copy Dec" };
        copyDec.Click += (_, _) =>
        {
            if (_coords.HasValue && Clipboard() is { } clip)
                Try(clip.SetTextAsync(_coords.Value.dec.FormatDegrees()));
        };
        _copy = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            IsVisible = false,
            Children =
            {
                copy,
                copyRa,
                copyDec,
            }
        };
        stackPanel.Children.Add(_copy);
        return;

        IClipboard? Clipboard()
        {
            StyledElement? item = stackPanel;
            while (item != null)
            {
                if (item is TopLevel topLevel)
                    return topLevel.Clipboard;
                item = item.Parent;
            }

            return null;
        }
    }

    private async Task PlatesolveWrapper(Button button, DeviceImage image)
    {
        button.IsEnabled = false;
        try
        {
            await Platesolve(image);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async Task Platesolve(DeviceImage image)
    {
        var strat = new BlindSearchStrategy(new BlindSearchStrategyOptions
        {
            StartRadiusDegrees = 0.9f,
            MinRadiusDegrees = 0.7f,
            MaxNegativeDensityOffset = 1,
            MaxPositiveDensityOffset = 1,
        });
        var options = new SolverOptions
        {
            UseMaxStars = 300,
            UseSampling = 16,
        };
        var result = await _solver.SolveFieldAsync(image, strat, options, CancellationToken.None);
        if (!result.Success)
        {
            _results.Text = "Failed to platesolve";
            _results.IsVisible = true;
            _extraResults.Text = "Failed to platesolve";
            _extraResults.IsVisible = false;
            _coords = null;
            _copy.IsVisible = false;
        }
        else
        {
            var solution = result.Solution;
            var center = solution.PlateCenter;
            var orientation = solution.Orientation;
            var parity = solution.Parity;
            var pixelScale = solution.PixelScale;
            var ra = Angle.FromDegrees(center.Ra);
            var dec = Angle.FromDegrees(center.Dec);
            _results.Text = $"result: {ra.FormatHours()}, {dec.FormatDegrees()}";
            _extraResults.Text = $"orientation: {orientation:F2}°\nparity: {parity}\npixel scale: {pixelScale:F2}″";
            _results.IsVisible = true;
            _coords = (ra, dec);
            _copy.IsVisible = true;
        }
    }

    public void Update(DateTime utcNow, Angle lat, Angle lon)
    {
        if (_coords is var (ra, dec))
        {
            var (az, alt) = Ext.RaDecToAzAlt(utcNow, lat, lon, ra, dec);
            if (dec.Degrees > 85)
            {
                var offAz = -az;
                var offAlt = lat - alt;
                _resultsAzAlt.Text = $"plate az/alt: {az.FormatDegrees()}, {alt.FormatDegrees()}\nmove: {offAz.FormatDegrees()}, {offAlt.FormatDegrees()}";
                _resultsAzAlt.IsVisible = true;
            }
            else
            {
                _resultsAzAlt.Text = $"plate az/alt: {az.FormatDegrees()}, {alt.FormatDegrees()}";
                _resultsAzAlt.IsVisible = true;
            }
        }
        else
        {
            _resultsAzAlt.Text = "failed to platesolve";
            _resultsAzAlt.IsVisible = false;
        }
    }
}
