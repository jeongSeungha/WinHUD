using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using WinHud.Core.Online;

namespace WinHud.App.Settings;

/// <summary>
/// 일정 주소 입력 창(05 문서 7절). 주소는 비밀번호처럼 다룬다: 입력 칸은 글자를 가리고, 저장된 주소는 다시 보여주지 않는다.
/// 저장하기 전에 그 주소에서 일정을 한 번 받아 보고, 받아질 때만 저장한다.
/// </summary>
internal sealed class CalendarAddressWindow : Window
{
    public const string HasAddress = "저장된 주소 있음";
    public const string NoAddress = "저장된 주소 없음";

    private static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(30);

    private readonly SecretStore _secrets;
    private readonly TimeProvider _time;
    private readonly Action<IReadOnlyList<AgendaItem>?> _changed;
    private readonly CancellationTokenSource _closed = new();
    private readonly PasswordBox _address = new() { MaxLength = CalendarAddress.MaxLength };
    private readonly TextBlock _stored = new() { Margin = new Thickness(0, 12, 0, 4) };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), MinHeight = 32 };
    private readonly Button _save = NewButton("저장");
    private readonly Button _remove = NewButton("지우기");

    /// <summary>changed는 주소를 저장했을 때 그때 받은 일정을, 지웠을 때 null을 받는다.</summary>
    public CalendarAddressWindow(SecretStore secrets, TimeProvider time, Action<IReadOnlyList<AgendaItem>?> changed)
    {
        _secrets = secrets;
        _time = time;
        _changed = changed;

        Title = "WinHUD 일정 주소";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var close = NewButton("닫기");
        close.IsCancel = true;
        close.Click += (_, _) => Close();
        _save.IsDefault = true;
        _save.Click += async (_, _) => await SaveAsync();
        _remove.Click += (_, _) => Remove();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };
        buttons.Children.Add(_save);
        buttons.Children.Add(_remove);
        buttons.Children.Add(close);

        var rows = new StackPanel { Margin = new Thickness(16) };
        rows.Children.Add(new TextBlock
        {
            Text = "Outlook 일정의 게시 주소(ICS)를 붙여 넣으세요. 주소는 암호화해서 이 PC에만 저장하고 다시 보여주지 않습니다.",
            TextWrapping = TextWrapping.Wrap,
        });
        rows.Children.Add(_stored);
        rows.Children.Add(_address);
        rows.Children.Add(_message);
        rows.Children.Add(buttons);
        Content = rows;

        ShowStored();
        Closed += (_, _) => _closed.Cancel();
    }

    private static Button NewButton(string text) => new()
    {
        Content = text,
        MinWidth = 72,
        Margin = new Thickness(8, 0, 0, 0),
        Padding = new Thickness(8, 3, 8, 3),
    };

    private void ShowStored()
    {
        var stored = false;
        try
        {
            stored = _secrets.Read(SecretStore.CalendarAddressName) is not null;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            // 읽지 못하면 없는 것으로 보인다.
        }

        _stored.Text = stored ? HasAddress : NoAddress;
        _remove.IsEnabled = stored;
    }

    private async Task SaveAsync()
    {
        if (!CalendarAddress.TryParse(_address.Password, out var address))
        {
            _message.Text = CalendarAddressCheck.WrongForm;
            return;
        }

        _save.IsEnabled = false;
        _remove.IsEnabled = false;
        _message.Text = CalendarAddressCheck.Checking;
        try
        {
            var result = await CalendarAddressCheck.RunAsync(cancellation => FetchTodayAsync(address, cancellation), _closed.Token);
            if (result.Items is { } items)
            {
                // 받아 본 주소를 그대로 저장한다.
                _secrets.Write(SecretStore.CalendarAddressName, address.OriginalString);
                _address.Clear();
                _changed(items);
            }

            _message.Text = result.Message;
        }
        catch (OperationCanceledException)
        {
            // 받아 보는 중에 창을 닫았다. 저장하지 않는다.
            return;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            _message.Text = CalendarAddressCheck.NotSaved;
        }

        _save.IsEnabled = true;
        ShowStored();
    }

    private void Remove()
    {
        try
        {
            if (_secrets.Remove(SecretStore.CalendarAddressName))
            {
                _changed(null);
            }

            _message.Text = CalendarAddressCheck.Removed;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            _message.Text = CalendarAddressCheck.NotSaved;
        }

        ShowStored();
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or CryptographicException;

    // 요청에 헤더를 더하지 않는다. 일정 수집기와 같은 조건이다.
    private async Task<IReadOnlyList<AgendaItem>> FetchTodayAsync(Uri address, CancellationToken cancellation)
    {
        using var http = new HttpClient { Timeout = FetchTimeout };
        var zone = TimeZoneInfo.Local;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).DateTime);
        return await new CalendarClient(http).FetchDayAsync(address, today, zone, cancellation).ConfigureAwait(false);
    }
}
