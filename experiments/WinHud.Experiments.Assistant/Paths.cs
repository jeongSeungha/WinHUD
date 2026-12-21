using System.IO;

namespace WinHud.Experiments.Assistant;

/// <summary>실험이 쓰는 파일의 위치. 어느 것도 레포 안에 두지 않는다.</summary>
internal static class Paths
{
    /// <summary>Google이 직접 낸 4비트 파일(문서 08 4절).</summary>
    public const string ModelFile = "gemma-4-12b-it-qat-q4_0.gguf";

    /// <summary>2026-12-18에 Hugging Face가 보여 준 크기와 SHA-256.</summary>
    public const long ModelBytes = 6_975_879_296;

    public const string ModelSha256 = "93567e57a8fe10b23569b9d9ec38cd005deedf71e29477c421a4b83f418a538b";

    public static string LocalData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinHUD");

    public static string Models => Path.Combine(LocalData, "models");

    public static string Cuda => Path.Combine(LocalData, "cuda");

    public static string DefaultModel => Path.Combine(Models, ModelFile);

    /// <summary>한국어 답. 사용자만 읽는다. PC의 Claude 세션은 읽지 않는다.</summary>
    public static string KoreanAnswers => Path.Combine(LocalData, "experiment-korean.txt");

    /// <summary>llama.cpp가 남기는 로그. 대화 내용은 들어가지 않는다.</summary>
    public static string NativeLog => Path.Combine(LocalData, "experiment-native.log");

    public static string Keys => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinHUD", "experiment-keys.dat");
}
