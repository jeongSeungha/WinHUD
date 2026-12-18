using System.Globalization;
using System.IO;
using System.Text;

namespace WinHud.App.Checks;

/// <summary>
/// check 명령의 결과 파일. 실험 결과와 같은 형식이다: 한 줄에 `이름: 값` 하나, 마지막 줄이 `verdict:`.
/// 경로, 계정 이름, IP 주소, 일정 제목은 넣지 않는다(05 문서 8절).
/// </summary>
internal sealed class CheckReport
{
    private readonly List<KeyValuePair<string, string>> _lines = new();

    public CheckReport(string name, DateTimeOffset time)
    {
        Add("experiment", name);
        Add("time", time.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
    }

    public void Add(string key, string value) => _lines.Add(new KeyValuePair<string, string>(key, value));

    public void Add(string key, bool value) => Add(key, value ? "yes" : "no");

    public void Add(string key, long value) => Add(key, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>값이 없으면 "none"이라고 적는다.</summary>
    public void Add(string key, double? value, string format) =>
        Add(key, value is { } number ? number.ToString(format, CultureInfo.InvariantCulture) : "none");

    public string ToText()
    {
        var text = new StringBuilder();
        foreach (var line in _lines)
        {
            text.Append(line.Key).Append(": ").Append(line.Value).Append('\n');
        }

        return text.ToString();
    }

    public void Save(string path)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, ToText(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
