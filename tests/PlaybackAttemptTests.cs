using Xunit;

namespace MoreOSTsMusicSlider.Tests;

public class PlaybackAttemptTests
{
    private static IEnumerator<int> Play(bool throws = false)
    {
        yield return 1;
        if (throws)
            throw new FileNotFoundException();
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(false, false, 0)]
    public void OnlyRecoversAfterAFailedPlaybackAttempt(bool throws, bool clearedSong, int expected)
    {
        int recoveries = 0;
        using var attempt = PlaybackAttempt.Run(Play(throws), () => true, () => !clearedSong, error =>
        {
            Assert.Equal(throws, error is FileNotFoundException);
            recoveries++;
        });
        Assert.True(attempt.MoveNext());
        Assert.Equal(1, attempt.Current);
        Assert.Equal(0, recoveries);
        Assert.False(attempt.MoveNext());
        Assert.Equal(expected, recoveries);
    }

    [Fact]
    public void ReplacingTheRequestWithSilenceDoesNotStartVanillaMusic()
    {
        bool current = true;
        bool recovered = false;
        using var attempt = PlaybackAttempt.Run(Play(), () => current, () => false, _ => recovered = true);
        Assert.True(attempt.MoveNext());
        current = false;
        Assert.False(attempt.MoveNext());
        Assert.False(recovered);
    }

    [Fact]
    public void CancellingDuringAFadeDoesNotStartVanillaMusic()
    {
        bool recovered = false;
        var attempt = PlaybackAttempt.Run(Play(), () => true, () => false, _ => recovered = true);
        Assert.True(attempt.MoveNext());
        attempt.Dispose();
        Assert.False(recovered);
    }
}
