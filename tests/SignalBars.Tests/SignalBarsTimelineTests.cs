using SignalBars;

namespace SignalBars.Tests;

public sealed class SignalBarsTimelineTests
{
    private const int SampleRate = 8_000;

    [Fact]
    public void SilenceProducesFiniteNearZeroBars()
    {
        var timeline = SignalBarsTimeline.Analyze(new float[SampleRate], SampleRate);
        var bars = timeline.GetBars(TimeSpan.FromSeconds(0.5), 16);

        Assert.All(bars, value =>
        {
            Assert.True(float.IsFinite(value));
            Assert.InRange(value, 0f, 0.001f);
        });
    }

    [Fact]
    public void LouderConstantInputProducesGreaterActivity()
    {
        var quiet = SignalBarsTimeline.Analyze(Constant(0.005f), SampleRate);
        var loud = SignalBarsTimeline.Analyze(Constant(0.1f), SampleRate);

        Assert.True(loud.GetBars(TimeSpan.Zero, 1)[0] > quiet.GetBars(TimeSpan.Zero, 1)[0]);
    }

    [Fact]
    public void SpeechLikeRegionsRiseAndReleaseDirectionally()
    {
        var samples = new float[SampleRate];
        Fill(samples, 0, 1_600, 0.001f);
        Fill(samples, 1_600, 4_000, 0.1f);
        Fill(samples, 4_000, samples.Length, 0.001f);
        var timeline = SignalBarsTimeline.Analyze(samples, SampleRate);

        var beforeSpeech = timeline.GetBars(TimeSpan.FromSeconds(0.15), 1)[0];
        var duringSpeech = timeline.GetBars(TimeSpan.FromSeconds(0.35), 1)[0];
        var earlyRelease = timeline.GetBars(TimeSpan.FromSeconds(0.55), 1)[0];
        var lateRelease = timeline.GetBars(TimeSpan.FromSeconds(0.95), 1)[0];

        Assert.True(duringSpeech > beforeSpeech);
        Assert.True(earlyRelease > lateRelease);
        Assert.True(earlyRelease < duringSpeech);
    }

    [Fact]
    public void ShortTransientDoesNotKeepLaterFramesAtFullActivity()
    {
        var samples = new float[SampleRate];
        Fill(samples, 3_200, 3_280, 1f);
        var timeline = SignalBarsTimeline.Analyze(samples, SampleRate);

        var later = timeline.GetBars(TimeSpan.FromSeconds(0.8), 1)[0];
        Assert.InRange(later, 0f, 0.25f);
    }

    [Fact]
    public void IdenticalInputsProduceIdenticalResults()
    {
        var samples = Constant(0.04f);
        var first = SignalBarsTimeline.Analyze(samples, SampleRate);
        var second = SignalBarsTimeline.Analyze(samples, SampleRate);

        Assert.Equal(first.Duration, second.Duration);
        Assert.Equal(first.GetBars(TimeSpan.FromSeconds(0.25), 24), second.GetBars(TimeSpan.FromSeconds(0.25), 24));
    }

    [Fact]
    public void TimestampBoundariesAreValidAndOutsideIsRejected()
    {
        var timeline = SignalBarsTimeline.Analyze(Constant(0.02f), SampleRate);

        var atStart = timeline.GetBars(TimeSpan.Zero, 4);
        var interior = timeline.GetBars(TimeSpan.FromSeconds(0.25), 4);
        var atEnd = timeline.GetBars(timeline.Duration, 4);

        Assert.Equal(4, atStart.Length);
        Assert.Equal(4, interior.Length);
        Assert.Equal(4, atEnd.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetBars(TimeSpan.FromTicks(-1), 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetBars(timeline.Duration + TimeSpan.FromTicks(1), 4));
    }

    [Fact]
    public void InvalidAnalysisArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => SignalBarsTimeline.Analyze(Array.Empty<float>(), SampleRate));
        Assert.Throws<ArgumentException>(() => SignalBarsTimeline.Analyze(new[] { float.NaN }, SampleRate));
        Assert.Throws<ArgumentException>(() => SignalBarsTimeline.Analyze(new[] { float.PositiveInfinity }, SampleRate));
        Assert.Throws<ArgumentException>(() => SignalBarsTimeline.Analyze(new[] { 1.01f }, SampleRate));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalBarsTimeline.Analyze(new[] { 0f }, 7_999));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalBarsTimeline.Analyze(new[] { 0f }, 192_001));
    }

    [Fact]
    public void BarCountIsRespectedAndValuesAreNormalized()
    {
        var timeline = SignalBarsTimeline.Analyze(Constant(0.05f), SampleRate);

        for (var count = 1; count <= 64; count++)
        {
            var bars = timeline.GetBars(TimeSpan.FromSeconds(0.2), count);
            Assert.Equal(count, bars.Length);
            Assert.All(bars, value => Assert.InRange(value, 0f, 1f));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetBars(TimeSpan.Zero, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetBars(TimeSpan.Zero, 65));
    }

    private static float[] Constant(float value)
    {
        var samples = new float[SampleRate];
        Array.Fill(samples, value);
        return samples;
    }

    private static void Fill(float[] samples, int start, int end, float value)
    {
        for (var i = start; i < end; i++)
        {
            samples[i] = value;
        }
    }
}
