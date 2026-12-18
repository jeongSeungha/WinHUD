using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class MediaRulesTests
{
    private static readonly DateTimeOffset Updated = new(2026, 12, 17, 3, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Cover = { 1, 2, 3 };
    private static readonly byte[] OtherCover = { 4, 5, 6 };

    private int _reads;

    private Func<Task<ArtworkRead>> Reads(ArtworkRead result) => () =>
    {
        _reads++;
        return Task.FromResult(result);
    };

    [Fact]
    public async Task The_artwork_of_a_track_is_read_once()
    {
        var cache = new ArtworkCache();

        var first = await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover)));
        var second = await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, OtherCover)));

        Assert.Same(Cover, first);
        Assert.Same(Cover, second);
        Assert.Equal(1, _reads);
    }

    [Theory]
    [InlineData("다른 곡", "가수")]
    [InlineData("곡", "다른 가수")]
    public async Task Another_track_is_read_again(string title, string artist)
    {
        var cache = new ArtworkCache();
        await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover)));

        var artwork = await cache.GetAsync(title, artist, Reads(new ArtworkRead(true, OtherCover)));

        Assert.Same(OtherCover, artwork);
        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task Another_track_without_artwork_does_not_keep_the_old_one()
    {
        var cache = new ArtworkCache();
        await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover)));

        Assert.Null(await cache.GetAsync("다른 곡", "가수", Reads(ArtworkRead.Unusable)));
    }

    [Fact]
    public async Task Artwork_the_player_has_not_offered_yet_is_looked_for_again()
    {
        // 재생하는 프로그램은 제목을 먼저 알리고 그림을 조금 뒤에 내놓기도 한다.
        var cache = new ArtworkCache();

        Assert.Null(await cache.GetAsync("곡", "가수", Reads(ArtworkRead.NotOffered)));
        Assert.Same(Cover, await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover))));
        Assert.Same(Cover, await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, OtherCover))));
        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task Artwork_that_could_not_be_used_is_not_read_again_for_the_same_track()
    {
        var cache = new ArtworkCache();

        Assert.Null(await cache.GetAsync("곡", "가수", Reads(ArtworkRead.Unusable)));
        Assert.Null(await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover))));
        Assert.Equal(1, _reads);
    }

    [Fact]
    public async Task After_the_media_is_gone_the_same_track_is_read_again()
    {
        var cache = new ArtworkCache();
        await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover)));

        cache.Forget();
        var artwork = await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, OtherCover)));

        Assert.Same(OtherCover, artwork);
        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task A_failed_read_leaves_the_track_to_be_read_again()
    {
        var cache = new ArtworkCache();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => cache.GetAsync("곡", "가수", () => Task.FromException<ArtworkRead>(new OperationCanceledException())));
        var artwork = await cache.GetAsync("곡", "가수", Reads(new ArtworkRead(true, Cover)));

        Assert.Same(Cover, artwork);
    }

    [Fact]
    public async Task Artwork_over_the_limit_or_empty_is_dropped()
    {
        var cache = new ArtworkCache();

        Assert.Null(await cache.GetAsync("큰 그림", "가수", Reads(new ArtworkRead(true, new byte[ArtworkCache.MaxBytes + 1]))));
        Assert.Null(await cache.GetAsync("빈 그림", "가수", Reads(new ArtworkRead(true, Array.Empty<byte>()))));

        var largest = new byte[ArtworkCache.MaxBytes];
        Assert.Same(largest, await cache.GetAsync("꼭 맞는 그림", "가수", Reads(new ArtworkRead(true, largest))));
    }

    [Theory]
    [InlineData(0UL, false)]
    [InlineData(1UL, true)]
    [InlineData(2097152UL, true)]
    [InlineData(2097153UL, false)]
    [InlineData(ulong.MaxValue, false)]
    public void Only_a_stream_within_two_megabytes_is_read(ulong size, bool expected)
    {
        Assert.Equal(2 * 1024 * 1024, ArtworkCache.MaxBytes);
        Assert.Equal(expected, ArtworkCache.Fits(size));
    }

    [Fact]
    public void A_timeline_is_measured_from_the_start_of_the_track()
    {
        var timeline = MediaTimelines.From(
            TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(230), TimeSpan.FromSeconds(70), Updated, 1.5);

        Assert.Equal(new MediaTimeline(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(220), Updated, 1.5), timeline);
    }

    [Fact]
    public void A_missing_playback_rate_is_normal_speed()
    {
        var timeline = MediaTimelines.From(TimeSpan.Zero, TimeSpan.FromSeconds(220), TimeSpan.FromSeconds(60), Updated, null);

        Assert.Equal(1.0, timeline!.Rate);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, 30)]
    [InlineData(30, 10)]
    [InlineData(-5, 100)]
    public void Without_a_length_there_is_no_timeline(double startSeconds, double endSeconds)
    {
        Assert.Null(MediaTimelines.From(
            TimeSpan.FromSeconds(startSeconds), TimeSpan.FromSeconds(endSeconds), TimeSpan.Zero, Updated, 1));
    }

    [Fact]
    public void A_timeline_that_was_never_reported_is_not_used()
    {
        // 프로그램이 위치를 알린 적이 없으면 시각이 1601년으로 온다.
        var never = new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Null(MediaTimelines.From(TimeSpan.Zero, TimeSpan.FromSeconds(220), TimeSpan.FromSeconds(60), never, 1));
    }

    [Fact]
    public void A_position_outside_the_track_is_pulled_inside()
    {
        var length = TimeSpan.FromSeconds(220);

        Assert.Equal(TimeSpan.Zero, MediaTimelines.From(TimeSpan.Zero, length, TimeSpan.MinValue, Updated, 1)!.Position);
        Assert.Equal(length, MediaTimelines.From(TimeSpan.Zero, length, TimeSpan.MaxValue, Updated, 1)!.Position);
    }

    [Fact]
    public void An_absurd_length_is_not_a_timeline()
    {
        Assert.Null(MediaTimelines.From(TimeSpan.Zero, TimeSpan.MaxValue, TimeSpan.Zero, Updated, 1));
        Assert.NotNull(MediaTimelines.From(TimeSpan.Zero, MediaTimelines.MaxLength, TimeSpan.Zero, Updated, 1));
    }
}
