using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WinHud.App.Drawing;
using WinHud.Core.Display;

namespace WinHud.App.Overlay;

/// <summary>
/// 오버레이의 내용(05 문서 6절). 줄을 한 번 만들어 두고, 앞에 그린 것과 달라진 줄만 바꾼다.
/// 무엇을 쓸지는 OverlayPresenter가 정한다. 여기서는 그리기만 한다.
/// </summary>
internal sealed class OverlayPanel : Grid
{
    private const double Inset = 12;
    private const double TextSize = 12;
    private const double GaugeSize = 23;

    private readonly Border _backdrop;
    private readonly TextBlock _clock = Text(Theme.Mono, 20, Theme.Value);
    private readonly TextBlock _date = Text(Theme.Korean, TextSize, Theme.Label);
    private readonly GaugeLine _cpu = new("CPU");
    private readonly GaugeLine _gpu = new("GPU");
    private readonly GaugeLine _memory = new("메모리");
    private readonly Grid _network = new();
    private readonly Grid _rates = new();
    private readonly TextBlock _down = Text(Theme.Mono, TextSize, Theme.Value);
    private readonly TextBlock _up = Text(Theme.Mono, TextSize, Theme.Value);
    private readonly TextBlock _networkNotice = Text(Theme.Korean, TextSize, Theme.Label);
    private readonly StackPanel _agenda = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _agendaText = Text(Theme.Korean, TextSize, Theme.Value);
    private readonly TextBlock _agendaReceived = Text(Theme.Korean, 10, Theme.Label);
    private readonly TextBlock _warning = Text(Theme.Korean, 11, Theme.Warn);
    private OverlayView? _shown;

    public OverlayPanel()
    {
        Width = OverlayPlacement.Width;

        // 바탕만 반투명하다. 테두리와 그 안의 선·게이지·글자는 불투명하게 그린다(05 문서 5절).
        _backdrop = new Border { Background = Theme.Backdrop, CornerRadius = new CornerRadius(3) };
        Children.Add(_backdrop);

        var rows = new StackPanel { Margin = new Thickness(Inset, 8, Inset, 10) };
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
        rows.Children.Add(clock);
        rows.Children.Add(Divider());

        rows.Children.Add(_cpu.Row);
        rows.Children.Add(_gpu.Row);
        rows.Children.Add(_memory.Row);
        rows.Children.Add(Divider());

        _rates.ColumnDefinitions.Add(new ColumnDefinition());
        _rates.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_up, 1);
        _rates.Children.Add(_down);
        _rates.Children.Add(_up);
        _networkNotice.Visibility = Visibility.Collapsed;
        _network.Children.Add(_rates);
        _network.Children.Add(_networkNotice);
        rows.Children.Add(_network);

        var agendaLine = new DockPanel();
        var agendaLabel = Text(Theme.Korean, TextSize, Theme.Label);
        agendaLabel.Text = "다음 일정";
        agendaLabel.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(agendaLabel, Dock.Left);
        _agendaText.TextTrimming = TextTrimming.CharacterEllipsis;
        agendaLine.Children.Add(agendaLabel);
        agendaLine.Children.Add(_agendaText);
        _agendaReceived.HorizontalAlignment = HorizontalAlignment.Right;
        _agendaReceived.Visibility = Visibility.Collapsed;
        _agenda.Children.Add(agendaLine);
        _agenda.Children.Add(_agendaReceived);
        _agenda.Visibility = Visibility.Collapsed;
        rows.Children.Add(_agenda);

