using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinHud.App.Drawing;
using WinHud.App.Overlay;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

// 전체 화면 HUD의 오른쪽 기둥(06 문서 5절): MEDIA, SCHEDULE, WEATHER, ACTIVE WINDOW, PROCESSES, CONTROLS.
// 무엇을 쓸지는 FullscreenPresenter가 정한다. 여기서는 그리기만 한다.

/// <summary>
/// MEDIA. 앨범 그림, 제목, 가수, 진행 막대와 지금 위치·전체 길이. 머리글 줄에 재생 중인지.
/// 그림은 메모리에서만 풀고 디스크에 쓰지 않는다. 다른 프로그램이 준 자료라서 풀리지 않으면 없는 것으로 둔다.
/// </summary>
internal sealed class MediaBox : HudPanel
{
    private const double ArtSize = 120;

    // 화면이 150%로 늘어나도 흐리지 않을 만큼만 푼다.
    private const int ArtPixels = 240;

    // 그림 전체를 칸 안에 맞춘다. 브라우저는 가로로 긴 동영상 썸네일을 주기도 해서, 칸을 채우면 양옆이 잘린다(06 문서 13.4절).
    private readonly Image _art = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _note = OverlayPanel.Text(new FontFamily("Segoe UI Symbol"), 44, Theme.Label);
    private readonly TextBlock _title = Line(Theme.Korean, 20, Theme.Value);
    private readonly TextBlock _artist = Line(Theme.Korean, 16, Theme.Label);
    private readonly HudBar _progress = new() { Height = 6 };
    private readonly TextBlock _position = OverlayPanel.Text(Theme.Mono, 14, Theme.Label);
    private readonly TextBlock _duration = OverlayPanel.Text(Theme.Mono, 14, Theme.Label);
    private readonly StackPanel _timeline = new() { VerticalAlignment = VerticalAlignment.Bottom };
    private readonly Grid _player = new() { Height = ArtSize };
    private readonly TextBlock _notice = OverlayPanel.Text(Theme.Korean, 17, Theme.Label);
    private byte[]? _artBytes;

    public MediaBox()
        : base("MEDIA")
    {
        _note.Text = "♪";
        _note.HorizontalAlignment = HorizontalAlignment.Center;
        var frame = new Grid { Width = ArtSize, Height = ArtSize, ClipToBounds = true };
        frame.Children.Add(new Border { Background = Theme.Track });
        frame.Children.Add(_note);
        frame.Children.Add(_art);
        frame.Children.Add(new Border { BorderBrush = Theme.PanelBorder, BorderThickness = new Thickness(1) });

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        _artist.Margin = new Thickness(0, 2, 0, 0);
        words.Children.Add(_title);
        words.Children.Add(_artist);

        _duration.Margin = new Thickness(12, 0, 0, 0);
        _timeline.Children.Add(_progress);
        _timeline.Children.Add(Pair(_position, _duration, 22));

        var info = new Grid { Margin = new Thickness(16, 0, 0, 0) };
        info.Children.Add(words);
        info.Children.Add(_timeline);

        _player.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _player.ColumnDefinitions.Add(new ColumnDefinition());
        SetColumn(info, 1);
        _player.Children.Add(frame);
        _player.Children.Add(info);

        _notice.Visibility = Visibility.Collapsed;
        Body.Children.Add(_player);
        Body.Children.Add(_notice);
    }

    public void Draw(MediaPanel view, TimeSpan? at)
    {
        SetStatus(view.Status, view.IsStale);
        var notice = view.Notice is not null;
        _notice.Text = view.Notice ?? "";
        _notice.Visibility = notice ? Visibility.Visible : Visibility.Collapsed;
        _player.Visibility = notice ? Visibility.Collapsed : Visibility.Visible;
        _player.Opacity = OverlayPanel.Dim(view.IsStale);

        _title.Text = view.Title;
        _artist.Text = view.Artist;

        // 곡이 같으면 같은 배열이다. 배열이 바뀔 때만 그림을 다시 푼다.
        if (!ReferenceEquals(view.Artwork, _artBytes))
        {
            _artBytes = view.Artwork;
            _art.Source = Decode(view.Artwork);

            // 그림이 칸보다 납작하면 위아래가 빈다. 그 자리로 뒤의 음표가 비치지 않게 그림이 있으면 음표를 감춘다.
            _note.Visibility = _art.Source is null ? Visibility.Visible : Visibility.Hidden;
        }

        _timeline.Visibility = view.HasProgress ? Visibility.Visible : Visibility.Hidden;
        _progress.Set(view.Fraction, Theme.Line, at);
        _position.Text = view.Position;
        _duration.Text = view.Duration;
    }

    public override void Frame(TimeSpan now) => _progress.Frame(now);

