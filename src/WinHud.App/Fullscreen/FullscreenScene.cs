using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WinHud.App.Drawing;
using WinHud.App.Overlay;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 전체 화면 HUD의 내용(06 문서 5절). 기준 배치 2560×1440의 단위로 짠 판이고, 창이 화면 크기에 맞춰 줄이거나 늘린다.
/// 무엇을 쓸지는 FullscreenPresenter가 정한다. 여기서는 그리기만 하고, 앞에 그린 것과 달라진 부분만 바꾼다.
/// 움직이는 것(등장 효과, 장식용 고리, 값의 변화)은 프레임마다 Frame이 그 시각의 모습으로 옮긴다(06 문서 6절).
/// </summary>
internal sealed class FullscreenScene : Canvas
{
    /// <summary>코어의 가운데.</summary>
    public static readonly Point Core = new(1280, 634);

    private const double TitleTop = 46;
    private const double TitleWidth = 900;

    // 양쪽 기둥: 화면 가장자리에서 떨어진 거리, 맨 위, 패널 사이의 간격, 맨 아래(그 아래 48은 비운다).
    private const double ColumnMargin = 38;
    private const double ColumnTop = 44;
    private const double ColumnGap = 20;
    private const double ColumnBottom = ScreenFit.ReferenceHeight - ScreenFit.BottomGap;

    /// <summary>장식용 고리가 한 바퀴 도는 시간(초).</summary>
    private const double OrbitSeconds = 30;

    private readonly CoreGauge _core = new();
    private readonly HudText _title = new(Theme.Mono, 34, Theme.Value, 10, outlined: true);
    private readonly HudText _subtitle = new(Theme.Mono, 15, Theme.Header, 4.5, outlined: true);
    private readonly HudText _online = new(Theme.Mono, 15, Theme.Header, 4.5, outlined: true);
    private readonly HudText _warning = new(Theme.Korean, 16, Theme.Warn, outlined: true);
    private readonly CalloutLines _lines = new();
    private readonly CalloutText _cpu = new(Corner.TopLeft);
    private readonly CalloutText _gpu = new(Corner.TopRight);
    private readonly CalloutText _memory = new(Corner.BottomLeft);
    private readonly CalloutText _link = new(Corner.BottomRight);
    private readonly ClockBox _clock = new();
    private readonly DiagnosticsBox _diagnostics = new();
    private readonly NetworkBox _network = new();
    private readonly ThermalBox _thermal = new();
    private readonly MediaBox _media = new();
    private readonly ScheduleBox _schedule = new();
    private readonly WeatherBox _weather = new();
    private readonly WindowBox _activeWindow = new();
    private readonly ProcessesBox _processes = new();
    private readonly ControlsBox _controls = new();
    private readonly List<HudPanel> _panels = new();
    private readonly StackPanel _titleBlock = new() { Width = TitleWidth };
    private readonly TranslateTransform _scanMove = new();
    private readonly Rectangle _scan;
    private FullscreenView? _shown;

    // 등장 효과가 도는 중인지와 시작한 프레임의 시각. 시작 시각은 연 뒤의 첫 프레임에서 정한다.
    private bool _entering;
    private TimeSpan? _entranceStart;

