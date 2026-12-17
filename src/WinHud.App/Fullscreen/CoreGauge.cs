using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinHud.App.Drawing;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 전체 화면 HUD 가운데의 코어(06 문서 5절). 바깥부터 장식용 고리, 눈금 고리, CPU·GPU·메모리의 링, 안쪽 원이다.
/// 안쪽 원에는 부하 단계를 낱말로 적는다. 크기는 기준 배치(2560×1440)의 단위다.
/// </summary>
internal sealed class CoreGauge : Grid
{
    /// <summary>가운데에서 가장 바깥 고리까지의 거리. 요소의 크기는 이것의 두 배다.</summary>
    public const double Extent = 340;

    /// <summary>지시선이 닿는 원의 반지름. 눈금 고리의 바깥이다.</summary>
    public const double AnchorRadius = 317;

    private const double FarOrbitRadius = 333;
    private const double OrbitRadius = 317;
    private const double TickRadius = 291;
    private const double TickLength = 16;
    private const int TickCount = 120;
    private const double BackdropRadius = 275;
    private const double CpuRadius = 250;
    private const double GpuRadius = 218;
    private const double MemoryRadius = 186;
    private const double RingWidth = 14;
    private const double DiscRadius = 150;
    private const double DotRadius = 136;

    private readonly Orbit _orbit = new();
    private readonly Rings _rings = new();
    private readonly HudText _word = new(Theme.Mono, 37, Theme.Value, 4);
    private CoreView? _shown;

