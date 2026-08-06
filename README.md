# SignalBars

SignalBars is a small reusable .NET library for deterministic, bar-based audio activity visualization for offline video generation.

## Current status

The first visual spike is implemented. The core analyzes mono floating-point PCM and returns provisional normalized temporal activity bars. The sample automatically decodes the bundled voice artifact with FFmpeg, renders three fixed SkiaSharp variants, and encodes comparison MP4 files. The public API is provisional and the visual mapping is a spike hypothesis, not frequency analysis.

## Responsibility boundary

The `SignalBars` core accepts PCM and a sample rate, performs deterministic speech-oriented activity analysis, and returns normalized bars for a timestamp. It does not read files, run FFmpeg, draw graphics, play or record audio, handle subtitles/artwork, or own output artifacts.

Bars represent nearby temporal samples of one scalar activity trace. They are not frequency bands.

## Provisional API

```csharp
var timeline = SignalBarsTimeline.Analyze(monoPcm, sampleRate);
float[] bars = timeline.GetBars(timestamp, barCount);
```

The API validates finite PCM samples in `[-1, 1]`, sample rates from 8,000 through 192,000 Hz, timestamps within the analyzed duration, and bar counts from 1 through 64. This API may change after real consumer integration.

## Layout

- `src/SignalBars/` — core class library
- `tests/SignalBars.Tests/` — deterministic synthetic PCM tests
- `samples/SignalBars.Sample/` — bundled voice demo with FFmpeg and SkiaSharp
- `samples/SignalBars.Sample/data/voice/` — demo audio and related voice artifacts
- `docs/iterations/` — implementation records

## Build

```text
dotnet restore
dotnet build --configuration Release
```

## Test

```text
dotnet test --configuration Release
```

Tests use generated synthetic PCM and do not depend on the demo audio or FFmpeg.

## Pack

```text
dotnet pack src/SignalBars/SignalBars.csproj --configuration Release
```

The local prerelease package is `SignalBars` version `0.1.0-alpha.2`. It contains only the core assembly.

## Run the visual sample

The sample requires FFmpeg on `PATH` and uses the bundled `samples/SignalBars.Sample/data/voice/audio.mp3`. No command-line arguments are required.

```text
dotnet run --project samples/SignalBars.Sample --configuration Release
```

The sample renders the first eight seconds at 1280x720 and 30 fps, producing:

- `artifacts/bars10.mp4`
- `artifacts/bars11.mp4`
- `artifacts/bars12.mp4`
- `artifacts/bars10-centered.mp4`

The three bottom-anchored variants use 10, 11, and 12 wide capsule bars with nearly identical visual parameters. `bars10-centered.mp4` is an additional 10-bar centered-growth comparison. Generated artifacts should not be committed.