    public FullscreenScene()
    {
        Width = ScreenFit.ReferenceWidth;
        Height = ScreenFit.ReferenceHeight;
        IsHitTestVisible = false;

        Children.Add(new Chrome { Width = Width, Height = Height });

        var title = _titleBlock;
        var status = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var dot = new HudText(Theme.Mono, 15, Theme.Header, outlined: true) { Text = "·", Margin = new Thickness(12, 0, 12, 0) };
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _warning.HorizontalAlignment = HorizontalAlignment.Center;
        _warning.Margin = new Thickness(0, 34, 0, 0);
        _warning.Visibility = Visibility.Collapsed;
        status.Children.Add(_subtitle);
        status.Children.Add(dot);
        status.Children.Add(_online);
        title.Children.Add(_title);
        title.Children.Add(status);
        title.Children.Add(_warning);
        Place(title, Core.X - (TitleWidth / 2), TitleTop);

        _lines.Width = Width;
        _lines.Height = Height;
        Children.Add(_lines);
        Place(_core, Core.X - CoreGauge.Extent, Core.Y - CoreGauge.Extent);
        foreach (var callout in new[] { _cpu, _gpu, _memory, _link })
        {
            Place(callout, callout.Left, callout.Top);
        }

        // 왼쪽 기둥은 시계와 시스템 진단, 오른쪽 기둥은 지금의 상태다. 마지막 패널이 남은 높이를 쓴다.
        Stack(ColumnMargin, (_clock, 212), (_diagnostics, 546), (_network, 252), (_thermal, 0));
        Stack(
            ScreenFit.ReferenceWidth - ColumnMargin - ScreenFit.ColumnWidth,
            (_media, 220),
            (_schedule, 244),
            (_weather, 210),
            (_activeWindow, 128),
            (_processes, 290),
            (_controls, 0));

        // 등장 효과의 스캔 라인. 평소에는 감춰 둔다.
        _scan = new Rectangle
        {
            Width = Width,
            Height = 3,
            Fill = Theme.Line,
            Opacity = 0.35,
            RenderTransform = _scanMove,
            Visibility = Visibility.Collapsed,
        };
        Children.Add(_scan);
    }

    /// <summary>
    /// 창을 열 때 부른다. 등장 효과의 처음 모습(테두리와 내용이 아직 없는 모습)으로 돌려 놓는다.
    /// 효과는 다음 프레임부터 돈다.
    /// </summary>
    public void BeginEntrance()
    {
        _entering = true;
        _entranceStart = null;
        ShowEntrance(TimeSpan.Zero);
    }

    /// <summary>움직이는 것을 now의 모습으로 옮긴다. now는 프레임의 시각이고, 그리는 프레임마다 부른다.</summary>
    public void Frame(TimeSpan now)
    {
        // 장식용 고리는 30초에 한 바퀴 돈다. 열려 있는 동안 계속 움직이는 것은 이것 하나다.
        _core.Turn(now.TotalSeconds % OrbitSeconds / OrbitSeconds * 360);
        _core.Frame(now);
        foreach (var panel in _panels)
        {
            panel.Frame(now);
        }

        if (!_entering)
        {
            return;
        }

        _entranceStart ??= now;
        var elapsed = now - _entranceStart.Value;
        ShowEntrance(elapsed);
        _entering = !Entrance.IsDone(elapsed);
    }

