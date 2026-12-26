using WatneyAstrometry.Core.Image;

namespace Scopie;

internal readonly record struct DeviceImageMetadata(DateTime DownloadTime)
{
    private static ulong SequenceNumberCounter;
    public readonly ulong SequenceNumber = Interlocked.Add(ref SequenceNumberCounter, 1);
}

internal abstract record DeviceImage(uint Width, uint Height, DeviceImageMetadata ImageMetadata) : IImage
{
    public void Dispose()
    {
    }

    internal abstract DeviceImage WidthMetadata(DeviceImageMetadata ImageMetadata);

    public abstract Stream PixelDataStream { get; }
    public abstract long PixelDataStreamOffset { get; }
    public abstract long PixelDataStreamLength { get; }
    public abstract Metadata Metadata { get; }
}

internal sealed record DeviceImage<T>(T[] Data, uint Width, uint Height, DeviceImageMetadata ImageMetadata) : DeviceImage(Width, Height, ImageMetadata) where T : unmanaged
{
    internal override DeviceImage WidthMetadata(DeviceImageMetadata m)
    {
        return new DeviceImage<T>(Data, Width, Height, m);
    }

    public T this[uint x, uint y]
    {
        get => Data[y * Width + x];
        set => Data[y * Width + x] = value;
    }

    public override Stream PixelDataStream
    {
        get
        {
            if (typeof(T) == typeof(ushort))
            {
                // Watney expects big endian
                var us = (ushort[])(object)Data;
                var tmp = new byte[Data.Length * 2];
                for (var i = 0; i < Data.Length; i++)
                {
                    var idx = i * 2;
                    tmp[idx] = (byte)(us[i] >> 8);
                    tmp[idx + 1] = (byte)us[i];
                }

                return new MemoryStream(tmp, false);
            }

            if (typeof(T) == typeof(byte))
                return new MemoryStream((byte[])(object)Data, false);

            throw new Exception("Unsupported datatype " + typeof(T));
        }
    }

    public override long PixelDataStreamOffset => 0;

    public override long PixelDataStreamLength
    {
        get
        {
            unsafe
            {
                return Data.Length * sizeof(T);
            }
        }
    }

    public override Metadata Metadata
    {
        get
        {
            int sizeofT;
            unsafe
            {
                sizeofT = sizeof(T);
            }

            return new Metadata
            {
                BitsPerPixel = sizeofT * 8,
                ImageWidth = (int)Width,
                ImageHeight = (int)Height,
            };
        }
    }
}
