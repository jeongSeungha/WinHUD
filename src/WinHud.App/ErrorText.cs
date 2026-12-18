using System.Diagnostics;
using System.Net.Http;
using System.Text;

namespace WinHud.App;

/// <summary>
/// 예외를 로그에 적을 글로 바꾼다(05 문서 8절). 예외의 메시지는 적지 않는다.
/// 메시지에는 접속한 곳이나 사용자 폴더의 경로가 들어갈 수 있다.
/// </summary>
internal static class ErrorText
{
    private const int MaxFrames = 12;

    /// <summary>예외의 종류. HTTP 응답이 실패였으면 상태 번호를 붙인다.</summary>
    public static string Kind(Exception error) =>
        error is HttpRequestException { StatusCode: { } status }
            ? $"{error.GetType().Name} {(int)status}"
            : error.GetType().Name;

    /// <summary>
    /// 처리하지 못한 예외를 한 줄로 적는다. 예외의 종류(안쪽 예외까지)와 거쳐 온 메서드의 이름만 적는다.
    /// 파일 경로와 줄 번호는 넣지 않는다. 빌드한 PC의 사용자 폴더가 드러나기 때문이다.
    /// </summary>
    public static string Crash(Exception error)
    {
        var text = new StringBuilder(Kind(error));
        for (var inner = error.InnerException; inner is not null; inner = inner.InnerException)
        {
            text.Append(" <- ").Append(Kind(inner));
        }

        var frames = new StackTrace(error, fNeedFileInfo: false).GetFrames();
        foreach (var frame in frames.Take(MaxFrames))
        {
            var method = frame.GetMethod();
            if (method is not null)
            {
                text.Append(" | ").Append(method.DeclaringType?.FullName ?? "?").Append('.').Append(method.Name);
            }
        }

        return text.ToString();
    }
}
