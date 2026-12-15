using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WinHud.Experiments.RenderProbe;

/// <summary>
/// 전체 화면 HUD를 흉내 낸 창. 회전하는 링, 스캔 라인, 테두리가 그려지는 효과를 돌리면서
/// 프레임이 그려진 시각을 모은다. 준비 시간이 지난 뒤부터 정해진 시간만큼 재고 스스로 닫힌다.
/// </summary>
internal sealed class ProbeWindow : Window
{
    private static readonly Brush LineBrush = Frozen(Color.FromRgb(0x3D, 0xE0, 0xE0));
    private static readonly Brush OpaqueBackground = Frozen(Color.FromRgb(0x05, 0x08, 0x0C));
    private static readonly FontFamily Mono = new("Consolas");

    private readonly List<TimeSpan> _frames = new();
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _watchdog;
    private readonly TimeSpan _warmup;
    private readonly TimeSpan _measure;
    private TimeSpan? _lastRenderingTime;
    private bool _finished;

    public ProbeWindow(bool transparent, double backgroundOpacity, TimeSpan warmup, TimeSpan measure)
    {
        _warmup = warmup;
        _measure = measure;

        Title = "WinHUD render probe";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        AllowsTransparency = transparent;
        Background = transparent ? Brushes.Transparent : OpaqueBackground;
        Content = BuildScene(Width, Height, backgroundOpacity);

        // 창이 뜨지 않거나 화면이 그려지지 않는 환경에서도 끝나도록 시간 한도를 둔다.
        _watchdog = new DispatcherTimer { Interval = warmup + measure + TimeSpan.FromSeconds(10) };
        _watchdog.Tick += (_, _) => Finish("watchdog");
        _watchdog.Start();

        ContentRendered += StartMeasuring;
        KeyDown += StopOnEscape;
    }

    /// <summary>준비 시간이 지난 뒤 프레임이 그려진 시각들.</summary>
    public IReadOnlyList<TimeSpan> Frames => _frames;

    /// <summary>측정을 다 하지 못하고 멈춘 이유. 끝까지 쟀으면 null이다.</summary>
    public string? StopReason { get; private set; }

    public double DpiScale { get; private set; } = 1.0;

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Grid BuildScene(double width, double height, double backgroundOpacity)
    {
        var root = new Grid();
        root.Children.Add(new Rectangle { Fill = Brushes.Black, Opacity = backgroundOpacity });

        var canvas = new Canvas { Width = width, Height = height };
        root.Children.Add(canvas);

        AddRing(canvas, width / 2, height / 2, 560, 2, new double[] { 40, 12 }, 24, true);
        AddRing(canvas, width / 2, height / 2, 460, 6, new double[] { 18, 6, 4, 6 }, 14, false);
        AddRing(canvas, width / 2, height / 2, 360, 3, new double[] { 60, 20 }, 9, true);

        var clock = MakeText("12:34:56", 64);
        clock.Width = 400;
        clock.TextAlignment = TextAlignment.Center;
        Canvas.SetLeft(clock, width / 2 - 200);
        Canvas.SetTop(clock, height / 2 - 44);
        canvas.Children.Add(clock);

        var sideHeight = Math.Max(120, height - 420);
        AddPanel(canvas, 60, 140, 520, sideHeight, "HARDWARE");
        AddPanel(canvas, Math.Max(60, width - 580), 140, 520, sideHeight, "NETWORK");
        AddPanel(canvas, 60, Math.Max(140, height - 240), Math.Max(120, width - 120), 180, "TIMELINE");

        AddScanLine(canvas, width, height);
        return root;
    }

    private static void AddRing(Canvas canvas, double centerX, double centerY, double diameter, double thickness, double[] dashes, double secondsPerTurn, bool clockwise)
    {
        var rotate = new RotateTransform();
        var ring = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Stroke = LineBrush,
            StrokeThickness = thickness,
            StrokeDashArray = new DoubleCollection(dashes),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = rotate,
        };
        Canvas.SetLeft(ring, centerX - diameter / 2);
        Canvas.SetTop(ring, centerY - diameter / 2);
        canvas.Children.Add(ring);

        var turn = new DoubleAnimation(0, clockwise ? 360 : -360, TimeSpan.FromSeconds(secondsPerTurn))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        rotate.BeginAnimation(RotateTransform.AngleProperty, turn);
    }

    private static void AddPanel(Canvas canvas, double left, double top, double panelWidth, double panelHeight, string title)
    {
        // 테두리가 한 바퀴 그려졌다가 지워지기를 되풀이한다. 선 굵기가 1이라 점선 길이의 단위가 화면 단위와 같다.
        var perimeter = 2 * (panelWidth + panelHeight);
        var outline = new Rectangle
        {
            Width = panelWidth,
            Height = panelHeight,
            Stroke = LineBrush,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection(new[] { perimeter, perimeter }),
        };
        Canvas.SetLeft(outline, left);
        Canvas.SetTop(outline, top);
        canvas.Children.Add(outline);

        var draw = new DoubleAnimation(perimeter, 0, TimeSpan.FromSeconds(2))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true,
        };
        outline.BeginAnimation(Shape.StrokeDashOffsetProperty, draw);

        var lines = new StackPanel();
        lines.Children.Add(MakeText(title, 18));
        for (var i = 0; i < 8; i++)
        {
            lines.Children.Add(MakeText($"ITEM {i:00}   {(37 + i * 7) % 100,3}%", 14));
        }

        Canvas.SetLeft(lines, left + 16);
        Canvas.SetTop(lines, top + 12);
        canvas.Children.Add(lines);
    }

    private static void AddScanLine(Canvas canvas, double width, double height)
    {
        var move = new TranslateTransform();
        var line = new Rectangle
        {
            Width = width,
            Height = 2,
            Fill = LineBrush,
            Opacity = 0.35,
            RenderTransform = move,
        };
        canvas.Children.Add(line);

        var sweep = new DoubleAnimation(0, height, TimeSpan.FromSeconds(3))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        move.BeginAnimation(TranslateTransform.YProperty, sweep);
    }

    private static TextBlock MakeText(string text, double size) => new()
    {
        Text = text,
        Foreground = LineBrush,
        FontFamily = Mono,
        FontSize = size,
    };

    private void StartMeasuring(object? sender, EventArgs e)
    {
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target)
        {
            DpiScale = target.TransformToDevice.M11;
        }

        _clock.Start();
        CompositionTarget.Rendering += CountFrame;
    }

    private void StopOnEscape(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Finish("escape");
        }
    }

    private void CountFrame(object? sender, EventArgs e)
    {
        if (_finished)
        {
            return;
        }

        // 한 프레임에 두 번 불리는 경우가 있어서 프레임의 시각이 바뀌었을 때만 센다.
        var renderingTime = ((RenderingEventArgs)e).RenderingTime;
        if (renderingTime == _lastRenderingTime)
        {
            return;
        }

        _lastRenderingTime = renderingTime;

        var now = _clock.Elapsed;
        if (now < _warmup)
        {
            return;
        }

        if (now <= _warmup + _measure)
        {
            _frames.Add(now);
            return;
        }

        Finish(null);
    }

    private void Finish(string? stopReason)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        StopReason = stopReason;
        _watchdog.Stop();
        CompositionTarget.Rendering -= CountFrame;
        Dispatcher.BeginInvoke(new Action(Close));
    }
}
