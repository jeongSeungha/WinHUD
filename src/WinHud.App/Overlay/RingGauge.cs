using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WinHud.App.Drawing;

namespace WinHud.App.Overlay;

/// <summary>
/// 링 게이지. 빈 고리 위에 값만큼의 호를 12시 방향에서 시계 방향으로 그린다.
/// 값이 바뀌면 0.2초 동안 새 값으로 움직인다(05 문서 6절).
/// </summary>
internal sealed class RingGauge : FrameworkElement
{
    public const double StrokeWidth = 3;

    public static readonly TimeSpan Tween = TimeSpan.FromSeconds(0.2);

    // 움직이는 동안 그리는 횟수의 상한(초당). 모니터의 주사율만큼 그리면 움직일 때마다 CPU를 더 쓴다.
    private const int TweenFrameRate = 30;

    /// <summary>찬 비율. 0에서 1이다.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(RingGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(RingGauge),
        new FrameworkPropertyMetadata(Theme.Line, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Pen TrackPen = FrozenPen(Theme.Track);

    private double _target;

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>게이지를 fraction(0~1)으로 옮긴다.</summary>
    public void MoveTo(double fraction)
    {
        var target = Math.Clamp(fraction, 0, 1);
        if (target == _target)
        {
            return;
        }

        _target = target;
        var tween = new DoubleAnimation(target, new Duration(Tween));
        Timeline.SetDesiredFrameRate(tween, TweenFrameRate);
        BeginAnimation(ValueProperty, tween);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var radius = (Math.Min(ActualWidth, ActualHeight) - StrokeWidth) / 2;
        if (radius <= 0)
        {
            return;
        }

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        drawing.DrawEllipse(null, TrackPen, center, radius, radius);

        var value = Math.Clamp(Value, 0, 1);
        if (value <= 0)
        {
            return;
        }

        var pen = FrozenPen(Stroke);
        if (value >= 1)
        {
            drawing.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var angle = value * 2 * Math.PI;
        var start = new Point(center.X, center.Y - radius);
        var end = new Point(center.X + (radius * Math.Sin(angle)), center.Y - (radius * Math.Cos(angle)));
        var arc = new StreamGeometry();
        using (var figure = arc.Open())
        {
            figure.BeginFigure(start, false, false);
            figure.ArcTo(end, new Size(radius, radius), 0, angle > Math.PI, SweepDirection.Clockwise, true, false);
        }

        arc.Freeze();
        drawing.DrawGeometry(null, pen, arc);
    }

    private static Pen FrozenPen(Brush brush)
    {
        var pen = new Pen(brush, StrokeWidth);
        if (pen.CanFreeze)
        {
            pen.Freeze();
        }

        return pen;
    }
}