    public CoreGauge()
    {
        Width = 2 * Extent;
        Height = 2 * Extent;
        IsHitTestVisible = false;

        Children.Add(new Ticks());
        Children.Add(_orbit);
        Children.Add(_rings);

        var words = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var load = new HudText(Theme.Mono, 17, Theme.Header, 5) { Text = "LOAD", HorizontalAlignment = HorizontalAlignment.Center };
        var caption = new HudText(Theme.Mono, 12.5, Theme.Label, 2.5)
        {
            Text = "CPU · GPU · MEM",
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0),
        };
        _word.HorizontalAlignment = HorizontalAlignment.Center;
        _word.Margin = new Thickness(0, 6, 0, 0);
        _word.Text = DisplayFormat.Missing;
        words.Children.Add(load);
        words.Children.Add(_word);
        words.Children.Add(caption);
        Children.Add(words);
    }

    /// <summary>view를 그린다. at을 주면 링이 그 시각부터 0.2초 동안 새 값으로 움직이고, 안 주면 바로 바뀐다.</summary>
    public void Draw(CoreView view, TimeSpan? at)
    {
        var shown = _shown;
        _shown = view;
        if (view.Cpu != shown?.Cpu)
        {
            _rings.Set(0, view.Cpu, at);
        }

        if (view.Gpu != shown?.Gpu)
        {
            _rings.Set(1, view.Gpu, at);
        }

        if (view.Memory != shown?.Memory)
        {
            _rings.Set(2, view.Memory, at);
        }

        if (view.Load != shown?.Load || view.LoadLevel != shown?.LoadLevel)
        {
            _word.Text = view.Load;
            _word.Brush = Theme.Number(view.LoadLevel);
            _rings.SetEdge(Theme.Gauge(view.LoadLevel));
        }
    }

    /// <summary>움직이는 링을 now의 자리로 옮긴다. 프레임마다 부른다.</summary>
    public void Frame(TimeSpan now) => _rings.Frame(now);

    /// <summary>장식용 고리를 degrees만큼 돌려 놓는다.</summary>
    public void Turn(double degrees) => _orbit.Turn(degrees);

    private static Point Center(FrameworkElement element) => new(element.ActualWidth / 2, element.ActualHeight / 2);

    /// <summary>움직이지 않는 것: 코어 뒤의 옅은 원과 눈금 고리.</summary>
    private sealed class Ticks : FrameworkElement
    {
        protected override void OnRender(DrawingContext drawing)
        {
            var center = Center(this);
            drawing.DrawEllipse(Theme.CoreBackdrop, null, center, BackdropRadius, BackdropRadius);

            var pen = HudDrawing.Stroke(Theme.PanelBorder, 2.6);
            for (var tick = 0; tick < TickCount; tick++)
            {
                var degrees = tick * 360.0 / TickCount;
                drawing.DrawLine(
                    pen,
                    HudDrawing.OnCircle(center, TickRadius - (TickLength / 2), degrees),
                    HudDrawing.OnCircle(center, TickRadius + (TickLength / 2), degrees));
            }
        }
    }

    /// <summary>장식용 고리. 끊어진 호 몇 개이고, 통째로 돈다. 도는 동안 다시 그리지 않고 돌려 놓기만 한다.</summary>
    private sealed class Orbit : FrameworkElement
    {
        // 호의 시작 각도와 길이(도). 12시 방향에서 시계 방향으로 잰다.
        private static readonly (double Start, double Sweep)[] Arcs = { (62, 75), (169, 21), (206, 98) };
        private static readonly (double Start, double Sweep)[] FarArcs = { (230, 33), (50, 33) };

        private readonly RotateTransform _rotate = new();

        public Orbit()
        {
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = _rotate;
        }

        public void Turn(double degrees) => _rotate.Angle = degrees;

        protected override void OnRender(DrawingContext drawing)
        {
            var center = Center(this);
            var pen = HudDrawing.Stroke(Theme.PanelBorder, 3.2);
            foreach (var (start, sweep) in Arcs)
            {
                HudDrawing.Arc(drawing, pen, center, OrbitRadius, start, sweep);
            }

            var far = HudDrawing.Stroke(Theme.Faint, 1.6);
            foreach (var (start, sweep) in FarArcs)
            {
                HudDrawing.Arc(drawing, far, center, FarOrbitRadius, start, sweep);
            }
        }
    }

    /// <summary>CPU·GPU·메모리의 링과 안쪽 원.</summary>
    private sealed class Rings : FrameworkElement
    {
        private static readonly Pen DotPen = MakeDotPen();

        private readonly Ring[] _rings = { new(CpuRadius), new(GpuRadius), new(MemoryRadius) };
        private Brush _edge = Theme.Line;

        public void Set(int index, GaugeRow row, TimeSpan? at)
        {
            var ring = _rings[index];
            var target = double.IsNaN(row.Fraction) ? 0 : Math.Clamp(row.Fraction, 0, 1);
            ring.Brush = Theme.Gauge(row.Level);
            ring.IsStale = row.IsStale;
            if (at is { } now)
            {
                ring.Tween.MoveTo(target, now);
                ring.IsMoving = true;
            }
            else
            {
                ring.Tween.Set(target);
                ring.Value = target;
                ring.IsMoving = false;
            }

            InvalidateVisual();
        }

        public void SetEdge(Brush brush)
        {
            _edge = brush;
            InvalidateVisual();
        }

        public void Frame(TimeSpan now)
        {
            var moved = false;
            foreach (var ring in _rings)
            {
                if (ring.IsMoving)
                {
                    ring.Value = ring.Tween.At(now);
                    ring.IsMoving = ring.Tween.IsMoving(now);
                    moved = true;
                }
            }

            if (moved)
            {
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawing)
        {
            var center = Center(this);
            var track = HudDrawing.Stroke(Theme.Track, RingWidth);
            foreach (var ring in _rings)
            {
                drawing.DrawEllipse(null, track, center, ring.Radius, ring.Radius);
                if (ring.Value <= 0)
                {
                    continue;
                }

                if (ring.IsStale)
                {
                    drawing.PushOpacity(Theme.StaleOpacity);
                }

                HudDrawing.Arc(drawing, HudDrawing.Stroke(ring.Brush, RingWidth, round: true), center, ring.Radius, 0, ring.Value * 360);
                if (ring.IsStale)
                {
                    drawing.Pop();
                }
            }

            drawing.DrawEllipse(Theme.CoreDisc, HudDrawing.Stroke(_edge, 2.6), center, DiscRadius, DiscRadius);
            drawing.DrawEllipse(null, DotPen, center, DotRadius, DotRadius);
        }

        private static Pen MakeDotPen()
        {
            var pen = new Pen(Theme.Faint, 1.6) { DashStyle = new DashStyle(new double[] { 4, 6 }, 0) };
            pen.Freeze();
            return pen;
        }

        private sealed class Ring
        {
            public Ring(double radius) => Radius = radius;

            public double Radius { get; }

            public Tween Tween { get; } = new();

            public double Value { get; set; }

            public bool IsMoving { get; set; }

            public bool IsStale { get; set; }

            public Brush Brush { get; set; } = Theme.Line;
        }
    }
}
