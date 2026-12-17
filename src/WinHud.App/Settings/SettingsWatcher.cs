using System.IO;

namespace WinHud.App.Settings;

/// <summary>
/// 설정 파일이 바뀌는 것을 지켜본다(05 문서 4절). 저장, 새로 생김, 지워짐, 다른 파일로 바꿔치기를 모두 변경으로 본다.
/// 편집기는 한 번 저장하면서 변경을 여러 번 내므로, 마지막 변경에서 Debounce만큼 조용해진 뒤에 한 번 알린다.
/// </summary>
internal sealed class SettingsWatcher : IDisposable
{
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(500);

    private readonly string _fileName;
    private readonly FileSystemWatcher _watcher;
    private readonly ITimer _timer;

    /// <summary>changed는 타이머의 스레드에서 불린다.</summary>
    public SettingsWatcher(string path, TimeProvider time, Action changed)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        _fileName = Path.GetFileName(fullPath);

        // 폴더가 없으면 지켜볼 수 없다. 파일은 없어도 된다. 나중에 생기는 것도 변경이다.
        Directory.CreateDirectory(directory);

        _timer = time.CreateTimer(_ => changed(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _watcher = new FileSystemWatcher(directory)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += OnChanged;
        _watcher.Created += OnChanged;
        _watcher.Deleted += OnChanged;
        _watcher.Renamed += OnRenamed;

        // 알림이 한꺼번에 너무 많이 와서 놓친 것이 있을 수 있다. 바뀐 것으로 보고 다시 읽게 한다.
        _watcher.Error += (_, _) => Touch();
        _watcher.EnableRaisingEvents = true;
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _timer.Dispose();
    }

    /// <summary>변경을 하나 봤다. 기다리는 시간을 처음부터 다시 센다.</summary>
    internal void Touch()
    {
        try
        {
            _timer.Change(Debounce, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // 닫는 도중에 온 알림이다.
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs change)
    {
        if (IsSettingsFile(change.Name))
        {
            Touch();
        }
    }

    // 편집기가 임시 파일에 쓴 뒤 이름을 바꿔 덮는 경우와, 설정 파일의 이름을 바꿔 치운 경우.
    private void OnRenamed(object sender, RenamedEventArgs change)
    {
        if (IsSettingsFile(change.Name) || IsSettingsFile(change.OldName))
        {
            Touch();
        }
    }

    private bool IsSettingsFile(string? name) => string.Equals(name, _fileName, StringComparison.OrdinalIgnoreCase);
}
