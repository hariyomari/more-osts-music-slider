using Xunit;

namespace MoreOSTsMusicSlider.Tests;

public class LoudnessTests
{
    private static float Measure(params float[] levels)
    {
        int block = 0;
        return Loudness.Measure((samples, offset, count) =>
        {
            if (block == levels.Length)
                return 0;
            Array.Fill(samples, levels[block++], offset, count);
            return count;
        }, 8000, 2, CancellationToken.None);
    }

    [Fact]
    public void BringsLouderTracksToTheSameLevel()
    {
        float first = 0.25f * Measure(0.25f);
        float second = 0.8f * Measure(0.8f);
        Assert.Equal(0.125893f, first, 6);
        Assert.Equal(first, second, 6);
    }

    [Fact]
    public void IgnoresSilenceAndQuietIntros()
    {
        Assert.Equal(Measure(0.5f), Measure(0f, 0.001f, 0.02f, 0.5f, 0f), 6);
    }

    [Fact]
    public void NeverBoostsQuietOrEmptyTracks()
    {
        Assert.Equal(1f, Measure(0.08f));
        Assert.Equal(1f, Measure(0f));
        Assert.Equal(1f, Measure());
    }

    [Fact]
    public void StopsReadingWhenTheSongChanges()
    {
        using var cancel = new CancellationTokenSource();
        int reads = 0;
        Loudness.Measure((samples, offset, count) =>
        {
            reads++;
            cancel.Cancel();
            return count;
        }, 44100, 2, cancel.Token);
        Assert.Equal(1, reads);
    }
}