    // 그림으로 풀리지 않으면 null이다. 그때는 빈 틀과 음표가 보인다.
    private static ImageSource? Decode(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = ArtPixels;
            image.StreamSource = new MemoryStream(bytes, writable: false);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            // 믿지 않는 입력이다. 어떤 이유로든 풀리지 않으면 그림이 없는 것으로 둔다.
            return null;
        }
    }
}

/// <summary>
/// SCHEDULE. 오늘 하루의 가로 타임라인과 그 아래의 남은 일정 세 개까지. 종일 일정은 타임라인 위의 가는 줄과 "종일"로 적는다.
/// </summary>
internal sealed class ScheduleBox : HudPanel
{
    private const double LineHeight = 24;

    private readonly TextBlock _allDay = Line(Theme.Korean, 15, Theme.Label);
    private readonly DayTimeline _timeline = new() { Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBlock[] _lines = new TextBlock[FullscreenPresenter.AgendaRows];
    private readonly StackPanel _agenda = new();
    private readonly TextBlock _notice = OverlayPanel.Text(Theme.Korean, 17, Theme.Label);

    public ScheduleBox()
        : base("SCHEDULE")
    {
        _allDay.Height = 22;
        _allDay.Visibility = Visibility.Collapsed;
        _agenda.Children.Add(_allDay);
        _agenda.Children.Add(_timeline);
        for (var index = 0; index < _lines.Length; index++)
        {
            _lines[index] = Line(Theme.Korean, 16.5, Theme.Value);
            _lines[index].Height = LineHeight;
            _agenda.Children.Add(_lines[index]);
        }

        _notice.Visibility = Visibility.Collapsed;
        Body.Children.Add(_agenda);
        Body.Children.Add(_notice);
    }

    public void Draw(SchedulePanel view)
    {
        SetStatus(view.ReceivedAt);
        var notice = view.Notice is not null;
        _notice.Text = view.Notice ?? "";
        _notice.Visibility = notice ? Visibility.Visible : Visibility.Collapsed;
        _agenda.Visibility = notice ? Visibility.Collapsed : Visibility.Visible;
        _agenda.Opacity = OverlayPanel.Dim(view.IsDimmed);

        _allDay.Text = view.AllDay ?? "";
        _allDay.Visibility = view.AllDay is null ? Visibility.Collapsed : Visibility.Visible;
        _timeline.Set(view.Blocks, view.Now, view.AllDay is not null);
        for (var index = 0; index < _lines.Length; index++)
        {
            _lines[index].Text = index < view.Lines.Count ? view.Lines[index] : "";
        }
    }
}

/// <summary>WEATHER. 지금 기온과 날씨 설명, 6시간 예보(시각과 기온), 작은 글씨로 출처 표기.</summary>
internal sealed class WeatherBox : HudPanel
{
    private readonly TextBlock _temperature = OverlayPanel.Text(Theme.Mono, 38, Theme.Value);
    private readonly TextBlock _description = Line(Theme.Korean, 18, Theme.Label);
    private readonly TextBlock[] _times = new TextBlock[FullscreenPresenter.ForecastHours];
    private readonly TextBlock[] _values = new TextBlock[FullscreenPresenter.ForecastHours];
    private readonly UniformGrid _hours = new() { Rows = 1, Columns = FullscreenPresenter.ForecastHours, Margin = new Thickness(0, 6, 0, 0) };
    private readonly StackPanel _report = new();
    private readonly TextBlock _attribution = OverlayPanel.Text(Theme.Mono, 11, Theme.Label);
    private readonly TextBlock _notice = OverlayPanel.Text(Theme.Korean, 17, Theme.Label);

    public WeatherBox()
        : base("WEATHER")
    {
        var now = new DockPanel();
        _description.Margin = new Thickness(14, 0, 0, 6);
        _description.VerticalAlignment = VerticalAlignment.Bottom;
        DockPanel.SetDock(_temperature, Dock.Left);
        now.Children.Add(_temperature);
        now.Children.Add(_description);
        _report.Children.Add(now);

        for (var index = 0; index < _times.Length; index++)
        {
            _times[index] = OverlayPanel.Text(Theme.Korean, 13.5, Theme.Label);
            _values[index] = OverlayPanel.Text(Theme.Mono, 16, Theme.Value);
            var cell = new StackPanel();
            cell.Children.Add(_times[index]);
            cell.Children.Add(_values[index]);
            _hours.Children.Add(cell);
        }

        _report.Children.Add(_hours);
        _attribution.Margin = new Thickness(0, 8, 0, 0);
        _notice.Visibility = Visibility.Collapsed;
        Body.Children.Add(_report);
        Body.Children.Add(_attribution);
        Body.Children.Add(_notice);
    }

