using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using static Scopie.ExceptionReporter;

namespace Scopie;

internal readonly record struct Histogram(double[] Data);

internal readonly record struct ProcessResult(DeviceImage Image, Histogram Histogram);

internal sealed class ImageProcessor : IDisposable
{
    private (ulong, bool)? _currentBitmap;
    private Bitmap? _bitmap;

    private readonly SemaphoreSlim _semaphore = new(Math.Max(Environment.ProcessorCount - 1, 1));

    // threaded variables
    private readonly List<CroppableImage> _rendering = [];
    private readonly List<HistogramDisplay> _histograms = [];
    private readonly List<Guider> _guiders = [];
    public DeviceImage? Raw;
    private ulong _mostRecentProcSubmission;
    private ProcessResult? _processResult;

    public void Dispose() => _semaphore.Dispose();

    public bool SortStretch
    {
        get;
        set
        {
            lock (this)
            {
                field = value;
                MaybeStartProcessing();
            }
            MaybeUiThread();
        }
    }

    public bool Save
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            if (value && Raw is { } raw)
            {
                Try(Task.Run(() => ImageIO.Save(raw)));
                // TODO: notification on done
            }
        }
    }

    public CroppableImage CreateDisplay()
    {
        CroppableImage image = new();
        image.AttachedToLogicalTree += (_, _) =>
        {
            lock (this)
            {
                _rendering.Add(image);
                MaybeStartProcessing();
            }
            image.Bitmap = _bitmap;
        };
        image.DetachedFromLogicalTree += (_, _) =>
        {
            image.Bitmap = null;
            lock (this)
            {
                _rendering.Remove(image);
            }
        };
        return image;
    }

    public HistogramDisplay CreateHistogram()
    {
        HistogramDisplay histogramDisplay = new();
        histogramDisplay.AttachedToLogicalTree += (_, _) =>
        {
            lock (this)
            {
                _histograms.Add(histogramDisplay);
                MaybeStartProcessing();
                if (_processResult is { } r)
                    histogramDisplay.Histogram = r.Histogram;
            }
        };
        histogramDisplay.DetachedFromLogicalTree += (_, _) =>
        {
            lock (this)
            {
                _histograms.Remove(histogramDisplay);
            }
        };
        return histogramDisplay;
    }

    public void OnNewImage(DeviceImage deviceImage)
    {
        lock (this)
        {
            Raw = deviceImage;
            if (Save && Raw is { } raw)
                Try(Task.Run(() => ImageIO.Save(raw)));
            // TODO: notification on done saving
            MaybeStartProcessing();
            if (!SortStretch)
            {
                Dispatcher.UIThread.Post(MaybeUiThread);
            }

            foreach (var guider in _guiders)
            {
                guider.CameraOnMoveNext(deviceImage);
            }
        }
    }

    private void MaybeStartProcessing()
    {
        if (Raw is not { } raw)
            return;
        if (_mostRecentProcSubmission >= raw.ImageMetadata.SequenceNumber)
            return;
        if (SortStretch && _rendering.Count > 0 || _histograms.Count > 0)
        {
            _mostRecentProcSubmission = raw.ImageMetadata.SequenceNumber;
            Try(Task.Run(() => Process(raw)));
        }
    }

    private async Task Process(DeviceImage raw)
    {
        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (this)
            {
                if (_mostRecentProcSubmission != raw.ImageMetadata.SequenceNumber)
                {
                    Console.WriteLine($"Skip image process before process (newer image in queue): {_mostRecentProcSubmission} != {raw.ImageMetadata.SequenceNumber}");
                    return;
                }
                if (_processResult is { } r && r.Image.ImageMetadata.SequenceNumber > raw.ImageMetadata.SequenceNumber)
                {
                    Console.WriteLine($"Skip image process before process (newer image already processed): {r.Image.ImageMetadata.SequenceNumber} > {raw.ImageMetadata.SequenceNumber}");
                    return;
                }
            }
            Console.WriteLine($"starting processing {raw.ImageMetadata.SequenceNumber}, {raw.ImageMetadata.DownloadTime}");
            var processResult = DoSortStretch(raw);
            Console.WriteLine($"finished processing {raw.ImageMetadata.SequenceNumber}, {raw.ImageMetadata.DownloadTime}");
            lock (this)
            {
                if (_processResult is { } r && r.Image.ImageMetadata.SequenceNumber > processResult.Image.ImageMetadata.SequenceNumber)
                {
                    Console.WriteLine($"Skip image process after process (newer image already processed): {r.Image.ImageMetadata.SequenceNumber} > {processResult.Image.ImageMetadata.SequenceNumber}");
                    return;
                }
                _processResult = processResult;
            }
            Dispatcher.UIThread.Post(MaybeUiThread);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private void MaybeUiThread()
    {
        bool sortStretch;
        DeviceImage? desiredImage;
        Histogram? histogram;
        lock (this)
        {
            sortStretch = SortStretch;
            desiredImage = sortStretch ? _processResult?.Image : Raw;
            histogram = _processResult?.Histogram;
        }
        if (histogram is { } h)
            foreach (var display in _histograms)
                display.Histogram = h;

        if (desiredImage == null)
            return;
        var desiredInfo = (desiredImage.ImageMetadata.SequenceNumber, sortStretch);
        if (_currentBitmap is { } currentBitmap)
        {
            if (desiredInfo == currentBitmap)
                return;
            if (desiredInfo.SequenceNumber < currentBitmap.Item1)
                return;
        }
        _currentBitmap = desiredInfo;
        var newBit = ToBitmap(desiredImage);
        var old = _bitmap;
        _bitmap = newBit;
        foreach (var display in _rendering)
            display.Bitmap = newBit;
        old?.Dispose();
    }

    private static Bitmap ToBitmap(DeviceImage image)
    {
        switch (image)
        {
            case DeviceImage<ushort> gray16:
                unsafe
                {
                    fixed (ushort* data = gray16.Data)
                    {
                        return new Bitmap(PixelFormats.Gray16, AlphaFormat.Opaque, (nint)data, new PixelSize((int)image.Width, (int)image.Height), new Vector(96, 96), (int)image.Width * 2);
                    }
                }

            case DeviceImage<byte> gray8:
                unsafe
                {
                    fixed (byte* data = gray8.Data)
                    {
                        return new Bitmap(PixelFormats.Gray8, AlphaFormat.Opaque, (nint)data, new PixelSize((int)image.Width, (int)image.Height), new Vector(96, 96), (int)image.Width);
                    }
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(image), image, "image must be DeviceImage<ushort> or DeviceImage<byte>");
        }
    }

    private static ProcessResult DoSortStretch(DeviceImage deviceImage)
    {
        return deviceImage switch
        {
            DeviceImage<ushort> deviceImage16 => DoSortStretch(deviceImage16),
            DeviceImage<byte> deviceImage8 => DoSortStretch(deviceImage8),
            _ => throw new("nej"),
        };
    }

    const int HIST_N = 256;
    private static ProcessResult DoSortStretch(DeviceImage<ushort> deviceImage)
    {
        var buf = deviceImage.Data;
        var copy = new ushort[buf.Length];
        Array.Copy(buf, copy, buf.Length);
        var indices = new int[buf.Length];
        for (var i = 0; i < indices.Length; i++)
            indices[i] = i;
        Array.Sort(copy, indices);
        double[] histogram = new double[HIST_N];
        for (int i = 0; i < histogram.Length; i++)
        {
            var index = (ulong)i * (ulong)(buf.Length - 1) / (ulong)(histogram.Length - 1);
            histogram[i] = (double)buf[index] * ushort.MaxValue / buf.Length;
        }
        var mul = (float)ushort.MaxValue / buf.Length;
        for (var i = 0; i < copy.Length; i++)
            copy[indices[i]] = (ushort)(i * mul);
        var result = new DeviceImage<ushort>(copy, deviceImage.Width, deviceImage.Height, deviceImage.ImageMetadata);
        return new(result, new Histogram(histogram));
    }

    private static ProcessResult DoSortStretch(DeviceImage<byte> deviceImage)
    {
        var buf = deviceImage.Data;
        var copy = new byte[buf.Length];
        Array.Copy(buf, copy, buf.Length);
        var indices = new int[buf.Length];
        for (var i = 0; i < indices.Length; i++)
            indices[i] = i;
        Array.Sort(copy, indices);
        double[] histogram = new double[HIST_N];
        for (int i = 0; i < histogram.Length; i++)
        {
            var index = (ulong)i * (ulong)(buf.Length - 1) / (ulong)(histogram.Length - 1);
            histogram[i] = (double)buf[index] * byte.MaxValue / buf.Length;
        }
        var mul = (float)byte.MaxValue / buf.Length;
        for (var i = 0; i < copy.Length; i++)
            copy[indices[i]] = (byte)(i * mul);
        var result = new DeviceImage<byte>(copy, deviceImage.Width, deviceImage.Height, deviceImage.ImageMetadata);
        return new(result, new Histogram(histogram));
    }

    internal void AddGuider(Guider guider)
    {
        lock (this)
            _guiders.Add(guider);
    }

    internal void RemoveGuider(Guider guider)
    {
        lock (this)
            _guiders.Remove(guider);
    }
}
