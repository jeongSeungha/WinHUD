using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Security;
using System.Windows.Forms;
using WinHud.Core.Settings;

namespace WinHud.App.Shell;

/// <summary>
/// 트레이 아이콘과 메뉴(05 문서 7절과 16절, 06 문서 3절). WPF에는 트레이 아이콘이 없어서 Windows Forms의 것을 쓴다.
/// 아이콘은 그림 파일을 두지 않고 작은 고리 모양으로 그린다.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int IconSize = 32;
    private const int NoticeMilliseconds = 5000;

    private readonly Autostart _autostart;
    private readonly string _executablePath;
    private readonly Action<string> _log;
    private readonly Action<Exception> _failed;
    private readonly Icon _image = DrawRing();
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _openFullscreen;
    private readonly ToolStripMenuItem _layout = new("오버레이 형식");
    private readonly ToolStripMenuItem _compact;
    private readonly ToolStripMenuItem _tall;
    private readonly NotifyIcon _icon;

    /// <summary>
    /// executablePath는 "로그온 때 시작"을 켤 때 등록할 실행 파일이다. setLayout은 "오버레이 형식"에서 고른 형식을 받는다.
    /// failed는 메뉴에서 한 일이 예외로 끝났을 때 불린다.
    /// </summary>
    public TrayIcon(
        Autostart autostart,
        string executablePath,
        Action openFullscreen,
        Action<OverlayLayout> setLayout,
        Action openCalendarAddress,
        Action exit,
        Action<string> log,
        Action<Exception> failed)
    {
        _autostart = autostart;
        _executablePath = executablePath;
        _log = log;
        _failed = failed;

        var startAtLogon = new ToolStripMenuItem("로그온 때 시작");
        startAtLogon.Click += (_, _) => ToggleAutostart();
        _openFullscreen = new ToolStripMenuItem("전체 화면 열기", null, (_, _) => openFullscreen());
        _compact = new ToolStripMenuItem("짧게", null, (_, _) => setLayout(OverlayLayout.Compact));
        _tall = new ToolStripMenuItem("길게", null, (_, _) => setLayout(OverlayLayout.Tall));
        _layout.DropDownItems.Add(_compact);
        _layout.DropDownItems.Add(_tall);
        _menu.Items.Add(_openFullscreen);
        _menu.Items.Add(_layout);
        _menu.Items.Add(new ToolStripMenuItem("일정 주소 입력…", null, (_, _) => openCalendarAddress()));
        _menu.Items.Add(startAtLogon);
        _menu.Items.Add(new ToolStripMenuItem("종료", null, (_, _) => exit()));

        // 체크는 등록 값이 있는지를 보여준다. 메뉴를 열 때마다 다시 읽는다.
        _menu.Opening += (_, _) => startAtLogon.Checked = _autostart.IsEnabled;

        // 메뉴에서 일어난 예외를 Windows Forms가 자기 창으로 띄우지 않게 한다.
        Application.ThreadException += OnThreadException;

        _icon = new NotifyIcon
        {
            Icon = _image,
            Text = "WinHUD",
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    /// <summary>"전체 화면 열기" 옆에 단축키를 적는다. 등록하지 못했으면 null을 주어 지운다.</summary>
    public void ShowHotkey(string? hotkey) => _openFullscreen.ShortcutKeyDisplayString = hotkey;

    /// <summary>
    /// "오버레이 형식"에서 지금 쓰는 형식에 체크를 둔다. canChange가 false면 메뉴를 흐리게 한다.
    /// 설정 파일을 해석할 수 없는 동안에는 앱이 그 파일을 고쳐 쓰지 않는다(05 문서 16.1절).
    /// </summary>
    public void ShowLayout(OverlayLayout layout, bool canChange)
    {
        _compact.Checked = layout == OverlayLayout.Compact;
        _tall.Checked = layout == OverlayLayout.Tall;
        _layout.Enabled = canChange;
    }

    /// <summary>트레이 알림을 한 번 띄운다.</summary>
    public void Notify(string text) => _icon.ShowBalloonTip(NoticeMilliseconds, "WinHUD", text, ToolTipIcon.Warning);

    public void Dispose()
    {
        Application.ThreadException -= OnThreadException;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _image.Dispose();
    }

    private void OnThreadException(object sender, ThreadExceptionEventArgs unhandled) => _failed(unhandled.Exception);

    private void ToggleAutostart()
    {
        try
        {
            if (_autostart.IsEnabled)
            {
                _autostart.Disable();
                _log("autostart: turned off");
            }
            else
            {
                _autostart.Enable(_executablePath);
                _log("autostart: turned on");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            _log($"autostart: change failed ({ErrorText.Kind(error)})");
        }
    }

    // 빈 고리 위에 청록 호를 그린다. 오버레이의 링 게이지와 같은 모양이다.
    private static Icon DrawRing()
    {
        using var bitmap = new Bitmap(IconSize, IconSize);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var track = new Pen(Color.FromArgb(0x1F, 0x3A, 0x4D), 5))
        using (var line = new Pen(Color.FromArgb(0x4F, 0xD8, 0xF0), 5))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            graphics.DrawEllipse(track, 4, 4, IconSize - 8, IconSize - 8);
            graphics.DrawArc(line, 4, 4, IconSize - 8, IconSize - 8, -90, 250);
        }

        // 비트맵에서 만든 아이콘 핸들은 직접 지워야 한다. 복사본은 자기 핸들을 가진다.
        var handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally
        {
            User32.DestroyIcon(handle);
        }
    }
}
