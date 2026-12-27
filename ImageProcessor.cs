using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using static Scopie.ExceptionReporter;

namespace Scopie;

internal sealed class ImageProcessor : IDisposable
{
    private (ulong, bool)? _currentBitmap;
    private Bitmap? _bitmap;
    private DeviceImage? _sortStretch;
    private Histogram? _histogram;

    // threaded variables
    private readonly List<CroppableImage> _rendering = [];
    private readonly List<HistogramDisplay> _histograms = [];
    private readonly List<Guider> _guiders = [];
    public DeviceImage? Raw;

    private readonly ThreadedSkippableProcessor<DeviceImage, DeviceImage> _sortStretcher;
    private readonly ThreadedSkippableProcessor<DeviceImage, Histogram> _histogramer;

    public ImageProcessor()
    {
        _sortStretcher = new ThreadedSkippableProcessor<DeviceImage, DeviceImage>(DoSortStretch, OnNewSortStretch);
        _histogramer = new ThreadedSkippableProcessor<DeviceImage, Histogram>(DoHistogram, OnNewHistogram);
    }

    public void Dispose()
    {
        _sortStretcher.Dispose();
        _histogramer.Dispose();
    }

    public bool SortStretch
    {
        get;
        set
        {
            field = value;
            MaybeStartProcessing();
            SelectBitmap();
        }
    }

    public bool Save
    {
        get;
        set
        {
            if (field == value)
                return;
            lock (this)
            {
                field = value;
                if (value && Raw is { } raw)
                {
                    Try(Task.Run(() => ImageIO.Save(raw)));
                    // TODO: notification on done
                }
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
                if (_histogram is { } histogram)
                    histogramDisplay.Histogram = histogram;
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
                Dispatcher.UIThread.Post(SelectBitmap);
            }

            foreach (var guider in _guiders)
            {
                guider.CameraOnMoveNext(deviceImage);
            }
        }
    }

    private void MaybeStartProcessing()
    {
        lock (this)
        {
            if (Raw is not { } raw)
                return;
            if (SortStretch && _rendering.Count > 0)
                _sortStretcher.Feed(raw, raw.ImageMetadata.SequenceNumber);
            if (_histograms.Count > 0)
                _histogramer.Feed(raw, raw.ImageMetadata.SequenceNumber);
        }
    }

    private void OnNewSortStretch(DeviceImage sortStretch)
    {
        _sortStretch = sortStretch;
        SelectBitmap();
    }

    private void OnNewHistogram(Histogram histogram)
    {
        _histogram = histogram;
        foreach (var display in _histograms)
            display.Histogram = histogram;
    }

    private void SelectBitmap()
    {
        bool sortStretch;
        DeviceImage? desiredImage;
        lock (this)
        {
            sortStretch = SortStretch;
            desiredImage = sortStretch ? _sortStretch : Raw;
        }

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

    private static Histogram DoHistogram(DeviceImage deviceImage) => deviceImage switch
    {
        DeviceImage<ushort> deviceImage16 => DoHistogram(deviceImage16),
        DeviceImage<byte> deviceImage8 => DoHistogram(deviceImage8),
        _ => throw new("nej"),
    };


    private static Histogram DoHistogram(DeviceImage<ushort> deviceImage)
    {
        var histogram = new uint[4096];
        foreach (var v in deviceImage.Data)
            histogram[v >> 4]++;
        return new Histogram(histogram);
    }

    private static Histogram DoHistogram(DeviceImage<byte> deviceImage)
    {
        var histogram = new uint[256];
        foreach (var v in deviceImage.Data)
            histogram[v]++;
        return new Histogram(histogram);
    }

    private static DeviceImage DoSortStretch(DeviceImage deviceImage) => deviceImage switch
    {
        DeviceImage<ushort> deviceImage16 => DoSortStretch(deviceImage16),
        DeviceImage<byte> deviceImage8 => DoSortStretch(deviceImage8),
        _ => throw new("nej"),
    };

    private static DeviceImage<ushort> DoSortStretch(DeviceImage<ushort> deviceImage)
    {
        var buf = deviceImage.Data;
        var copy = new ushort[buf.Length];
        Array.Copy(buf, copy, buf.Length);
        var indices = new int[buf.Length];
        for (var i = 0; i < indices.Length; i++)
            indices[i] = i;
        Array.Sort(copy, indices);
        var mul = (float)ushort.MaxValue / buf.Length;
        for (var i = 0; i < copy.Length; i++)
            copy[indices[i]] = (ushort)(i * mul);
        return new DeviceImage<ushort>(copy, deviceImage.Width, deviceImage.Height, deviceImage.ImageMetadata);
    }

    private static DeviceImage<byte> DoSortStretch(DeviceImage<byte> deviceImage)
    {
        var buf = deviceImage.Data;
        var copy = new byte[buf.Length];
        Array.Copy(buf, copy, buf.Length);
        var indices = new int[buf.Length];
        for (var i = 0; i < indices.Length; i++)
            indices[i] = i;
        Array.Sort(copy, indices);
        var mul = (float)byte.MaxValue / buf.Length;
        for (var i = 0; i < copy.Length; i++)
            copy[indices[i]] = (byte)(i * mul);
        return new DeviceImage<byte>(copy, deviceImage.Width, deviceImage.Height, deviceImage.ImageMetadata);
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

internal sealed class ThreadedSkippableProcessor<TIn, TOut>(Func<TIn, TOut> process, Action<TOut> uiThread) : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(Math.Max(Environment.ProcessorCount - 1, 1));

    public void Dispose() => _semaphore.Dispose();

    private ulong _latestInput;
    private ulong _latestOutput;

    private static bool BumpTo(ref ulong field, ulong to)
    {
        var current = Interlocked.Read(ref field);
        while (true)
        {
            if (to <= current)
                return false;
            var cx = Interlocked.CompareExchange(ref field, to, current);
            if (cx == current)
                return true;
            current = cx;
        }
    }

    public void Feed(TIn input, ulong sequenceNumber)
    {
        if (!BumpTo(ref _latestInput, sequenceNumber))
            return;
        Try(Task.Run(async () =>
        {
            await _semaphore.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Interlocked.Read(ref _latestInput) != sequenceNumber)
                    return;
                var output = process(input);
                if (!BumpTo(ref _latestOutput, sequenceNumber))
                    return;
                Dispatcher.UIThread.Post(() =>
                {
                    if (Interlocked.Read(ref _latestOutput) != sequenceNumber)
                        return;
                    uiThread(output);
                });
            }
            finally
            {
                _semaphore.Release();
            }
        }));

    }
}
