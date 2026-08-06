using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using SignalBars;
using SkiaSharp;

namespace SignalBars.Sample;

internal static class Program
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int FramesPerSecond = 30;
    private const int DecodeSampleRate = 48_000;
    private const double MaximumDurationSeconds = 8;

    private static readonly Preset[] Presets =
    [
        new("Bars10", "bars10.mp4", 10, 44, 24, 0.06f, 22, new SKColor(92, 190, 214), 0.04f, false),
        new("Bars11", "bars11.mp4", 11, 44, 24, 0.06f, 22, new SKColor(92, 190, 214), 0.04f, false),
        new("Bars12", "bars12.mp4", 12, 44, 24, 0.06f, 22, new SKColor(92, 190, 214), 0.04f, false),
        new("Bars10Centered", "bars10-centered.mp4", 10, 44, 24, 0.06f, 22, new SKColor(92, 190, 214), 0.04f, true)
    ];

    private static int Main()
    {
        try
        {
            Run();
            return 0;
        }
        catch (SampleException exception)
        {
            Console.Error.WriteLine($"SignalBars.Sample error: {exception.Message}");
            return 2;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"SignalBars.Sample unexpected error: {exception.Message}");
            return 1;
        }
    }

    private static void Run()
    {
        var inputPath = Path.GetFullPath(Path.Combine("samples", "SignalBars.Sample", "data", "voice", "audio.mp3"));
        var outputDirectory = Path.GetFullPath("artifacts");
        if (!File.Exists(inputPath))
        {
            throw new SampleException($"Bundled voice input does not exist: {inputPath}");
        }

        const string ffmpeg = "ffmpeg";
        var version = RunProcess(ffmpeg, ["-version"], "FFmpeg availability check");
        Console.WriteLine(version.StandardOutput.Split('\n')[0].Trim());
        Directory.CreateDirectory(outputDirectory);

        var temporaryRoot = Path.Combine(Path.GetTempPath(), $"SignalBars-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);
        var pcmPath = Path.Combine(temporaryRoot, "decoded.f32le.pcm");

        try
        {
            RunProcess(
                ffmpeg,
                ["-hide_banner", "-loglevel", "error", "-y", "-i", inputPath, "-map", "0:a:0", "-vn", "-ac", "1", "-ar", DecodeSampleRate.ToString(CultureInfo.InvariantCulture), "-f", "f32le", pcmPath],
                "FFmpeg PCM decode");

            var timeline = SignalBarsTimeline.Analyze(ReadPcm(pcmPath), DecodeSampleRate);
            var durationSeconds = Math.Min(timeline.Duration.TotalSeconds, MaximumDurationSeconds);
            if (durationSeconds <= 0)
            {
                throw new SampleException("Decoded audio is empty.");
            }

            Console.WriteLine($"Input: {inputPath}");
            Console.WriteLine($"Input duration: {timeline.Duration.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds");
            Console.WriteLine($"Rendered duration: {durationSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds");
            foreach (var preset in Presets)
            {
                var outputPath = Path.Combine(outputDirectory, preset.OutputName);
                RenderPreset(ffmpeg, inputPath, outputPath, timeline, preset, durationSeconds, temporaryRoot);
                Console.WriteLine($"Created: {outputPath}");
            }
        }
        finally
        {
            TryDeleteDirectory(temporaryRoot);
        }
    }

    private static void RenderPreset(string ffmpeg, string inputPath, string outputPath, SignalBarsTimeline timeline, Preset preset, double durationSeconds, string temporaryRoot)
    {
        var framesDirectory = Path.Combine(temporaryRoot, preset.Name);
        Directory.CreateDirectory(framesDirectory);
        var frameCount = Math.Max(1, (int)Math.Ceiling(durationSeconds * FramesPerSecond));

        for (var frame = 0; frame < frameCount; frame++)
        {
            var timestamp = TimeSpan.FromSeconds(Math.Min(frame / (double)FramesPerSecond, timeline.Duration.TotalSeconds));
            RenderFrame(Path.Combine(framesDirectory, $"{frame:000000}.png"), timeline.GetBars(timestamp, preset.BarCount), preset);
        }

        var arguments = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-framerate", FramesPerSecond.ToString(CultureInfo.InvariantCulture),
            "-i", Path.Combine(framesDirectory, "%06d.png"),
            "-i", inputPath,
            "-t", durationSeconds.ToString("0.###", CultureInfo.InvariantCulture),
            "-map", "0:v:0", "-map", "1:a:0",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest",
            outputPath
        };
        RunProcess(ffmpeg, arguments, $"FFmpeg encode for {preset.Name}");
    }

    private static void RenderFrame(string path, float[] bars, Preset preset)
    {
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(16, 20, 28));
        using var paint = new SKPaint { IsAntialias = true, Color = preset.Color, Style = SKPaintStyle.Fill };

        var totalWidth = (preset.BarWidth * preset.BarCount) + (preset.Spacing * (preset.BarCount - 1));
        var left = (Width - totalWidth) / 2f;
        var baseline = Height - 100f;
        var maximumHeight = Height - 190f;
        var minimumHeight = maximumHeight * preset.MinimumHeight;

        for (var i = 0; i < bars.Length; i++)
        {
            var activity = bars[i];
            if (activity <= 0.001f)
            {
                continue;
            }

            var asymmetry = 1 + (preset.Asymmetry * MathF.Sin((i + 1) * 2.3999631f));
            var barHeight = Math.Clamp(minimumHeight + (activity * (maximumHeight - minimumHeight)), 0, maximumHeight) * asymmetry;
            barHeight = Math.Clamp(barHeight, 0, maximumHeight);
            var x = left + (i * (preset.BarWidth + preset.Spacing));
            var top = preset.Centered ? (Height / 2f) - (barHeight / 2f) : baseline - barHeight;
            var bottom = preset.Centered ? (Height / 2f) + (barHeight / 2f) : baseline;
            top = Math.Clamp(top, 80f, Height - 80f);
            bottom = Math.Clamp(bottom, 80f, Height - 80f);
            var rect = new SKRect(x, top, x + preset.BarWidth, bottom);
            var radius = Math.Min(preset.CornerRadius, preset.BarWidth / 2f);
            canvas.DrawRoundRect(rect, radius, radius, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100) ?? throw new SampleException("SkiaSharp could not encode a PNG frame.");
        using var stream = File.Create(path);
        data.SaveTo(stream);
    }

    private static float[] ReadPcm(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length == 0 || stream.Length % sizeof(float) != 0)
        {
            throw new SampleException("FFmpeg produced an empty or invalid f32le PCM file.");
        }

        var samples = new float[checked((int)(stream.Length / sizeof(float)))];
        using var reader = new BinaryReader(stream);
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = reader.ReadSingle();
        }

        return samples;
    }

    private static ProcessResult RunProcess(string executable, IReadOnlyList<string> arguments, string operation)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Process could not be started.");
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            var result = new ProcessResult(process.ExitCode, stdout, stderr);
            if (result.ExitCode != 0)
            {
                throw new SampleException($"{operation} failed. Executable: {executable}; arguments: {FormatArguments(arguments)}; exit code: {result.ExitCode}; stderr: {result.StandardError.Trim()}");
            }

            return result;
        }
        catch (Win32Exception exception)
        {
            throw new SampleException($"{operation} could not start. Executable: {executable}; arguments: {FormatArguments(arguments)}; error: {exception.Message}");
        }
    }

    private static string FormatArguments(IEnumerable<string> arguments) => string.Join(" ", arguments.Select(argument => argument.Contains(' ') ? $"\"{argument}\"" : argument));

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Temporary cleanup must not hide the processing result.
        }
    }

    private sealed record Preset(string Name, string OutputName, int BarCount, float BarWidth, float Spacing, float MinimumHeight, float CornerRadius, SKColor Color, float Asymmetry, bool Centered);

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

    private sealed class SampleException(string message) : Exception(message);
}
