using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace WinHud.Experiments.Assistant.Cloud;

/// <summary>
/// 실험용 클라우드 키. 서비스별 키를 JSON 하나로 묶어 DPAPI(현재 사용자)로 암호화해 둔다.
/// 본 구현의 secrets.dat와 다른 파일이다. 키는 이 클래스 밖에서 화면이나 파일에 찍지 않는다.
/// </summary>
internal sealed class KeyStore
{
    public static readonly string[] Providers = { "claude", "openai", "gemini" };

    private readonly string _path;

    public KeyStore(string path) => _path = path;

    public static KeyStore Default => new(Paths.Keys);

    public void Save(string provider, string key)
    {
        var keys = ReadAll();
        keys[provider] = key;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllBytes(_path, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(keys), null, DataProtectionScope.CurrentUser));
    }

    public string? Load(string provider) => ReadAll().TryGetValue(provider, out var key) ? key : null;

    public bool Clear()
    {
        if (!File.Exists(_path))
        {
            return false;
        }

        File.Delete(_path);
        return true;
    }

    private Dictionary<string, string> ReadAll()
    {
        if (!File.Exists(_path))
        {
            return new Dictionary<string, string>();
        }

        var plain = ProtectedData.Unprotect(File.ReadAllBytes(_path), null, DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? new Dictionary<string, string>();
    }
}
