using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Display;

public class MediaProgressTests
{
    // 재생하는 프로그램이 위치를 알려 준 시각.
    private static readonly DateTimeOffset Updated = new(2026, 12, 17, 12, 0, 0, TimeSpan.FromHours(9));

    private static MediaInfo Media(bool playing, double positionSeconds, double durationSeconds, double rate = 1) =>
        new(
            "곡",
            "가수",
            playing,
            new MediaTimeline(TimeSpan.FromSeconds(positionSeconds), TimeSpan.FromSeconds(durationSeconds), Updated, rate));

    private static double SecondsAt(MediaInfo media, double secondsLater)
    {
        var at = MediaProgress.At(media, Updated.AddSeconds(secondsLater));
        Assert.NotNull(at);
        return at!.Value.Position.TotalSeconds;
    }

    [Fact]
    public void A_playing_track_moves_on_with_the_clock()
    {
        var at = MediaProgress.At(Media(playing: true, 60, 220), Updated.AddSeconds(24));

        Assert.NotNull(at);
        Assert.Equal(TimeSpan.FromSeconds(84), at!.Value.Position);
        Assert.Equal(TimeSpan.FromSeconds(220), at.Value.Duration);
        Assert.Equal(84.0 / 220, at.Value.Fraction, 6);
    }

    [Fact]
    public void A_paused_track_stays_where_it_was()
    {
        Assert.Equal(60, SecondsAt(Media(playing: false, 60, 220), 24), 6);
    }

    [Fact]
    public void Without_a_timeline_there_is_no_position()
    {
        Assert.Null(MediaProgress.At(new MediaInfo("곡", "가수", true), Updated));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Without_a_length_there_is_no_position(double durationSeconds)
    {
        Assert.Null(MediaProgress.At(Media(playing: true, 10, durationSeconds), Updated.AddSeconds(1)));
    }

    [Fact]
    public void The_position_never_passes_the_end()
    {
        var at = MediaProgress.At(Media(playing: true, 200, 220), Updated.AddSeconds(60));

        Assert.NotNull(at);
        Assert.Equal(TimeSpan.FromSeconds(220), at!.Value.Position);
        Assert.Equal(1.0, at.Value.Fraction, 6);
    }

    [Fact]
    public void A_clock_behind_the_update_time_adds_nothing()
    {
        Assert.Equal(60, SecondsAt(Media(playing: true, 60, 220), -30), 6);
    }

    [Fact]
    public void A_position_before_the_start_is_shown_as_the_start()
    {
        var at = MediaProgress.At(Media(playing: false, -3, 220), Updated);

        Assert.NotNull(at);
        Assert.Equal(TimeSpan.Zero, at!.Value.Position);
        Assert.Equal(0.0, at.Value.Fraction, 6);
    }

    [Theory]
    [InlineData(2.0, 108)]
    [InlineData(0.5, 72)]
    [InlineData(0.0, 60)]
    [InlineData(double.NaN, 84)]
    [InlineData(double.PositiveInfinity, 84)]
    [InlineData(-1.0, 84)]
    [InlineData(100.0, 444)]
    public void The_playback_rate_scales_the_elapsed_time(double rate, double expectedSeconds)
    {
        // 24초 뒤. 믿을 수 없는 속도는 1로 보고, 너무 큰 속도는 16으로 본다.
        Assert.Equal(expectedSeconds, SecondsAt(Media(playing: true, 60, 3600, rate), 24), 6);
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(-5, "0:00")]
    [InlineData(59.9, "0:59")]
    [InlineData(84, "1:24")]
    [InlineData(600, "10:00")]
    [InlineData(3599, "59:59")]
    [InlineData(3723, "1:02:03")]
    public void Times_are_written_as_minutes_and_seconds(double seconds, string expected)
    {
        Assert.Equal(expected, MediaProgress.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Media_without_a_timeline_or_artwork_is_the_short_form()
    {
        var media = new MediaInfo("곡", "가수", true);

        Assert.Null(media.Timeline);
        Assert.Null(media.Artwork);
        Assert.Equal(new MediaInfo("", "", false, null, null), MediaInfo.None);
    }

    [Fact]
    public void Media_with_the_same_artwork_array_is_equal()
    {
        var artwork = new byte[] { 1, 2, 3 };
        var timeline = new MediaTimeline(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), Updated, 1);

        Assert.Equal(new MediaInfo("곡", "가수", true, timeline, artwork), new MediaInfo("곡", "가수", true, timeline, artwork));
    }
}
