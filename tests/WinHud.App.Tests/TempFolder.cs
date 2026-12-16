namespace WinHud.App.Tests;

/// <summary>테스트 하나가 쓰고 지우는 임시 폴더.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder(string label)
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"winhud-{label}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(params string[] parts) => System.IO.Path.Combine(parts.Prepend(Path).ToArray());

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch (IOException)
        {
            // 아직 잡고 있는 파일이 있으면 임시 폴더에 남긴다.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