    // 등장 효과: 패널의 테두리와 지시선이 그려지고, 그 끝에 내용이 나타나고, 스캔 라인이 위에서 아래로 한 번 지나간다.
    private void ShowEntrance(TimeSpan elapsed)
    {
        var outline = Entrance.OutlineProgress(elapsed);
        var content = Entrance.ContentOpacity(elapsed);
        foreach (var panel in _panels)
        {
            panel.SetEntrance(outline, content);
        }

        _lines.Progress = outline;
        _core.Opacity = outline;
        _titleBlock.Opacity = content;
        foreach (var callout in new[] { _cpu, _gpu, _memory, _link })
        {
            callout.Opacity = content;
        }

        if (Entrance.ScanPosition(elapsed) is { } position)
        {
            _scanMove.Y = position * Height;
            _scan.Visibility = Visibility.Visible;
        }
        else
        {
            _scan.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>view를 그린다. at을 주면 링이 그 시각부터 새 값으로 움직이고, 안 주면 바로 바뀐다.</summary>
    public void Draw(FullscreenView view, TimeSpan? at)
    {
        var shown = _shown;
        _shown = view;

        if (view.Title != shown?.Title)
        {
            _title.Text = view.Title.Title;
            _subtitle.Text = view.Title.Subtitle;
            _online.Text = view.Title.Link;
            _online.Opacity = OverlayPanel.Dim(view.Title.LinkIsStale);
            _warning.Text = view.Title.Warning ?? "";
            _warning.Visibility = view.Title.Warning is null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (view.Core != shown?.Core)
        {
            _core.Draw(view.Core, at);
            _cpu.Draw(view.Core.CpuCallout);
            _gpu.Draw(view.Core.GpuCallout);
            _memory.Draw(view.Core.MemoryCallout);
            _link.Draw(view.Core.LinkCallout);
        }

        if (view.Clock != shown?.Clock)
        {
            _clock.Draw(view.Clock, at);
        }

        if (view.Diagnostics != shown?.Diagnostics)
        {
            _diagnostics.Draw(view.Diagnostics, at);
        }

        if (view.Network != shown?.Network)
        {
            _network.Draw(view.Network);
        }

        if (view.Thermal != shown?.Thermal)
        {
            _thermal.Draw(view.Thermal);
        }

        if (view.Media != shown?.Media)
        {
            _media.Draw(view.Media, at);
        }

        if (view.Schedule != shown?.Schedule)
        {
            _schedule.Draw(view.Schedule);
        }

        if (view.Weather != shown?.Weather)
        {
            _weather.Draw(view.Weather);
        }

        if (view.ActiveWindow != shown?.ActiveWindow)
        {
            _activeWindow.Draw(view.ActiveWindow);
        }

        if (view.Processes != shown?.Processes)
        {
            _processes.Draw(view.Processes, at);
        }

        if (view.Controls != shown?.Controls)
        {
            _controls.Draw(view.Controls);
        }
    }

    // 패널을 left에서 위에서 아래로 쌓는다. 마지막 패널은 아래 한계까지 남은 높이를 쓴다.
    private void Stack(double left, params (HudPanel Panel, double Height)[] panels)
    {
        var top = ColumnTop;
        for (var index = 0; index < panels.Length; index++)
        {
            var (panel, height) = panels[index];
            var tall = index == panels.Length - 1 ? ColumnBottom - top : height;
            panel.Width = ScreenFit.ColumnWidth;
            panel.Height = tall;
            Place(panel, left, top);
            _panels.Add(panel);
            top += tall + ColumnGap;
        }
    }

    private void Place(UIElement element, double left, double top)
    {
        SetLeft(element, left);
        SetTop(element, top);
        Children.Add(element);
    }

    /// <summary>지시선이 뻗는 방향.</summary>
    private enum Corner
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    /// <summary>지시선 하나의 자리. 코어의 고리에서 비스듬히 나와 꺾인 뒤 수평으로 간다.</summary>
    private readonly record struct Leader(Point Anchor, Point Elbow, Point End)
    {
        // 지시선이 고리에 닿는 각도(12시 방향에서 잰 도), 꺾이는 곳까지의 거리, 수평으로 가는 길이.
        private const double Angle = 55;
        private const double ElbowX = 327;
        private const double ElbowY = 244;
        private const double Run = 250;

        public static Leader For(Corner corner)
        {
            var right = corner is Corner.TopRight or Corner.BottomRight ? 1 : -1;
            var down = corner is Corner.BottomLeft or Corner.BottomRight ? 1 : -1;
            var degrees = (right, down) switch
            {
                (1, -1) => Angle,
                (1, 1) => 180 - Angle,
                (-1, 1) => 180 + Angle,
                _ => 360 - Angle,
            };
            var elbow = new Point(Core.X + (right * ElbowX), Core.Y + (down * ElbowY));
            return new Leader(
                HudDrawing.OnCircle(Core, CoreGauge.AnchorRadius, degrees),
                elbow,
                new Point(elbow.X + (right * Run), elbow.Y));
        }
    }

    /// <summary>화면 모서리의 꺾쇠와 제목 둘레의 가는 선. 움직이지 않는다.</summary>
    private sealed class Chrome : FrameworkElement
    {
        private const double Inset = 16;
        private const double Leg = 38;
        private const double FlankY = 70;
        private const double NotchY = 134;

        protected override void OnRender(DrawingContext drawing)
        {
            var bracket = HudDrawing.Stroke(Theme.PanelBorder, 3.2);
            var right = ScreenFit.ReferenceWidth - Inset;
            HudDrawing.PartialLine(drawing, bracket, new[] { new Point(Inset, Inset + Leg), new Point(Inset, Inset), new Point(Inset + Leg, Inset) }, 1);
            HudDrawing.PartialLine(drawing, bracket, new[] { new Point(right, Inset + Leg), new Point(right, Inset), new Point(right - Leg, Inset) }, 1);

            var line = HudDrawing.Stroke(Theme.PanelBorder, 1.9);
            drawing.DrawLine(line, new Point(Core.X - 365, FlankY), new Point(Core.X - 224, FlankY));
            drawing.DrawLine(line, new Point(Core.X + 224, FlankY), new Point(Core.X + 365, FlankY));

            // 제목 아래의 선. 가운데가 조금 내려앉는다.
            var notch = new[]
            {
                new Point(Core.X - 192, NotchY),
                new Point(Core.X - 26, NotchY),
                new Point(Core.X - 13, NotchY + 10),
                new Point(Core.X + 13, NotchY + 10),
                new Point(Core.X + 26, NotchY),
                new Point(Core.X + 192, NotchY),
            };
            HudDrawing.PartialLine(drawing, HudDrawing.Stroke(Theme.Faint, 1.9), notch, 1);
        }
    }

    /// <summary>코어에서 네 방향으로 뻗은 지시선. Progress만큼만 그린다(등장 효과).</summary>
    private sealed class CalloutLines : FrameworkElement
    {
        private const double DotRadius = 4.8;
        private const double EndSize = 7.6;

        private double _progress = 1;

        /// <summary>선이 그려진 비율(0~1).</summary>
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
            if (!(_progress > 0))
            {
                return;
            }

            var pen = HudDrawing.Stroke(Theme.PanelBorder, 1.9);
            foreach (var corner in new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight })
            {
                var leader = Leader.For(corner);
                drawing.DrawEllipse(Theme.Line, null, leader.Anchor, DotRadius, DotRadius);
                HudDrawing.PartialLine(drawing, pen, new[] { leader.Anchor, leader.Elbow, leader.End }, _progress);
                if (_progress >= 1)
                {
                    drawing.DrawRectangle(
                        Theme.Line,
                        null,
                        new Rect(leader.End.X - (EndSize / 2), leader.End.Y - (EndSize / 2), EndSize, EndSize));
                }
            }
        }
    }

    /// <summary>지시선 끝의 설명. 머리글은 선의 위에, 값은 선의 아래에 놓인다.</summary>
    private sealed class CalloutText : Grid
    {
        private const double BoxWidth = 250;
        private const double TitleHeight = 24;
        private const double LineGap = 18;
        private const double ValueHeight = 32;

        private readonly HudText _title = new(Theme.Mono, 16, Theme.Header, 3.8, outlined: true);
        private readonly HudText _value = new(Theme.Mono, 23, Theme.Value, outlined: true);
        private readonly HudText _dot = new(Theme.Mono, 23, Theme.Label, outlined: true);
        private readonly HudText _detail = new(Theme.Mono, 23, Theme.Value, outlined: true);

        public CalloutText(Corner corner)
        {
            var leader = Leader.For(corner);
            var right = corner is Corner.TopRight or Corner.BottomRight;
            var side = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            Left = right ? leader.End.X - BoxWidth : leader.End.X;
            Top = leader.End.Y - (LineGap / 2) - TitleHeight;
            Width = BoxWidth;
            IsHitTestVisible = false;

            RowDefinitions.Add(new RowDefinition { Height = new GridLength(TitleHeight) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(LineGap) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(ValueHeight) });

            _title.HorizontalAlignment = side;
            _title.VerticalAlignment = VerticalAlignment.Bottom;
            Children.Add(_title);

            _dot.Text = "·";
            _dot.Margin = new Thickness(10, 0, 10, 0);
            var values = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = side,
                VerticalAlignment = VerticalAlignment.Top,
            };
            values.Children.Add(_value);
            values.Children.Add(_dot);
            values.Children.Add(_detail);
            SetRow(values, 2);
            Children.Add(values);
        }

        /// <summary>판 위에서의 자리.</summary>
        public double Left { get; }

        public double Top { get; }

        public void Draw(Callout callout)
        {
            _title.Text = callout.Title;
            _value.Text = callout.Value;
            _value.Opacity = OverlayPanel.Dim(callout.IsStale);
            _detail.Text = callout.Detail;
            _detail.Opacity = OverlayPanel.Dim(callout.DetailIsStale);

            var detailed = callout.Detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _dot.Visibility = detailed;
            _detail.Visibility = detailed;
        }
    }
}
