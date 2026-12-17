using System.Windows;
using System.Windows.Controls;
using WinHud.App.Drawing;
using WinHud.App.Overlay;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

// 전체 화면 HUD의 왼쪽 기둥(06 문서 5절): 시계, SYSTEM DIAGNOSTICS, NETWORK, THERMAL.
// 무엇을 쓸지는 FullscreenPresenter가 정한다. 여기서는 그리기만 한다.

/// <summary>머리글이 없는 맨 위의 패널. 초까지 적은 시계, 날짜, CPU와 메모리의 사용률 막대.</summary>
internal sealed class ClockBox : HudPanel
{
    private readonly TextBlock _time = OverlayPanel.Text(Theme.Mono, 56, Theme.Value);
    private readonly TextBlock _date = OverlayPanel.Text(Theme.Korean, 18.5, Theme.Label);
    private readonly HudBarRow _cpu = new(16.5, 7, 10);
    private readonly HudBarRow _memory = new(16.5, 7, 0);

    public ClockBox()
        : base(null)
    {
        _date.Margin = new Thickness(2, 0, 0, 8);
        Body.Children.Add(_time);
        Body.Children.Add(_date);
        Body.Children.Add(_cpu);
        Body.Children.Add(_memory);
    }

    public void Draw(ClockPanel view, TimeSpan? at)
    {
        _time.Text = view.Time;
        _date.Text = view.Date;
        _cpu.Draw(view.Cpu, at);
        _memory.Draw(view.Memory, at);
    }

    public override void Frame(TimeSpan now)
    {
        _cpu.Frame(now);
        _memory.Frame(now);
    }
}

/// <summary>
/// SYSTEM DIAGNOSTICS. CPU 사용률의 최근 2분 그래프, 논리 프로세서마다 세로 막대, 그 아래로 막대 줄
/// (GPU, VRAM, CPU 온도, GPU 온도, 드라이브 네 개까지).
/// </summary>
internal sealed class DiagnosticsBox : HudPanel
{
    private const double GraphHeight = 84;
    private const double CoresHeight = 40;
    private const double RowText = 15;
    private const double RowBar = 6;
    private const double RowGap = 6;

    private readonly LineGraph _graph = new() { Height = GraphHeight, Margin = new Thickness(0, 3, 0, 10) };
    private readonly CoreBars _cores = new() { Height = CoresHeight, Margin = new Thickness(0, 3, 0, 12) };
    private readonly HudBarRow _gpu = new(RowText, RowBar, RowGap);
    private readonly HudBarRow _vram = new(RowText, RowBar, RowGap);
    private readonly HudBarRow _cpuTemperature = new(RowText, RowBar, RowGap);
    private readonly HudBarRow _gpuTemperature = new(RowText, RowBar, RowGap);
    private readonly HudBarRow[] _disks = new HudBarRow[FullscreenPresenter.DiskRows];
    private readonly TextBlock _moreDisks = OverlayPanel.Text(Theme.Korean, 14, Theme.Label);

    public DiagnosticsBox()
        : base("SYSTEM DIAGNOSTICS")
    {
        Body.Children.Add(Caption("CPU LOAD"));
        Body.Children.Add(_graph);
        Body.Children.Add(Caption("CORES"));
        Body.Children.Add(_cores);
        Body.Children.Add(_gpu);
        Body.Children.Add(_vram);
        Body.Children.Add(_cpuTemperature);
        Body.Children.Add(_gpuTemperature);
        for (var index = 0; index < _disks.Length; index++)
        {
            _disks[index] = new HudBarRow(RowText, RowBar, RowGap) { Visibility = Visibility.Collapsed };
            Body.Children.Add(_disks[index]);
        }

        _moreDisks.HorizontalAlignment = HorizontalAlignment.Right;
        _moreDisks.Visibility = Visibility.Collapsed;
        Body.Children.Add(_moreDisks);
    }

    public void Draw(DiagnosticsPanel view, TimeSpan? at)
    {
        _graph.Draw((view.Cpu, Theme.Line));
        _cores.Set(view.Cores, at);
        _cores.Opacity = OverlayPanel.Dim(view.CoresAreStale);
        _gpu.Draw(view.Gpu, at);
        _vram.Draw(view.Vram, at);
        _cpuTemperature.Draw(view.CpuTemperature, at);
        _gpuTemperature.Draw(view.GpuTemperature, at);
        for (var index = 0; index < _disks.Length; index++)
        {
            var shown = index < view.Disks.Count;
            _disks[index].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (shown)
            {
                _disks[index].Draw(view.Disks[index], at);
            }
        }

        _moreDisks.Text = view.MoreDisks ?? "";
        _moreDisks.Visibility = view.MoreDisks is null ? Visibility.Collapsed : Visibility.Visible;
    }

