using Xunit;

namespace MoreOSTsMusicSlider.Tests;

public class VolumeControlTests
{
    [Theory]
    [InlineData(1f, 100f, 1f, 1f)]
    [InlineData(0.6f, 40f, 0.1f, 0.024f)]
    [InlineData(0.6f, 100f, 0f, 0f)]
    [InlineData(0f, 100f, 1f, 0f)]
    [InlineData(1f, 0f, 1f, 0f)]
    [InlineData(float.NaN, 100f, 1f, 0f)]
    public void MixesTheTrackAndModWithTheCombinedGameVolume(float track, float mod, float game, float expected)
    {
        float output = -1f;
        var volume = new VolumeControl(() => game, value => output = value, 1f);
        volume.SetLevel(track, mod);
        Assert.Equal(0f, output);
        volume.Refresh(0.08f);
        Assert.Equal(expected, output, 6);
    }

    [Fact]
    public void RetargetsFromTheCurrentLevelAndMutesImmediately()
    {
        float output = -1f;
        float game = 1f;
        var volume = new VolumeControl(() => game, value => output = value, 1f);
        volume.SetLevel(1f, 100f);
        volume.Refresh(0.04f);
        Assert.Equal(0.5f, output);

        volume.SetLevel(1f, 20f);
        volume.Refresh(0.04f);
        Assert.Equal(0.35f, output, 6);
        game = 0f;
        volume.Refresh(0f, true);
        Assert.Equal(0f, output);
        volume.Refresh(1f);
        Assert.Equal(0f, output);

        game = 1f;
        volume.Refresh(0f, true);
        volume.Refresh(0.08f);
        Assert.Equal(0.2f, output);
        volume.SetLevel(1f, 0f);
        Assert.Equal(0f, output);
    }

    [Fact]
    public void PollsFourTimesPerSecondWhileIdleAndCatchesExternalChanges()
    {
        int reads = 0;
        var writes = new List<float>();
        float game = 1f;
        var volume = new VolumeControl(() => { reads++; return game; }, writes.Add, 1f);
        volume.SetLevel(1f, 100f);
        volume.Refresh(0.08f);
        int afterStartup = writes.Count;
        for (int i = 0; i < 120; i++)
            volume.Refresh(1f / 60f);

        Assert.InRange(reads, 8, 9);
        Assert.Equal(afterStartup, writes.Count);
        game = 0f;
        volume.Refresh(0.25f);
        Assert.Equal(0f, writes.Last());
    }

    [Fact]
    public void DisablingNormalizationRestoresTheCurrentMixGradually()
    {
        float output = 0f;
        var volume = new VolumeControl(() => 0.5f, value => output = value, 0.5f);
        volume.SetLevel(0.6f, 40f);
        volume.Refresh(0.1f);
        Assert.Equal(0.06f, output, 6);

        volume.Refresh(0f, normalization: 1f);
        volume.Refresh(0.4f);
        Assert.Equal(0.09f, output, 6);
        volume.Refresh(0.4f);
        Assert.Equal(0.12f, output, 6);
    }

    [Fact]
    public void TogglingNormalizationWhileMutedOnlyAffectsTheNextUnmute()
    {
        float output = 0f;
        float game = 0f;
        var volume = new VolumeControl(() => game, value => output = value, 1f);
        volume.SetLevel(1f, 100f);
        volume.Refresh(1f, normalization: 0.25f);
        Assert.Equal(0f, output);

        game = 1f;
        volume.Refresh(0.08f, true);
        Assert.Equal(0.25f, output);
    }

    [Fact]
    public void AppliesNormalizationGraduallyAndKeepsItWhenSlidersChange()
    {
        float output = 0f;
        var volume = new VolumeControl(() => 1f, value => output = value, 1f);
        volume.SetLevel(1f, 100f);
        volume.Refresh(0.1f);
        volume.Refresh(0.4f, normalization: 0.5f);
        Assert.Equal(0.75f, output);
        volume.Refresh(0.4f);
        Assert.Equal(0.5f, output);
        volume.SetLevel(1f, 50f);
        volume.Refresh(0.08f);
        Assert.Equal(0.25f, output);
    }
}
