using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using WinHud.Core.Online;

namespace WinHud.Experiments.CalendarProbe;

/// <summary>실험 3: Outlook에 넣은 일정이 게시 주소에 나타나기까지 걸리는 시간을 잰다.</summary>
internal static class CalendarCommand
{
    private const string NoAddress = "저장된 일정 주소가 없습니다. 사용자가 자기 터미널에서 calendar-set을 먼저 실행해야 합니다.";

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);

    public static int Set(string[] args)
    {
        Console.Write("Outlook에서 받은 ICS 게시 주소를 붙여넣고 Enter를 누르세요: ");
        var text = Console.ReadLine()?.Trim();
        ClearScreen();

        if (string.IsNullOrEmpty(text))
        {
            Console.WriteLine("입력이 없습니다. 이 명령은 사용자가 자기 터미널에서 직접 실행해야 합니다.");
            return Commands.UsageError;
        }

        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text["webcal://".Length..];
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            Console.WriteLine("https로 시작하는 주소가 아닙니다. 저장하지 않았습니다.");
            return Commands.UsageError;
        }

        UrlStore.Save(uri.AbsoluteUri);
        Console.WriteLine("저장했습니다. 주소는 화면과 결과 파일에 표시하지 않습니다.");
        return Commands.Ok;
    }

    public static int Check(string[] args)
    {
        try
        {
            var uri = UrlStore.Load();
            if (uri is null)
            {
                Console.WriteLine(NoAddress);
                return Commands.UsageError;
            }

            using var http = NewClient();
            var clock = Stopwatch.StartNew();
            var ics = http.GetStringAsync(uri).GetAwaiter().GetResult();
            clock.Stop();

            var items = CalendarClient.ParseDay(ics, DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
            Console.WriteLine("fetch: ok");
            Console.WriteLine("fetchMs: " + clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("chars: " + ics.Length.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("eventsToday: " + items.Count.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("allDayToday: " + items.Count(item => item.IsAllDay).ToString(CultureInfo.InvariantCulture));
            return Commands.Ok;
        }
        catch (Exception ex)
        {
            Console.WriteLine("fetch: failed (" + Describe(ex) + ")");
            return Commands.NotMet;
        }
    }

    public static int Watch(string[] args)
    {
        var marker = Options.Value(args, "--marker");
        if (string.IsNullOrWhiteSpace(marker))
        {
            Console.WriteLine("usage: calendar-watch --marker <일정 제목> [--out <파일>] [--interval-sec 60] [--timeout-min 45]");
            return Commands.UsageError;
        }

        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "calendar.txt");
        var interval = TimeSpan.FromSeconds(Math.Max(10, Options.Int(args, "--interval-sec", 60)));
        var timeout = TimeSpan.FromMinutes(Math.Max(1, Options.Int(args, "--timeout-min", 45)));
        var started = DateTimeOffset.Now;

        WatchResult result;
        try
        {
            var uri = UrlStore.Load();
            if (uri is null)
            {
                Console.WriteLine(NoAddress);
                return Commands.UsageError;
            }

            using var http = NewClient();
            var poll = 0;

            async Task<bool> Probe(CancellationToken cancellationToken)
            {
                poll++;
                try
                {
                    var ics = await http.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
                    var today = DateOnly.FromDateTime(DateTime.Now);
                    var found = HasMarker(ics, today, marker) || HasMarker(ics, today.AddDays(1), marker);
                    Console.WriteLine($"poll {poll} {DateTime.Now:HH:mm:ss} {(found ? "found" : "not yet")}");
                    return found;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"poll {poll} {DateTime.Now:HH:mm:ss} failed ({Describe(ex)})");
                    throw;
                }
            }

            result = PublishWatch
                .RunAsync(Probe, (duration, token) => Task.Delay(duration, token), TimeProvider.System, interval, timeout, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            Console.WriteLine("watch: failed (" + Describe(ex) + ")");
            return Commands.Crashed;
        }

        var pass = result.WithinLimit(Limit);
        var report = new ProbeReport("calendar", started);
        report.Add("marker", marker);
        report.Add("intervalSeconds", interval.TotalSeconds, "0");
        report.Add("limitMinutes", Limit.TotalMinutes, "0");
        report.Add("found", result.Found ? "yes" : "no");
        report.Add("elapsedMinutes", result.Elapsed.TotalMinutes, "0.0");
        report.Add("polls", result.Polls.ToString(CultureInfo.InvariantCulture));
        report.Add("failedPolls", result.FailedPolls.ToString(CultureInfo.InvariantCulture));
        report.Add("verdict", pass ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());

        return pass ? Commands.Ok : Commands.NotMet;
    }

    public static int Clear(string[] args)
    {
        Console.WriteLine(UrlStore.Clear() ? "저장해 둔 주소를 지웠습니다." : "저장된 주소가 없습니다.");
        return Commands.Ok;
    }

    private static HttpClient NewClient() => new() { Timeout = TimeSpan.FromSeconds(30) };

    private static bool HasMarker(string ics, DateOnly day, string marker)
    {
        foreach (var item in CalendarClient.ParseDay(ics, day, TimeZoneInfo.Local))
        {
            if (string.Equals(item.Title.Trim(), marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>예외의 메시지에는 주소가 섞일 수 있어서 종류와 HTTP 상태만 알린다.</summary>
    private static string Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: { } status } => "http " + ((int)status).ToString(CultureInfo.InvariantCulture),
        FormatException => "응답이 ICS 형식이 아님",
        _ => ex.GetType().Name,
    };

    private static void ClearScreen()
    {
        if (Console.IsOutputRedirected)
        {
            return;
        }

        try
        {
            Console.Clear();
        }
        catch (IOException)
        {
        }
    }
}
