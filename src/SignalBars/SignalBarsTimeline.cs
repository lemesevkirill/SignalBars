using System.Runtime.CompilerServices;

namespace SignalBars;

/// <summary>
/// A deterministic, time-indexed representation of mono audio activity.
/// The provisional bar values represent nearby samples of one temporal activity trace, not frequency bands.
/// </summary>
public sealed class SignalBarsTimeline
{
    private const double FrameDurationSeconds = 0.040;
    private const double HopDurationSeconds = 0.020;
    private const double SilenceFloorDb = -55.0;
    private const double MinimumNormalizationRangeDb = 12.0;
    private const double MaximumNormalizationDb = -6.0;
    private const double RmsFloor = 1e-6;
    private const double AttackSeconds = 0.060;
    private const double ReleaseSeconds = 0.180;
    private const double BarWindowSeconds = 0.160;
    private const int MinimumSampleRate = 8_000;
    private const int MaximumSampleRate = 192_000;
    private const int MaximumBarCount = 64;

    private readonly double[] _activity;
    private readonly int _sampleRate;
    private readonly int _hopSamples;

    private SignalBarsTimeline(double[] activity, int sampleRate, int hopSamples, TimeSpan duration)
    {
        _activity = activity;
        _sampleRate = sampleRate;
        _hopSamples = hopSamples;
        Duration = duration;
    }

    /// <summary>Gets the duration represented by this timeline.</summary>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Analyzes mono floating-point PCM into a deterministic activity timeline.
    /// </summary>
    /// <param name="monoPcm">Finite PCM samples in the inclusive range [-1, 1].</param>
    /// <param name="sampleRate">The PCM sample rate, from 8,000 through 192,000 Hz.</param>
    public static SignalBarsTimeline Analyze(ReadOnlySpan<float> monoPcm, int sampleRate)
    {
        if (monoPcm.IsEmpty)
        {
            throw new ArgumentException("PCM input must not be empty.", nameof(monoPcm));
        }

        if (sampleRate is < MinimumSampleRate or > MaximumSampleRate)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "Sample rate must be between 8,000 and 192,000 Hz.");
        }

        for (var i = 0; i < monoPcm.Length; i++)
        {
            var sample = monoPcm[i];
            if (!float.IsFinite(sample) || sample is < -1f or > 1f)
            {
                throw new ArgumentException("PCM samples must be finite and within [-1, 1].", nameof(monoPcm));
            }
        }

        var frameSamples = Math.Max(1, (int)Math.Round(sampleRate * FrameDurationSeconds, MidpointRounding.AwayFromZero));
        var hopSamples = Math.Max(1, (int)Math.Round(sampleRate * HopDurationSeconds, MidpointRounding.AwayFromZero));
        var frameCount = monoPcm.Length <= frameSamples
            ? 1
            : 1 + (int)Math.Ceiling((monoPcm.Length - frameSamples) / (double)hopSamples);
        var dbValues = new double[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var start = frame * hopSamples;
            var count = Math.Min(frameSamples, Math.Max(0, monoPcm.Length - start));
            double sumSquares = 0;
            for (var i = 0; i < count; i++)
            {
                var sample = monoPcm[start + i];
                sumSquares += (double)sample * sample;
            }

            var rms = count == 0 ? 0 : Math.Sqrt(sumSquares / frameSamples);
            dbValues[frame] = 20 * Math.Log10(Math.Max(rms, RmsFloor));
        }

        var sortedDb = (double[])dbValues.Clone();
        Array.Sort(sortedDb);
        var percentileIndex = Math.Clamp((int)Math.Ceiling(sortedDb.Length * 0.95) - 1, 0, sortedDb.Length - 1);
        var upperDb = Math.Clamp(sortedDb[percentileIndex], SilenceFloorDb + MinimumNormalizationRangeDb, MaximumNormalizationDb);
        var normalizationRange = upperDb - SilenceFloorDb;
        var normalized = new double[frameCount];
        for (var i = 0; i < frameCount; i++)
        {
            normalized[i] = Math.Clamp((dbValues[i] - SilenceFloorDb) / normalizationRange, 0, 1);
        }

        var activity = new double[frameCount];
        activity[0] = normalized[0];
        var hopSeconds = hopSamples / (double)sampleRate;
        var attackCoefficient = 1 - Math.Exp(-hopSeconds / AttackSeconds);
        var releaseCoefficient = 1 - Math.Exp(-hopSeconds / ReleaseSeconds);
        for (var i = 1; i < frameCount; i++)
        {
            var coefficient = normalized[i] >= activity[i - 1] ? attackCoefficient : releaseCoefficient;
            activity[i] = activity[i - 1] + coefficient * (normalized[i] - activity[i - 1]);
        }

        return new SignalBarsTimeline(
            activity,
            sampleRate,
            hopSamples,
            TimeSpan.FromSeconds(monoPcm.Length / (double)sampleRate));
    }

    /// <summary>
    /// Returns normalized bars derived from nearby temporal samples of the activity trace.
    /// </summary>
    public float[] GetBars(TimeSpan timestamp, int barCount)
    {
        if (timestamp < TimeSpan.Zero || timestamp > Duration)
        {
            throw new ArgumentOutOfRangeException(nameof(timestamp), timestamp, "Timestamp must be within the timeline duration.");
        }

        if (barCount is < 1 or > MaximumBarCount)
        {
            throw new ArgumentOutOfRangeException(nameof(barCount), barCount, "Bar count must be between 1 and 64.");
        }

        var bars = new float[barCount];
        var timestampSeconds = timestamp.TotalSeconds;
        for (var i = 0; i < barCount; i++)
        {
            var position = barCount == 1 ? 0.5 : i / (double)(barCount - 1);
            var offsetSeconds = (position - 0.5) * BarWindowSeconds;
            var value = GetActivityAt(timestampSeconds + offsetSeconds);
            var centerWeight = 0.88 + 0.12 * (1 - Math.Abs(2 * position - 1));
            bars[i] = (float)Math.Clamp(value * centerWeight, 0, 1);
        }

        return bars;
    }

    private double GetActivityAt(double seconds)
    {
        if (seconds <= 0)
        {
            return _activity[0];
        }

        if (seconds >= Duration.TotalSeconds)
        {
            return _activity[^1];
        }

        var framePosition = seconds * _sampleRate / _hopSamples;
        var lower = Math.Clamp((int)Math.Floor(framePosition), 0, _activity.Length - 1);
        var upper = Math.Min(lower + 1, _activity.Length - 1);
        var fraction = framePosition - lower;
        return _activity[lower] + (fraction * (_activity[upper] - _activity[lower]));
    }
}