    public override void Frame(TimeSpan now)
    {
        _cores.Frame(now);
        _gpu.Frame(now);
        _vram.Frame(now);
        _cpuTemperature.Frame(now);
        _gpuTemperature.Frame(now);
        foreach (var disk in _disks)
        {
            disk.Frame(now);
        }
    }
}

/// <summary>
/// NETWORK. 머리글 줄에 연결 상태. 받기·보내기 두 선을 겹친 최근 2분의 그래프, 두 속도, IP 주소, 핑.
/// </summary>
internal sealed class NetworkBox : HudPanel
{
    private const double GraphHeight = 76;
    private const double RowHeight = 21;

    private readonly LineGraph _graph = new() { Height = GraphHeight, Margin = new Thickness(0, 3, 0, 8) };
    private readonly TextBlock _scale = OverlayPanel.Text(Theme.Mono, 14.5, Theme.Label);
    private readonly TextBlock _down = OverlayPanel.Text(Theme.Mono, 16, Theme.Line);
    private readonly TextBlock _up = OverlayPanel.Text(Theme.Mono, 16, Theme.Upload);
    private readonly TextBlock _address = OverlayPanel.Text(Theme.Mono, 15.5, Theme.Value);
    private readonly TextBlock _ping = OverlayPanel.Text(Theme.Mono, 15.5, Theme.Value);
    private readonly StackPanel _values = new();

    public NetworkBox()
        : base("NETWORK")
    {
        Body.Children.Add(Pair(Caption("TRAFFIC"), _scale, RowHeight - 3));
        Body.Children.Add(_graph);

        _values.Children.Add(Pair(_down, _up, RowHeight + 3));
        _values.Children.Add(Pair(Caption("IP"), _address, RowHeight));
        _values.Children.Add(Pair(Caption("PING"), _ping, RowHeight));
        Body.Children.Add(_values);
    }

    public void Draw(NetworkPanel view)
    {
        SetStatus(view.Link, view.IsStale);
        _graph.Draw((view.Down, Theme.Line), (view.Up, Theme.Upload));
        _scale.Text = view.Scale;
        _down.Text = "↓ " + view.DownRate;
        _up.Text = "↑ " + view.UpRate;
        _address.Text = view.Address;
        _ping.Text = view.Ping;
        _ping.Opacity = OverlayPanel.Dim(view.PingIsStale);
        _values.Opacity = OverlayPanel.Dim(view.IsStale);
    }
}

/// <summary>THERMAL. 도우미가 보낸 온도와 팬 속도의 목록. 다 못 넣으면 마지막 줄이 "외 N개"다.</summary>
internal sealed class ThermalBox : HudPanel
{
    private const double RowHeight = 25;

    private readonly TextBlock[] _labels = new TextBlock[FullscreenPresenter.ThermalRows];
    private readonly TextBlock[] _values = new TextBlock[FullscreenPresenter.ThermalRows];
    private readonly Grid[] _rows = new Grid[FullscreenPresenter.ThermalRows];

    public ThermalBox()
        : base("THERMAL")
    {
        for (var index = 0; index < _rows.Length; index++)
        {
            _labels[index] = Line(Theme.Korean, 15.5, Theme.Label);
            _values[index] = OverlayPanel.Text(Theme.Mono, 15.5, Theme.Value);
            _values[index].Margin = new Thickness(12, 0, 0, 0);
            _rows[index] = Pair(_labels[index], _values[index], RowHeight);
            _rows[index].Visibility = Visibility.Collapsed;
            Body.Children.Add(_rows[index]);
        }
    }

    public void Draw(ThermalPanel view)
    {
        // "외 N개"는 목록의 다음 줄에 이름 자리에 적는다.
        var lines = view.Rows.Count + (view.More is null ? 0 : 1);
        for (var index = 0; index < _rows.Length; index++)
        {
            var shown = index < lines;
            _rows[index].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown)
            {
                continue;
            }

            var row = index < view.Rows.Count ? view.Rows[index] : new LabelValue(view.More ?? "", "");
            _labels[index].Text = row.Label;
            _values[index].Text = row.Value;
        }

        Body.Opacity = OverlayPanel.Dim(view.IsStale);
    }
}
