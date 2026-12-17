using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WinHud.App.Drawing;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 전체 화면 HUD의 글자 한 줄(06 문서 5절). 자간을 넓힐 수 있고, 패널 밖에 놓이는 글자에는 어두운 테두리를 두른다.
/// 밝은 창이 뒤에 있어도 읽히게 하려는 것이다. 흐림 효과는 쓰지 않는다.
/// 자간은 영문 머리글에만 쓴다. 글자를 하나씩 놓으므로 합쳐지는 글자가 있는 글에는 맞지 않는다.
/// </summary>
internal sealed class HudText : FrameworkElement
{
    private const double OutlineWidth = 4.5;

    private static readonly Pen OutlinePen = MakeOutlinePen();

    private readonly Typeface _typeface;
    private readonly double _size;
    private readonly double _spacing;
    private readonly bool _outlined;
    private Brush _brush;
    private string _text = "";
    private Geometry? _glyphs;
    private Size _extent;

    /// <summary>spacing은 글자 사이에 더 띄우는 간격이다. outlined면 어두운 테두리를 두른다.</summary>
    public HudText(FontFamily font, double size, Brush brush, double spacing = 0, bool outlined = false)
    {
        _typeface = new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        _size = size;
        _brush = brush;
        _spacing = spacing;
        _outlined = outlined;
        IsHitTestVisible = false;
        Build();
    }

    public string Text
    {
        get => _text;
        set
        {
            var text = value ?? "";
            if (text == _text)
            {
                return;
            }

            _text = text;
            Build();
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public Brush Brush
    {
        get => _brush;
        set
        {
            if (ReferenceEquals(value, _brush))
            {
                return;
            }

            _brush = value;
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => _extent;

    protected override void OnRender(DrawingContext drawing)
    {
        if (_glyphs is null)
        {
            return;
        }

        if (_outlined)
        {
            drawing.DrawGeometry(null, OutlinePen, _glyphs);
        }

        drawing.DrawGeometry(_brush, null, _glyphs);
    }

    private static Pen MakeOutlinePen()
    {
        var pen = new Pen(Theme.TextOutline, OutlineWidth) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    // 글자를 도형으로 바꿔 둔다. 글이 바뀔 때만 다시 만든다.
    private void Build()
    {
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (_text.Length == 0)
        {
            // 글이 비어도 줄의 높이는 지킨다. 값이 들어올 때 배치가 움직이지 않게 한다.
            _glyphs = null;
            _extent = new Size(0, Format("0", dip).Height);
            return;
        }

        if (_spacing <= 0)
        {
            var line = Format(_text, dip);
            _glyphs = line.BuildGeometry(new Point(0, 0));
            _glyphs.Freeze();
            _extent = new Size(line.WidthIncludingTrailingWhitespace, line.Height);
            return;
        }

        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        var left = 0.0;
        var height = 0.0;
        foreach (var character in _text)
        {
            var glyph = Format(character.ToString(), dip);
            group.Children.Add(glyph.BuildGeometry(new Point(left, 0)));
            left += glyph.WidthIncludingTrailingWhitespace + _spacing;
            height = Math.Max(height, glyph.Height);
        }

        group.Freeze();
        _glyphs = group;
        _extent = new Size(Math.Max(0, left - _spacing), height);
    }

    private FormattedText Format(string text, double pixelsPerDip) => new(
        text,
        CultureInfo.CurrentUICulture,
        FlowDirection.LeftToRight,
        _typeface,
        _size,
        Brushes.White,
        pixelsPerDip);
}
