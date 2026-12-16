using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinHud.Core.Display;

namespace WinHud.App;

/// <summary>
/// 긴 형식의 내용(05 문서 14.3절). 위에서부터 시계, CPU·GPU·메모리·네트워크 칸(선 그래프), 남은 높이를 다 쓰는 오늘 일정 칸이다.
/// 무엇을 쓸지는 OverlayPresenter.BuildTall이 정한다. 여기서는 그리기만 하고, 앞에 그린 것과 달라진 칸만 바꾼다.
/// </summary>
internal sealed class TallPanel : Grid
{
    /// <summary>그래프 칸 하나의 높이(05 문서 14.3절).</summary>
    public const double CellHeight = 110;

    /// <summary>일정 한 줄의 높이. 일정 칸에 몇 줄이 들어가는지를 이것으로 센다.</summary>
    public const double AgendaLineHeight = 18;

    /// <summary>
    /// 이보다 낮게 만들지 않는다(05 문서 14.2절): 테두리와 여백, 시계, 그래프 칸 넷, 구분선 둘, 일정 칸의 이름과 두 줄.
    /// </summary>
    public const double MinimumHeight = 580;

    private const double Inset = 12;
    private const double TextSize = 12;

    private readonly Border _backdrop;
    private readonly TextBlock _clock = OverlayPanel.Text(Theme.Mono, 20, Theme.Value);
    private readonly TextBlock _date = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Label);
    private readonly UsageCell _cpu = new("CPU", bar: false);
    private readonly UsageCell _gpu = new("GPU", bar: false);
    private readonly UsageCell _memory = new("메모리", bar: true);
    private readonly NetworkCell _network = new();
    private readonly Grid _agenda = new();
    private readonly StackPanel _agendaLines = new() { ClipToBounds = true };
    private readonly TextBlock _agendaReceived = OverlayPanel.Text(Theme.Korean, 10, Theme.Label);
    private readonly TextBlock _warning = OverlayPanel.Text(Theme.Korean, 11, Theme.Warn);
    private TallView? _shown;

    public TallPanel()
    {
        Width = OverlayPlacement.Width;

        // 바탕만 반투명하다. 테두리와 그 안의 선·그래프·글자는 불투명하게 그린다(05 문서 5절).
        _backdrop = new Border { Background = Theme.Backdrop, CornerRadius = new CornerRadius(3) };
        Children.Add(_backdrop);

        var rows = new Grid { Margin = new Thickness(Inset, 8, Inset, 10) };
        Children.Add(new Border
        {
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Child = rows,
        });

        var clock = new StackPanel { Orientation = Orientation.Horizontal };
        _date.Margin = new Thickness(12, 0, 0, 3);
        _date.VerticalAlignment = VerticalAlignment.Bottom;
        clock.Children.Add(_clock);
        clock.Children.Add(_date);

        AddRow(rows, clock, GridLength.Auto);
        AddRow(rows, OverlayPanel.Divider(), GridLength.Auto);
        AddRow(rows, _cpu.Cell, new GridLength(CellHeight));
        AddRow(rows, _gpu.Cell, new GridLength(CellHeight));
        AddRow(rows, _memory.Cell, new GridLength(CellHeight));
        AddRow(rows, _network.Cell, new GridLength(CellHeight));
        AddRow(rows, OverlayPanel.Divider(), GridLength.Auto);
        AddRow(rows, _agenda, new GridLength(1, GridUnitType.Star));
        AddRow(rows, _warning, GridLength.Auto);

        var agendaLabel = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Label);
        agendaLabel.Text = "오늘 일정";
        agendaLabel.Margin = new Thickness(0, 0, 0, 4);
        _agendaReceived.HorizontalAlignment = HorizontalAlignment.Right;
        _agendaReceived.Visibility = Visibility.Collapsed;
        AddRow(_agenda, agendaLabel, GridLength.Auto);
        AddRow(_agenda, _agendaLines, new GridLength(1, GridUnitType.Star));
        AddRow(_agenda, _agendaReceived, GridLength.Auto);
        _agenda.Visibility = Visibility.Hidden;

        _warning.TextWrapping = TextWrapping.Wrap;
        _warning.Margin = new Thickness(0, 8, 0, 0);
        _warning.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// 일정 칸에 들어가는 줄 수. 앞의 배치에서 잰 높이로 센다. 아직 배치되지 않았으면 0이다(BuildTall이 1로 본다).
    /// </summary>
    public int AgendaCapacity => (int)Math.Floor(_agendaLines.ActualHeight / AgendaLineHeight);

    /// <summary>바탕의 불투명도. 설정의 overlay.opacity다.</summary>
    public void SetBackdropOpacity(double opacity) => _backdrop.Opacity = Math.Clamp(opacity, 0, 1);

    /// <summary>view를 그린다. 앞에 그린 것과 같은 칸은 건드리지 않는다.</summary>
    public void Draw(TallView view)
    {
        var shown = _shown;
        _shown = view;
        var basics = view.Basics;

        if (basics.Clock != shown?.Basics.Clock)
        {
            _clock.Text = basics.Clock;
        }

        if (basics.Date != shown?.Basics.Date)
        {
            _date.Text = basics.Date;
        }

        if (basics.Cpu != shown?.Basics.Cpu || view.Cpu != shown?.Cpu)
        {
            _cpu.Draw(basics.Cpu, view.Cpu);
        }

        if (basics.Gpu != shown?.Basics.Gpu || view.Gpu != shown?.Gpu)
        {
            _gpu.Draw(basics.Gpu, view.Gpu);
        }

        if (basics.Memory != shown?.Basics.Memory || view.Memory != shown?.Memory)
        {
            _memory.Draw(basics.Memory, view.Memory);
        }

        if (basics.Network != shown?.Basics.Network
            || view.NetworkDown != shown?.NetworkDown
            || view.NetworkUp != shown?.NetworkUp
            || view.NetworkScale != shown?.NetworkScale)
        {
            _network.Draw(basics.Network, view.NetworkDown, view.NetworkUp, view.NetworkScale);
        }

        if (view.Agenda != shown?.Agenda)
        {
            DrawAgenda(view.Agenda);
        }

        if (basics.Warning != shown?.Basics.Warning)
        {
            _warning.Text = basics.Warning ?? "";
            _warning.Visibility = basics.Warning is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    // 주소가 없으면 칸을 감추되 자리는 빈 바탕으로 둔다(05 문서 14.3절). 그래서 Collapsed가 아니라 Hidden이다.
    private void DrawAgenda(AgendaList list)
    {
        _agenda.Visibility = list.IsVisible ? Visibility.Visible : Visibility.Hidden;
        var texts = list.More is null ? list.Lines : list.Lines.Append(list.More).ToList();
        while (_agendaLines.Children.Count < texts.Count)
        {
            var line = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Value);
            line.Height = AgendaLineHeight;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            _agendaLines.Children.Add(line);
        }

        for (var index = 0; index < _agendaLines.Children.Count; index++)
        {
            var line = (TextBlock)_agendaLines.Children[index];
            if (index >= texts.Count)
            {
                line.Visibility = Visibility.Collapsed;
                continue;
            }

            var isMore = list.More is not null && index == texts.Count - 1;
            line.Text = texts[index];
            line.Foreground = isMore ? Theme.Label : Theme.Value;
            line.Opacity = OverlayPanel.Dim(list.IsDimmed);
            line.Visibility = Visibility.Visible;
        }

        _agendaReceived.Text = list.ReceivedAt ?? "";
        _agendaReceived.Visibility = list.ReceivedAt is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void AddRow(Grid grid, UIElement child, GridLength height)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = height });
        Grid.SetRow(child, grid.RowDefinitions.Count - 1);
        grid.Children.Add(child);
    }

    /// <summary>CPU, GPU, 메모리 칸: 머리글 줄(이름, 사용률, 온도), 메모리만 사용률 막대, 그 아래 선 그래프.</summary>
    private sealed class UsageCell
    {
        private readonly TextBlock _label = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Label);
        private readonly TextBlock _percent = OverlayPanel.Text(Theme.Mono, TextSize, Theme.Value);
        private readonly TextBlock _temperature = OverlayPanel.Text(Theme.Mono, TextSize, Theme.Label);
        private readonly BarGauge? _bar;
        private readonly LineGraph _graph = new() { Margin = new Thickness(0, 4, 0, 8) };

        public UsageCell(string label, bool bar)
        {
            _label.Text = label;
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(_percent, 1);
            Grid.SetColumn(_temperature, 2);
            header.Children.Add(_label);
            header.Children.Add(_percent);
            header.Children.Add(_temperature);
            AddRow(Cell, header, GridLength.Auto);

            if (bar)
            {
                _bar = new BarGauge { Height = 4, Margin = new Thickness(0, 4, 0, 0) };
                AddRow(Cell, _bar, GridLength.Auto);
            }

            AddRow(Cell, _graph, new GridLength(1, GridUnitType.Star));
        }

        public Grid Cell { get; } = new();

        public void Draw(GaugeRow row, GraphLine line)
        {
            var color = Theme.Gauge(row.Level);
            _percent.Text = row.Percent;
            _percent.Foreground = Theme.Number(row.Level);
            _temperature.Text = row.Temperature;
            _temperature.Opacity = OverlayPanel.Dim(row.TemperatureIsStale);
            _bar?.Draw(row.Fraction, color);
            _graph.Draw((line, color));

            var dim = OverlayPanel.Dim(row.IsStale);
            _label.Opacity = dim;
            _percent.Opacity = dim;
            _graph.Opacity = dim;
            if (_bar is not null)
            {
                _bar.Opacity = dim;
            }
        }
    }

    /// <summary>네트워크 칸: 머리글 줄(이름, 그래프 맨 위의 속도), 받기·보내기 속도, 두 선을 겹친 그래프.</summary>
    private sealed class NetworkCell
    {
        private readonly TextBlock _scale = OverlayPanel.Text(Theme.Mono, 10, Theme.Label);
        private readonly Grid _rates = new();
        private readonly TextBlock _down = OverlayPanel.Text(Theme.Mono, TextSize, Theme.Line);
        private readonly TextBlock _up = OverlayPanel.Text(Theme.Mono, TextSize, Theme.Upload);
        private readonly TextBlock _notice = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Label);
        private readonly LineGraph _graph = new() { Margin = new Thickness(0, 4, 0, 8) };

        public NetworkCell()
        {
            var header = new DockPanel();
            var label = OverlayPanel.Text(Theme.Korean, TextSize, Theme.Label);
            label.Text = "네트워크";
            DockPanel.SetDock(_scale, Dock.Right);
            _scale.HorizontalAlignment = HorizontalAlignment.Right;
            header.Children.Add(_scale);
            header.Children.Add(label);
            AddRow(Cell, header, GridLength.Auto);

            _rates.ColumnDefinitions.Add(new ColumnDefinition());
            _rates.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(_up, 1);
            _rates.Children.Add(_down);
            _rates.Children.Add(_up);
            _notice.Visibility = Visibility.Collapsed;
            var line = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            line.Children.Add(_rates);
            line.Children.Add(_notice);
            AddRow(Cell, line, GridLength.Auto);

            AddRow(Cell, _graph, new GridLength(1, GridUnitType.Star));
        }

        public Grid Cell { get; } = new();

        public void Draw(NetworkRow row, GraphLine down, GraphLine up, string scale)
        {
            var notice = row.Notice is not null;
            _notice.Text = row.Notice ?? "";
            _notice.Visibility = notice ? Visibility.Visible : Visibility.Collapsed;
            _rates.Visibility = notice ? Visibility.Collapsed : Visibility.Visible;
            _down.Text = "↓ " + row.Down;
            _up.Text = "↑ " + row.Up;
            _scale.Text = scale;
            _graph.Draw((up, Theme.Upload), (down, Theme.Line));
            Cell.Opacity = OverlayPanel.Dim(row.IsStale);
        }
    }

    /// <summary>메모리의 사용률 막대. 빈 막대 위에 값만큼 채운다.</summary>
    private sealed class BarGauge : FrameworkElement
    {
        private double _fraction;
        private Brush _fill = Theme.Line;

        public void Draw(double fraction, Brush fill)
        {
            _fraction = Math.Clamp(fraction, 0, 1);
            _fill = fill;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            drawing.DrawRectangle(Theme.Track, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (_fraction > 0)
            {
                drawing.DrawRectangle(_fill, null, new Rect(0, 0, ActualWidth * _fraction, ActualHeight));
            }
        }
    }
}
