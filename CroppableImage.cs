using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Scopie;

internal sealed class CroppableImage : Panel
{
    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both };
    private readonly CroppedBitmap _croppedBitmap = new();
    private readonly Rectangle _rectangle = new();

    private Point? _pressed;
    private Point _current;

    public CroppableImage()
    {
        RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.None);
        _image.Source = _croppedBitmap;
        Children.Add(_image);
        Children.Add(_rectangle);
    }

    public IImage? Bitmap
    {
        get => _croppedBitmap.Source;
        set
        {
            if (_croppedBitmap.Source is { } oldSource && (value == null || oldSource.Size != value.Size))
                ResetCropInternal();
            _croppedBitmap.Source = value;
            _image.Source = _croppedBitmap;
            _image.InvalidateMeasure(); // dunno why needed
        }
    }

    public PixelRect CurrentCrop => _croppedBitmap.SourceRect;
    public Size FullSize => _croppedBitmap.Source?.Size ?? new Size(0, 0);

    public Visual ImageToScreenReference => _image;

    public Matrix ImageToScreen
    {
        get
        {
            var renderSize = _image.Bounds.Size;
            var imageSize = FullSize;
            var crop = CurrentCrop;
            if (crop.Width <= 0 || crop.Height <= 0)
                crop = new PixelRect(0, 0, (int)imageSize.Width, (int)imageSize.Height);
            // The 0.5 is due to avalonia having the top left of a pixel be the coordinate. We want the middle of the pixel instead.
            return Matrix.CreateTranslation(-crop.X + 0.5, -crop.Y + 0.5) * Matrix.CreateScale(renderSize.Width / crop.Width, renderSize.Height / crop.Height);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Size? desiredSize = null;
        foreach (var control in Children)
        {
            if (desiredSize is { } size)
                control.Measure(size);
            else
            {
                // First control is the image. Use its desired size for the rest.
                control.Measure(availableSize);
                desiredSize = control.DesiredSize;
            }
        }
        return desiredSize ?? availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _image.Arrange(new Rect(new Point(0, 0), finalSize));
        var bounds = _image.Bounds;
        if (_pressed.HasValue)
        {
            var rect = DragRect;
            _rectangle.Arrange(new Rect(rect.Position + bounds.Position, rect.Size));
            _rectangle.Stroke = Brushes.Red;
            _rectangle.StrokeThickness = 1;
        }
        else
        {
            _rectangle.Stroke = null;
            _rectangle.Arrange(new Rect(new Point(0, 0), finalSize));
        }
        for (var i = 2; i < Children.Count; i++)
            Children[i].Arrange(bounds);
        return finalSize;
    }

    public void ResetCrop()
    {
        ResetCropInternal();
        _image.Source = _croppedBitmap;
    }

    private void ResetCropInternal()
    {
        _croppedBitmap.SourceRect = new PixelRect(0, 0, 0, 0);
        InvalidateArrange();
        _image.InvalidateArrange(); // idk why needed
    }

    private Rect DragRect
    {
        get
        {
            if (_pressed is not { } pressed)
                return new Rect(0, 0, 0, 0);
            var min = new Point(Math.Min(pressed.X, _current.X), Math.Min(pressed.Y, _current.Y));
            var max = new Point(Math.Max(pressed.X, _current.X), Math.Max(pressed.Y, _current.Y));
            return new Rect(min, max);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _pressed = _current = e.GetPosition(_image);
        InvalidateArrange();
        base.OnPointerPressed(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_pressed.HasValue)
        {
            var bitmapSize = _croppedBitmap.Size;
            var currentDisplaySize = _image.Bounds.Size;
            var rect = DragRect / new Vector(currentDisplaySize.Width, currentDisplaySize.Height) * new Vector(bitmapSize.Width, bitmapSize.Height);
            var currentPos = _croppedBitmap.SourceRect.Position;
            var pix = new PixelRect((int)Math.Round(rect.X) + currentPos.X, (int)Math.Round(rect.Y) + currentPos.Y, (int)Math.Round(rect.Width), (int)Math.Round(rect.Height));
            _croppedBitmap.SourceRect = pix;
            _image.Source = _croppedBitmap;
            InvalidateArrange();
            _image.InvalidateArrange(); // idk why needed
        }
        _pressed = null;
        base.OnPointerReleased(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var position = e.GetPosition(_image);
        if (_current != position)
        {
            _current = position;
            if (_pressed.HasValue)
                InvalidateArrange();
        }
        base.OnPointerMoved(e);
    }
}

internal sealed class HistogramDisplay : Control
{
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
        uint max = 0;
        foreach (var x in Histogram.Data)
            max = Math.Max(max, x);
        var size = Bounds.Size;
        for (int i = 0; i < Histogram.Data.Length - 1; i++)
        {
            var xC = (double)i / (Histogram.Data.Length - 1);
            var yC = (double)Histogram.Data[i] / max;
            var xN = (double)(i + 1) / (Histogram.Data.Length - 1);
            var yN = (double)Histogram.Data[i + 1] / max;
            var p1 = new Point(xC * size.Width, (1 - yC) * size.Height);
            var p2 = new Point(xN * size.Width, (1 - yN) * size.Height);
            context.DrawLine(RedPen, p1, p2);
        }
    }
}
