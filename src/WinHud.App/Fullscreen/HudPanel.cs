using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinHud.App.Drawing;
using WinHud.App.Overlay;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 전체 화면 HUD의 패널 하나(06 문서 5절 "분위기"). 어두운 바탕(불투명도 0.75)에 얇은 테두리를 두르고
/// 두 모서리(왼쪽 위, 오른쪽 아래)만 굵게 긋는다. 머리글은 작은 영문 대문자를 넓은 자간으로 쓰고,
/// 같은 줄의 오른쪽에 짧은 상태를 적는다. 바탕만 반투명하고 선·글자·그래프는 불투명하다.
/// </summary>
internal abstract class HudPanel : Grid
{
    /// <summary>테두리와 내용 사이의 여백(좌우).</summary>
    public const double Inset = 26;

    private const double InsetY = 18;

    private readonly Outline _outline = new();
    private readonly Grid _content = new() { Margin = new Thickness(Inset, InsetY, Inset, InsetY) };
    private readonly TextBlock _status = OverlayPanel.Text(Theme.Korean, 14.5, Theme.Label);

    /// <summary>title이 null이면 머리글 줄이 없다.</summary>
    protected HudPanel(string? title)
    {
        IsHitTestVisible = false;
        Children.Add(_outline);
        Children.Add(_content);

        _content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _content.RowDefinitions.Add(new RowDefinition());
        if (title is not null)
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            var name = new HudText(Theme.Mono, 18, Theme.Header, 3.5)
            {
                Text = title,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _status.HorizontalAlignment = HorizontalAlignment.Right;
            header.Children.Add(name);
            header.Children.Add(_status);
            _content.Children.Add(header);
        }

        SetRow(Body, 1);
        _content.Children.Add(Body);
    }

    /// <summary>머리글 아래의 내용. 위에서 아래로 쌓인다.</summary>
    protected StackPanel Body { get; } = new();

    /// <summary>머리글 줄의 오른쪽에 적는 짧은 상태.</summary>
    protected void SetStatus(string? text, bool dimmed = false)
    {
        _status.Text = text ?? "";
        _status.Opacity = OverlayPanel.Dim(dimmed);
    }

    /// <summary>등장 효과. outline은 테두리가 그려진 비율이고 content는 내용의 불투명도다(둘 다 0~1).</summary>
    public void SetEntrance(double outline, double content)
    {
        _outline.Progress = outline;
        _content.Opacity = content;
    }

    /// <summary>움직이는 막대를 now의 자리로 옮긴다. 프레임마다 부른다.</summary>
    public virtual void Frame(TimeSpan now)
    {
    }

    /// <summary>패널 안의 한 줄에 쓰는 글자. 길면 끝을 줄인다.</summary>
    protected static TextBlock Line(FontFamily font, double size, Brush brush)
    {
        var text = OverlayPanel.Text(font, size, brush);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        return text;
    }

    /// <summary>그래프나 값의 이름으로 쓰는 작은 영문 글자.</summary>
    protected static TextBlock Caption(string text)
    {
        var caption = OverlayPanel.Text(Theme.Mono, 14.5, Theme.Label);
        caption.Text = text;
        return caption;
    }

    /// <summary>왼쪽에 이름, 오른쪽에 값이 놓인 한 줄.</summary>
    protected static Grid Pair(UIElement left, UIElement right, double height)
    {
        var row = new Grid { Height = height };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SetColumn(right, 1);
        row.Children.Add(left);
        row.Children.Add(right);
        return row;
    }

    /// <summary>바탕과 테두리. Progress만큼만 그린다(등장 효과).</summary>
    private sealed class Outline : FrameworkElement
    {
        private const double Corner = 8;
        private const double BorderWidth = 1.9;
        private const double AccentWidth = 3.6;
        private const double AccentRun = 46;
        private const double AccentRise = 24;

        private double _progress = 1;

        public double Progress
        {
            get => _progress;
            set
            {
                if (value != _progress)
                {
                    _progress = value;
                    InvalidateVisual();
                }
            }
        }

        protected override void OnRender(DrawingContext drawing)
        {
            var width = ActualWidth;
            var height = ActualHeight;
            if (width <= 2 * Corner || height <= 2 * Corner || !(_progress > 0))
            {
                return;
            }

            // 테두리의 두께만큼 안쪽에 그려서 선이 잘리지 않게 한다.
            var half = AccentWidth / 2;
            var bounds = new Rect(half, half, width - AccentWidth, height - AccentWidth);
            var drawn = Math.Min(_progress, 1);
            if (drawn < 1)
            {
                drawing.PushOpacity(drawn);
            }

            drawing.DrawRoundedRectangle(Theme.PanelBackdrop, null, bounds, Corner, Corner);
            DrawAccents(drawing, bounds);
            if (drawn < 1)
            {
                drawing.Pop();
            }

            drawing.DrawRoundedRectangle(null, BorderPen(bounds, drawn), bounds, Corner, Corner);
        }

        // 테두리를 처음부터 drawn만큼만 긋는 펜. 긴 점선 한 토막으로 그 길이만 보이게 한다.
        private static Pen BorderPen(Rect bounds, double drawn)
        {
            if (drawn >= 1)
            {
                return HudDrawing.Stroke(Theme.PanelBorder, BorderWidth);
            }

            var around = 2 * (bounds.Width + bounds.Height);
            var pen = new Pen(Theme.PanelBorder, BorderWidth)
            {
                DashStyle = new DashStyle(new[] { around * drawn / BorderWidth, 2 * around / BorderWidth }, 0),
            };
            pen.Freeze();
            return pen;
        }

        private static void DrawAccents(DrawingContext drawing, Rect bounds)
        {
            var accents = new StreamGeometry();
            using (var figure = accents.Open())
            {
                figure.BeginFigure(new Point(bounds.Left, bounds.Top + Corner + AccentRise), false, false);
                figure.LineTo(new Point(bounds.Left, bounds.Top + Corner), true, true);
                figure.ArcTo(new Point(bounds.Left + Corner, bounds.Top), new Size(Corner, Corner), 0, false, SweepDirection.Clockwise, true, true);
                figure.LineTo(new Point(bounds.Left + Corner + AccentRun, bounds.Top), true, true);

                figure.BeginFigure(new Point(bounds.Right, bounds.Bottom - Corner - AccentRise), false, false);
                figure.LineTo(new Point(bounds.Right, bounds.Bottom - Corner), true, true);
                figure.ArcTo(new Point(bounds.Right - Corner, bounds.Bottom), new Size(Corner, Corner), 0, false, SweepDirection.Clockwise, true, true);
                figure.LineTo(new Point(bounds.Right - Corner - AccentRun, bounds.Bottom), true, true);
            }

            accents.Freeze();
            drawing.DrawGeometry(null, HudDrawing.Stroke(Theme.Line, AccentWidth), accents);
        }
    }
}
