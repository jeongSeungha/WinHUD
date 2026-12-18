using System.Windows;
using System.Windows.Media;

namespace WinHud.App.Fullscreen;

/// <summary>전체 화면 HUD의 도형을 그릴 때 쓰는 것. 화면 스레드에서만 쓴다.</summary>
internal static class HudDrawing
{
    // 붓은 Theme의 몇 개뿐이라 펜을 한 번 만들어 다시 쓴다.
    private static readonly Dictionary<(Brush Brush, double Width, bool Round), Pen> Pens = new();

    /// <summary>brush와 width의 펜. round면 선의 끝이 둥글다.</summary>
    public static Pen Stroke(Brush brush, double width, bool round = false)
    {
        var key = (brush, width, round);
        if (!Pens.TryGetValue(key, out var pen))
        {
            pen = new Pen(brush, width);
            if (round)
            {
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
            }

            if (pen.CanFreeze)
            {
                pen.Freeze();
            }

            Pens[key] = pen;
        }

        return pen;
    }

    /// <summary>center에서 radius만큼 떨어진 점. 각도는 12시 방향에서 시계 방향으로 잰 도다.</summary>
    public static Point OnCircle(Point center, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(center.X + (radius * Math.Sin(radians)), center.Y - (radius * Math.Cos(radians)));
    }

    /// <summary>start에서 시계 방향으로 sweep만큼의 호를 그린다. 각도는 12시 방향에서 잰 도다.</summary>
    public static void Arc(DrawingContext drawing, Pen pen, Point center, double radius, double start, double sweep)
    {
        if (!(sweep > 0) || radius <= 0)
        {
            return;
        }

        if (sweep >= 360)
        {
            drawing.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var arc = new StreamGeometry();
        using (var figure = arc.Open())
        {
            figure.BeginFigure(OnCircle(center, radius, start), false, false);
            figure.ArcTo(
                OnCircle(center, radius, start + sweep),
                new Size(radius, radius),
                0,
                sweep > 180,
                SweepDirection.Clockwise,
                true,
                false);
        }

        arc.Freeze();
        drawing.DrawGeometry(null, pen, arc);
    }

    /// <summary>
    /// 점들을 이은 선을 처음부터 progress(0~1)만큼만 그린다. 등장 효과에서 선이 그려지는 모습에 쓴다.
    /// </summary>
    public static void PartialLine(DrawingContext drawing, Pen pen, IReadOnlyList<Point> points, double progress)
    {
        if (points.Count < 2 || !(progress > 0))
        {
            return;
        }

        var total = 0.0;
        for (var index = 1; index < points.Count; index++)
        {
            total += (points[index] - points[index - 1]).Length;
        }

        var left = total * Math.Min(progress, 1);
        for (var index = 1; index < points.Count && left > 0; index++)
        {
            var from = points[index - 1];
            var step = points[index] - from;
            var length = step.Length;
            if (length <= 0)
            {
                continue;
            }

            var to = length <= left ? points[index] : from + (step * (left / length));
            drawing.DrawLine(pen, from, to);
            left -= length;
        }
    }
}
