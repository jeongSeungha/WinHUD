using System.Text;
using WinHud.Experiments.Assistant.Cloud;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 클라우드 키를 저장하고 지운다. 사용자가 자기 터미널에서 돌린다.
/// 입력은 화면에 찍지 않는다. 입력이 터미널이 아니면(다른 프로그램이 돌리면) 거절한다.
/// </summary>
internal static class KeyCommand
{
    public static int Set(string[] args)
    {
        var provider = Options.Value(args, "--provider");
        if (provider is null || !KeyStore.Providers.Contains(provider))
        {
            Console.WriteLine("usage: key-set --provider claude|openai|gemini");
            return Commands.UsageError;
        }

        if (Console.IsInputRedirected)
        {
            Console.WriteLine("이 명령은 사용자가 자기 터미널에서 직접 실행해야 합니다.");
            return Commands.UsageError;
        }

        Console.Write($"{provider}의 키를 붙여넣고 Enter를 누르세요(화면에 보이지 않습니다): ");
        var key = ReadMasked();
        if (key.Length == 0)
        {
            Console.WriteLine("입력이 없습니다. 저장하지 않았습니다.");
            return Commands.UsageError;
        }

        KeyStore.Default.Save(provider, key);
        Console.WriteLine("저장했습니다. 키는 화면과 결과 파일에 표시하지 않습니다. 실험이 끝나면 key-clear로 지웁니다.");
        return Commands.Ok;
    }

    public static int Clear(string[] args)
    {
        Console.WriteLine(KeyStore.Default.Clear() ? "저장된 키를 모두 지웠습니다." : "저장된 키가 없습니다.");
        return Commands.Ok;
    }

    private static string ReadMasked()
    {
        var key = new StringBuilder();
        while (true)
        {
            var info = Console.ReadKey(intercept: true);
            if (info.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (info.Key == ConsoleKey.Backspace)
            {
                if (key.Length > 0)
                {
                    key.Length--;
                }

                continue;
            }

            if (!char.IsControl(info.KeyChar))
            {
                key.Append(info.KeyChar);
            }
        }

        Console.WriteLine();
        return key.ToString().Trim();
    }
}