    public void Draw(WeatherPanel view)
    {
        SetStatus(view.ReceivedAt);
        var notice = view.Notice is not null;
        _notice.Text = view.Notice ?? "";
        _notice.Visibility = notice ? Visibility.Visible : Visibility.Collapsed;
        _report.Visibility = notice ? Visibility.Collapsed : Visibility.Visible;
        _report.Opacity = OverlayPanel.Dim(view.IsDimmed);

        _temperature.Text = view.Temperature;
        _description.Text = view.Description;
        for (var index = 0; index < _times.Length; index++)
        {
            var shown = index < view.Hours.Count;
            _times[index].Text = shown ? view.Hours[index].Time : "";
            _values[index].Text = shown ? view.Hours[index].Temperature : "";
        }

        // 좌표가 없으면 출처 표기를 감춘다.
        _attribution.Text = view.Attribution ?? "";
        _attribution.Visibility = view.Attribution is null ? Visibility.Collapsed : Visibility.Visible;
    }
}

/// <summary>ACTIVE WINDOW. 열기 직전에 쓰던 창의 제목과 프로세스 이름. 길면 끝을 줄인다.</summary>
internal sealed class WindowBox : HudPanel
{
    private readonly TextBlock _title = Line(Theme.Korean, 18, Theme.Value);
    private readonly TextBlock _process = Line(Theme.Mono, 15, Theme.Label);

    public WindowBox()
        : base("ACTIVE WINDOW")
    {
        _process.Margin = new Thickness(0, 3, 0, 0);
        Body.Children.Add(_title);
        Body.Children.Add(_process);
    }

    public void Draw(WindowPanel view)
    {
        _title.Text = view.Title;
        _process.Text = view.Process;
        Body.Opacity = OverlayPanel.Dim(view.IsStale);
    }
}

/// <summary>PROCESSES. CPU 사용률 상위 5개의 이름, 사용률, 막대. 막대의 길이는 가장 큰 값에 맞춘다.</summary>
internal sealed class ProcessesBox : HudPanel
{
    private readonly Row[] _rows = new Row[FullscreenPresenter.ProcessRows];

    public ProcessesBox()
        : base("PROCESSES")
    {
        for (var index = 0; index < _rows.Length; index++)
        {
            _rows[index] = new Row();
            Body.Children.Add(_rows[index].Element);
        }
    }

    public void Draw(ProcessesPanel view, TimeSpan? at)
    {
        for (var index = 0; index < _rows.Length; index++)
        {
            var shown = index < view.Rows.Count;
            _rows[index].Element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (shown)
            {
                _rows[index].Draw(view.Rows[index], at);
            }
        }

        Body.Opacity = OverlayPanel.Dim(view.IsStale);
    }

    public override void Frame(TimeSpan now)
    {
        foreach (var row in _rows)
        {
            row.Bar.Frame(now);
        }
    }

    private sealed class Row
    {
        private readonly TextBlock _name = Line(Theme.Korean, 15.5, Theme.Value);
        private readonly TextBlock _percent = OverlayPanel.Text(Theme.Mono, 15.5, Theme.Value);

        public Row()
        {
            _percent.Margin = new Thickness(12, 0, 0, 0);
            Bar.Margin = new Thickness(0, 3, 0, 9);
            Element.Children.Add(Pair(_name, _percent, 20));
            Element.Children.Add(Bar);
        }

        public StackPanel Element { get; } = new();

        public HudBar Bar { get; } = new() { Height = 5 };

        public void Draw(ProcessRow row, TimeSpan? at)
        {
            _name.Text = row.Name;
            _percent.Text = row.Percent;
            Bar.Set(row.Fraction, Theme.Line, at);
        }
    }
}

/// <summary>CONTROLS. 단축키 두 줄: 설정의 단축키(열기·닫기)와 Esc(닫기).</summary>
internal sealed class ControlsBox : HudPanel
{
    private readonly Row _hotkey = new();
    private readonly Row _escape = new();

    public ControlsBox()
        : base("CONTROLS")
    {
        Body.Children.Add(_hotkey.Element);
        Body.Children.Add(_escape.Element);
    }

    public void Draw(ControlsPanel view)
    {
        _hotkey.Draw(view.Hotkey);
        _escape.Draw(view.Escape);
    }

    private sealed class Row
    {
        private readonly TextBlock _key = OverlayPanel.Text(Theme.Mono, 15.5, Theme.Value);
        private readonly TextBlock _action = OverlayPanel.Text(Theme.Korean, 15.5, Theme.Label);

        public Row()
        {
            var chip = new Border
            {
                BorderBrush = Theme.PanelBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(9, 1, 9, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _key,
            };
            Element = Pair(chip, _action, 30);
            Element.Margin = new Thickness(0, 0, 0, 6);
        }

        public Grid Element { get; }

        public void Draw(ControlRow row)
        {
            _key.Text = row.Key;
            _action.Text = row.Action;
            Element.Opacity = OverlayPanel.Dim(row.IsDimmed);
        }
    }
}
