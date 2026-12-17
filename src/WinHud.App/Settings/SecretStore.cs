using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace WinHud.App.Settings;

/// <summary>
/// 비밀 값을 DPAPI(현재 사용자 범위)로 암호화해 파일 하나에 둔다(설계 6절).
/// 암호화하는 내용은 이름과 값의 묶음이다. 지금은 일정 주소 하나만 넣는다.
/// 값은 이 클래스 밖에서 로그나 파일에 쓰지 않는다.
/// </summary>
internal sealed class SecretStore
{
    /// <summary>일정 게시 주소의 이름.</summary>
    public const string CalendarAddressName = "calendarUrl";

    private readonly string _path;

    public SecretStore(string path) => _path = path;

    /// <summary>저장된 값. 없으면 null이다. 파일을 풀 수 없으면 없는 것으로 본다.</summary>
    public string? Read(string name) => Load().GetValueOrDefault(name);

    public void Write(string name, string value)
    {
        var values = Load();
        values[name] = value;
        Save(values);
    }

    /// <summary>값을 지운다. 지울 값이 있었으면 true다. 남은 값이 없으면 파일도 지운다.</summary>
    public bool Remove(string name)
    {
        var values = Load();
        if (!values.Remove(name))
        {
            return false;
        }

        if (values.Count == 0)
        {
            File.Delete(_path);
        }
        else
        {
            Save(values);
        }

        return true;
    }

    private Dictionary<string, string> Load()
    {
        byte[] secret;
        try
        {
            secret = File.ReadAllBytes(_path);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new Dictionary<string, string>();
        }

        try
        {
            var plain = ProtectedData.Unprotect(secret, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? new Dictionary<string, string>();
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            // 다른 사용자가 암호화했거나 깨진 파일이다. 없는 것으로 보고, 다음에 쓸 때 덮어쓴다.
            return new Dictionary<string, string>();
        }
    }

    private void Save(Dictionary<string, string> values)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var secret = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(values), null, DataProtectionScope.CurrentUser);

        // 쓰는 도중에 끊겨도 앞의 파일이 남도록 다른 이름으로 쓴 뒤 바꿔 놓는다.
        var temporary = _path + ".tmp";
        File.WriteAllBytes(temporary, secret);
        File.Move(temporary, _path, overwrite: true);
    }
}
