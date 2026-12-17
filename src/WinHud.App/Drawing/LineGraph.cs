using System.Windows;
using System.Windows.Media;
using WinHud.Core.Display;

namespace WinHud.App.Drawing;

/// <summary>
/// 긴 형식의 선 그래프(05 문서 14.4절). 점은 0~1로 맞춘 높이이고, 오래된 것이 왼쪽, 최근 것이 오른쪽 끝이다.
/// 빈 칸(null)에서는 선을 잇지 않는다. 앞뒤가 빈 칸인 점 하나는 작은 점으로 그린다.
/// 이어진 선마다 그 아래를 선의 색으로 옅게 채운다. 빈 칸은 채우지 않는다. 선이 여럿이면 면이 겹쳐 보인다.
/// 움직이는 효과는 없다. 1초에 한 번 새 점이 들어올 때 다시 그린다.
/// </summary>
internal sealed class LineGraph : FrameworkElement
{
    private const double Thickness = 1.5;
    private const double FillOpacity = 0.3;

    private static readonly Pen FramePen = FrozenPen(Theme.Track, 1);
    private static readonly Dictionary<Brush, Brush> FillBrushes = new();

    private readonly List<(GraphLine Line, Brush Brush)> _lines = new();

    /// <summary>그릴 선들을 바꾼다. 앞의 것은 지운다. 뒤에 넣은 선이 위에 그려진다.</summary>
    public void Draw(params (GraphLine Line, Brush Brush)[] lines)
    {
        _lines.Clear();
        _lines.AddRange(lines);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // 위와 아래의 가는 선이 0과 맨 위를 알려준다.
        drawing.DrawLine(FramePen, new Point(0, 0.5), new Point(width, 0.5));
        drawing.DrawLine(FramePen, new Point(0, height - 0.5), new Point(width, height - 0.5));

        // 선의 두께만큼 안쪽에 그려서 0과 100%의 선이 잘리지 않게 한다.
        var top = Thickness;
        var span = height - (2 * Thickness);
        foreach (var (line, brush) in _lines)
        {
            DrawLine(drawing, line.Points, brush, width, top, span);
        }
    }

    private static void DrawLine(DrawingContext drawing, IReadOnlyList<double?> points, Brush brush, double width, double top, double span)
    {
        if (points.Count < 2)
        {
            return;
        }

        var step = width / (points.Count - 1);
        var bottom = top + span;
        Point At(int index) => new(index * step, top + (span * (1 - Math.Clamp(points[index]!.Value, 0, 1))));

        var path = new StreamGeometry();
        var area = new StreamGeometry();
        var dots = new List<Point>();
        using (var figure = path.Open())
        using (var fill = area.Open())
        {
            var index = 0;
            while (index < points.Count)
            {
                if (points[index] is null)
                {
                    index++;
                    continue;
                }

                var start = index;
                while (index + 1 < points.Count && points[index + 1] is not null)
                {
                    index++;
                }

                if (start == index)
                {
                    dots.Add(At(start));
                }
                else
                {
                    figure.BeginFigure(At(start), false, false);
                    for (var next = start + 1; next <= index; next++)
                    {
                        figure.LineTo(At(next), true, true);
                    }

                    // 채우는 면: 0의 높이에서 올라가 선을 따라간 뒤 0으로 내려와 닫는다.
                    fill.BeginFigure(new Point(start * step, bottom), true, true);
                    for (var next = start; next <= index; next++)
                    {
                        fill.LineTo(At(next), false, false);
                    }

                    fill.LineTo(new Point(index * step, bottom), false, false);
                }

                index++;
            }
        }

        area.Freeze();
        drawing.DrawGeometry(FillBrush(brush), null, area);
        path.Freeze();
        drawing.DrawGeometry(null, FrozenPen(brush, Thickness), path);
        foreach (var dot in dots)
        {
            drawing.DrawEllipse(brush, null, dot, Thickness, Thickness);
        }
    }

    /// <summary>선의 색을 옅게 한 채우기 색. 상태 색은 몇 개뿐이라 한 번 만든 것을 다시 쓴다.</summary>
    private static Brush FillBrush(Brush line)
    {
        if (!FillBrushes.TryGetValue(line, out var fill))
        {
            fill = line.CloneCurrentValue();
            fill.Opacity = FillOpacity;
            fill.Freeze();
            FillBrushes[line] = fill;
        }

        return fill;
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round };
        if (pen.CanFreeze)
        {
            pen.Freeze();
        }

        return pen;
    }
}
