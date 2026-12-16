using System.Globalization;

namespace WinHud.Core.Logging;

/// <summary>
/// 날짜별 로그 파일. 하루에 파일 하나를 쓰고 RetentionDays일이 지난 파일을 지운다(설계 7절).
/// 로그를 쓰지 못해도 예외를 던지지 않는다. 로그 때문에 프로그램이 멈추면 안 되기 때문이다.
/// </summary>
public sealed class FileLog
{
    public const int RetentionDays = 7;

    private const string DayFormat = "yyyy-MM-dd";

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _prefix;
    private readonly TimeProvider _time;
    private DateOnly _cleaned;

    public FileLog(string directory, string prefix, TimeProvider time)
    {
        _directory = directory;
        _prefix = prefix;
        _time = time;
    }

    public string PathFor(DateOnly day) =>
        Path.Combine(_directory, $"{_prefix}-{day.ToString(DayFormat, CultureInfo.InvariantCulture)}.log");

    public void Write(string message)
    {
        var now = _time.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        var line = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + Flatten(message) + Environment.NewLine;

        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                if (_cleaned != today)
                {
                    RemoveOld(today);
                    _cleaned = today;
                }

                File.AppendAllText(PathFor(today), line);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // 로그를 쓰지 못한 것은 알릴 곳이 없다. 넘어간다.
            }
        }
    }

    // 오늘을 포함해 RetentionDays일치만 남긴다. 이름에서 날짜를 읽을 수 없는 파일은 건드리지 않는다.
    private void RemoveOld(DateOnly today)
    {
        var oldest = today.AddDays(-(RetentionDays - 1));
        foreach (var path in Directory.EnumerateFiles(_directory, _prefix + "-*.log"))
        {
            var day = Path.GetFileNameWithoutExtension(path)[(_prefix.Length + 1)..];
            if (DateOnly.TryParseExact(day, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var written)
                && written < oldest)
            {
                File.Delete(path);
            }
        }
    }

    // 한 줄에 메시지 하나가 되게 줄바꿈을 지운다.
    private static string Flatten(string message) => message.Replace('\r', ' ').Replace('\n', ' ');
}
