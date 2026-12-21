using System.Globalization;
using System.IO;
using System.Text;

namespace WinHud.Experiments.Assistant;

/// <summary>실험 결과를 한 줄에 `이름: 값` 하나씩 적는 글 파일로 남긴다.</summary>
public sealed class ProbeReport
{
    private readonly List<KeyValuePair<string, string>> _lines = new();

    public ProbeReport(string experiment, DateTimeOffset time)
    {
        Add("experiment", experiment);
        Add("time", time.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
    }

    public void Add(string key, string value) => _lines.Add(new KeyValuePair<string, string>(key, value));

    public void Add(string key, double value, string format = "0.00") =>
        Add(key, value.ToString(format, CultureInfo.InvariantCulture));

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
