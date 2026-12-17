using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WinHud.App.Drawing;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 논리 프로세서마다 세로 막대 하나(06 문서 5절 SYSTEM DIAGNOSTICS). 값은 0~1이다.
/// 값이 바뀌면 0.2초 동안 새 값으로 움직인다. 막대의 수가 바뀌면 바로 바뀐다.
/// </summary>
internal sealed class CoreBars : FrameworkElement
{
    private const double Gap = 3;

    private double[] _from = Array.Empty<double>();
    private double[] _to = Array.Empty<double>();
    private double[] _shown = Array.Empty<double>();
    private TimeSpan _start;
    private bool _moving;

    /// <summary>at을 주면 그 시각부터 움직이고, 안 주면 바로 바뀐다.</summary>
    public void Set(IReadOnlyList<double> values, TimeSpan? at)
    {
        var to = values.Select(value => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1)).ToArray();
        if (at is { } now && to.Length == _shown.Length && to.Length > 0)
        {
            _from = (double[])_shown.Clone();
            _to = to;
            _start = now;
            _moving = true;
            return;
        }

        _to = to;
        _shown = (double[])to.Clone();
        _moving = false;
        InvalidateVisual();
    }

    public void Frame(TimeSpan now)
    {
        if (!_moving)
        {
            return;
        }

        var progress = Math.Clamp((now - _start) / Tween.Duration, 0, 1);
        for (var index = 0; index < _shown.Length; index++)
        {
            _shown[index] = _from[index] + ((_to[index] - _from[index]) * progress);
        }

        _moving = progress < 1;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        var count = _shown.Length;
        if (width <= 0 || height <= 0 || count == 0)
        {
            return;
        }

        var bar = Math.Max(1, (width - (Gap * (count - 1))) / count);
        for (var index = 0; index < count; index++)
        {
            var left = index * (bar + Gap);
            drawing.DrawRectangle(Theme.Track, null, new Rect(left, 0, bar, height));
            var filled = height * _shown[index];
            if (filled > 0)
            {
                drawing.DrawRectangle(Theme.Line, null, new Rect(left, height - filled, bar, filled));
            }
        }
    }
}

/// <summary>
/// 오늘 하루(0시~24시)의 가로 타임라인(06 문서 5절 SCHEDULE). 일정을 구간으로 놓고 지금 시각에 세로선을 긋는다.
/// 종일 일정이 있으면 타임라인 위에 가는 줄을 긋는다. 자리는 모두 0~1이다.
/// </summary>
internal sealed class DayTimeline : FrameworkElement
{
    /// <summary>요소의 높이: 종일 줄, 막대, 시각 눈금.</summary>
    public const double TotalHeight = 44;

    private const double BarTop = 8;
    private const double BarHeight = 14;
    private const double MinBlock = 3;
    private const double LabelSize = 12;

    private static readonly int[] Hours = { 0, 6, 12, 18, 24 };
    private static readonly Typeface LabelFace = new(Theme.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private IReadOnlyList<TimeBlock> _blocks = Array.Empty<TimeBlock>();
    private double _now;
    private bool _allDay;

    public DayTimeline() => Height = TotalHeight;

    public void Set(IReadOnlyList<TimeBlock> blocks, double now, bool allDay)
    {
        _blocks = blocks;
        _now = now;
        _allDay = allDay;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var width = ActualWidth;
        if (width <= 0)
        {
            return;
        }

        if (_allDay)
        {
            drawing.DrawRectangle(Theme.Line, null, new Rect(0, 0, width, 3));
        }

        drawing.DrawRoundedRectangle(Theme.Track, null, new Rect(0, BarTop, width, BarHeight), 3, 3);
        foreach (var block in _blocks)
        {
            var start = Math.Clamp(block.Start, 0, 1) * width;
            var end = Math.Clamp(block.End, 0, 1) * width;
            var length = Math.Min(Math.Max(MinBlock, end - start), width - start);
            if (length > 0)
            {
                drawing.DrawRectangle(Theme.Line, null, new Rect(start, BarTop, length, BarHeight));
            }
        }

        var tick = HudDrawing.Stroke(Theme.Label, 1);
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var labelTop = BarTop + BarHeight + 5;
        foreach (var hour in Hours)
        {
            var left = width * hour / 24.0;
            drawing.DrawLine(tick, new Point(left, BarTop + BarHeight), new Point(left, BarTop + BarHeight + 4));

            var label = new FormattedText(
                hour.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                LabelFace,
                LabelSize,
                Theme.Label,
                dip);

            // 양 끝의 숫자는 안쪽으로 붙이고 가운데 것들은 눈금의 가운데에 둔다.
            var at = hour == 0 ? 0 : hour == 24 ? width - label.Width : left - (label.Width / 2);
            drawing.DrawText(label, new Point(at, labelTop));
        }

        // 지금 시각의 세로선은 막대보다 위아래로 조금 길다.
        var now = Math.Clamp(_now, 0, 1) * width;
        drawing.DrawLine(HudDrawing.Stroke(Theme.Value, 2), new Point(now, BarTop - 4), new Point(now, BarTop + BarHeight + 4));
    }
}
