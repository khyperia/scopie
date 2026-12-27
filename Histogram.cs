using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Scopie;

internal readonly record struct Histogram(uint[] Data);

internal sealed class HistogramDisplay : Control
{
    private double _left;
    private double _right = 1;

    public Histogram Histogram
    {
        get;
        set
        {
            if (ReferenceEquals(field.Data, value.Data))
                return;
            field = value;
            InvalidateVisual();
        }
    }

    public HistogramDisplay()
    {
        ClipToBounds = true;
    }

    private static readonly IPen RedPen = new Pen(Brushes.Red);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Histogram.Data is null)
            return;
        uint max = 1;
        foreach (var x in Histogram.Data.AsSpan()[(int)Math.Floor(_left * Histogram.Data.Length)..(int)Math.Ceiling(_right * Histogram.Data.Length)])
            max = Math.Max(max, x);
        var size = Bounds.Size;
        var mul = 1 / (_right - _left);
        var off = -_left * mul;
        for (int i = 0; i < Histogram.Data.Length - 1; i++)
        {
            var xC = (double)i / (Histogram.Data.Length - 1) * mul + off;
            var yC = (double)Histogram.Data[i] / max;
            var xN = (double)(i + 1) / (Histogram.Data.Length - 1) * mul + off;
            var yN = (double)Histogram.Data[i + 1] / max;
            var p1 = new Point(xC * size.Width, (1 - yC) * size.Height);
            var p2 = new Point(xN * size.Width, (1 - yN) * size.Height);
            context.DrawLine(RedPen, p1, p2);
        }
    }

    public void PointerWheelDoohickey(PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        var position = e.GetPosition(this);
        var pos = position.X / Bounds.Width;
        var zoomCenter = double.Lerp(_left, _right, pos);
        var mul = Math.Exp(e.Delta.Y * -0.2);
        _left = Math.Clamp((_left - zoomCenter) * mul + zoomCenter, 0, 1);
        _right = Math.Clamp((_right - zoomCenter) * mul + zoomCenter, 0, 1);
        InvalidateArrange();
    }
}