        _warning.TextWrapping = TextWrapping.Wrap;
        _warning.Margin = new Thickness(0, 8, 0, 0);
        _warning.Visibility = Visibility.Collapsed;
        rows.Children.Add(_warning);
    }

    /// <summary>바탕의 불투명도. 설정의 overlay.opacity다.</summary>
    public void SetBackdropOpacity(double opacity) => _backdrop.Opacity = Math.Clamp(opacity, 0, 1);

    /// <summary>view를 그린다. 앞에 그린 것과 같은 줄은 건드리지 않는다.</summary>
    public void Draw(OverlayView view)
    {
        var shown = _shown;
        _shown = view;

        if (view.Clock != shown?.Clock)
        {
            _clock.Text = view.Clock;
        }

        if (view.Date != shown?.Date)
        {
            _date.Text = view.Date;
        }

        if (view.Cpu != shown?.Cpu)
        {
            _cpu.Draw(view.Cpu);
        }

        if (view.Gpu != shown?.Gpu)
        {
            _gpu.Draw(view.Gpu);
        }

        if (view.Memory != shown?.Memory)
        {
            _memory.Draw(view.Memory);
        }

        if (view.Network != shown?.Network)
        {
            DrawNetwork(view.Network);
        }

        if (view.Agenda != shown?.Agenda)
        {
            DrawAgenda(view.Agenda);
        }

        if (view.Warning != shown?.Warning)
        {
            _warning.Text = view.Warning ?? "";
            _warning.Visibility = view.Warning is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void DrawNetwork(NetworkRow row)
    {
        var notice = row.Notice is not null;
        _networkNotice.Text = row.Notice ?? "";
        _networkNotice.Visibility = notice ? Visibility.Visible : Visibility.Collapsed;
        _rates.Visibility = notice ? Visibility.Collapsed : Visibility.Visible;
        _down.Text = "↓ " + row.Down;
        _up.Text = "↑ " + row.Up;
        _network.Opacity = Dim(row.IsStale);
    }

    private void DrawAgenda(AgendaRow row)
    {
        _agenda.Visibility = row.IsVisible ? Visibility.Visible : Visibility.Collapsed;
        _agendaText.Text = row.Text;
        _agendaText.Opacity = Dim(row.IsDimmed);
        _agendaReceived.Text = row.ReceivedAt ?? "";
        _agendaReceived.Visibility = row.ReceivedAt is null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal static double Dim(bool dimmed) => dimmed ? Theme.StaleOpacity : 1;

    internal static TextBlock Text(FontFamily font, double size, Brush brush) => new()
    {
        FontFamily = font,
        FontSize = size,
        Foreground = brush,
        VerticalAlignment = VerticalAlignment.Center,
    };

    internal static Rectangle Divider() => new()
    {
        Height = 1,
        Fill = Theme.Divider,
        Margin = new Thickness(0, 8, 0, 8),
    };

    /// <summary>링 게이지, 이름, 사용률, 온도가 놓인 한 줄.</summary>
    private sealed class GaugeLine
    {
        private readonly RingGauge _ring = new() { Width = GaugeSize, Height = GaugeSize, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _label = Text(Theme.Korean, TextSize, Theme.Label);
        private readonly TextBlock _percent = Text(Theme.Mono, TextSize, Theme.Value);
        private readonly TextBlock _temperature = Text(Theme.Mono, TextSize, Theme.Label);

        public GaugeLine(string label)
        {
            _label.Text = label;
            Row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            Row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            Row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            Row.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(_label, 1);
            Grid.SetColumn(_percent, 2);
            Grid.SetColumn(_temperature, 3);
            Row.Children.Add(_ring);
            Row.Children.Add(_label);
            Row.Children.Add(_percent);
            Row.Children.Add(_temperature);
        }

        public Grid Row { get; } = new() { Margin = new Thickness(0, 3, 0, 3) };

        public void Draw(GaugeRow row)
        {
            _ring.MoveTo(row.Fraction);
            _ring.Stroke = Theme.Gauge(row.Level);
            _percent.Text = row.Percent;
            _percent.Foreground = Theme.Number(row.Level);

            var dim = Dim(row.IsStale);
            _ring.Opacity = dim;
            _label.Opacity = dim;
            _percent.Opacity = dim;

            _temperature.Text = row.Temperature;
            _temperature.Opacity = Dim(row.TemperatureIsStale);
        }
    }
}
