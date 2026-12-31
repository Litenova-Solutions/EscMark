using System.Diagnostics;
using System.Globalization;

namespace EscMark.Tests.Fixtures;

internal sealed class VisualComparisonResult
{
    public required bool Matched { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    public required int DifferingPixels { get; init; }

    public required double DiffPercent { get; init; }

    public required int MaxChannelDelta { get; init; }

    public string? Message { get; init; }
}

internal static class VisualFrameRunner
{
    private const string DefaultVisualSize = "1440x900";
    private const string DefaultVisualFont = "DejaVu Sans Mono";
    private const string DefaultVisualFontSize = "12";

    public static VisualComparisonResult RenderAndCompare(
        string binaryPath,
        string scenarioName,
        string? targetFile,
        string[] extraArgs,
        int? channelToleranceOverride = null,
        double? percentToleranceOverride = null)
    {
        string tempPpm = Path.Combine(Path.GetTempPath(), $"escmark-vis-{scenarioName}-{Guid.NewGuid():N}.ppm");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = binaryPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.Environment["SDL_VIDEODRIVER"] = "dummy";

            if (!string.IsNullOrWhiteSpace(targetFile))
            {
                psi.ArgumentList.Add(targetFile);
            }
            psi.ArgumentList.Add("--no-settings");
            psi.ArgumentList.Add("--size");
            psi.ArgumentList.Add(DefaultVisualSize);
            psi.ArgumentList.Add("--font");
            psi.ArgumentList.Add(DefaultVisualFont);
            psi.ArgumentList.Add("--font-size");
            psi.ArgumentList.Add(DefaultVisualFontSize);
            for (int i = 0; i < extraArgs.Length; i++)
            {
                psi.ArgumentList.Add(extraArgs[i]);
            }

            psi.ArgumentList.Add("--dump-frame");
            psi.ArgumentList.Add(tempPpm);

            using Process? proc = Process.Start(psi);
            if (proc is null)
            {
                throw new InvalidOperationException($"Failed to launch '{binaryPath}'.");
            }

            string stderr = proc.StandardError.ReadToEnd();
            if (!proc.WaitForExit(30_000))
            {
                proc.Kill(entireProcessTree: true);
                throw new TimeoutException($"Timed out rendering visual scenario '{scenarioName}'.");
            }

            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"EscMark exited with code {proc.ExitCode} for visual scenario '{scenarioName}': {stderr}");
            }

            RgbImage actual = PngImageCodec.ReadPpm(tempPpm);
            AssertNotBlank(scenarioName, actual);

            string goldenPath = Path.Combine(RepoPaths.GoldensDirectory, $"{scenarioName}.png");
            bool updateGoldens = string.Equals(
                Environment.GetEnvironmentVariable("ESCMARK_UPDATE_GOLDENS"),
                "1",
                StringComparison.Ordinal);

            if (updateGoldens)
            {
                PngImageCodec.WritePng(goldenPath, actual);
                return new VisualComparisonResult
                {
                    Matched = true,
                    Width = actual.Width,
                    Height = actual.Height,
                    DifferingPixels = 0,
                    DiffPercent = 0,
                    MaxChannelDelta = 0,
                    Message = $"Updated golden PNG at {goldenPath}.",
                };
            }

            if (!File.Exists(goldenPath))
            {
                SaveFailureArtifact(scenarioName, actual, null, null);
                return new VisualComparisonResult
                {
                    Matched = false,
                    Width = actual.Width,
                    Height = actual.Height,
                    DifferingPixels = actual.Width * actual.Height,
                    DiffPercent = 100.0,
                    MaxChannelDelta = 255,
                    Message = $"Missing golden PNG '{goldenPath}'. Run with ESCMARK_UPDATE_GOLDENS=1 and inspect the generated image.",
                };
            }

            RgbImage expected = PngImageCodec.ReadPng(goldenPath);
            if (expected.Width != actual.Width || expected.Height != actual.Height)
            {
                SaveFailureArtifact(scenarioName, actual, expected, null);
                return new VisualComparisonResult
                {
                    Matched = false,
                    Width = actual.Width,
                    Height = actual.Height,
                    DifferingPixels = actual.Width * actual.Height,
                    DiffPercent = 100.0,
                    MaxChannelDelta = 255,
                    Message = $"Dimension mismatch for '{scenarioName}': expected {expected.Width}x{expected.Height}, got {actual.Width}x{actual.Height}.",
                };
            }

            int maxAllowedChannelDelta = channelToleranceOverride ?? ParseEnvInt("ESCMARK_VISUAL_CHANNEL_TOLERANCE", defaultValue: 0);
            double maxAllowedDiffPercent = percentToleranceOverride ?? ParseEnvDouble("ESCMARK_VISUAL_PERCENT_TOLERANCE", defaultValue: 0.0);

            int totalPixels = actual.Width * actual.Height;
            int differingPixels = 0;
            int maxChannelDelta = 0;
            byte[] diffRgb = new byte[actual.Rgb.Length];

            for (int i = 0; i < actual.Rgb.Length; i += 3)
            {
                int dr = Math.Abs(actual.Rgb[i] - expected.Rgb[i]);
                int dg = Math.Abs(actual.Rgb[i + 1] - expected.Rgb[i + 1]);
                int db = Math.Abs(actual.Rgb[i + 2] - expected.Rgb[i + 2]);
                int maxD = Math.Max(dr, Math.Max(dg, db));
                if (maxD > maxChannelDelta)
                {
                    maxChannelDelta = maxD;
                }

                if (maxD > maxAllowedChannelDelta)
                {
                    differingPixels++;
                    diffRgb[i] = 255;
                    diffRgb[i + 1] = (byte)Math.Min(255, maxD * 4);
                    diffRgb[i + 2] = 64;
                }
                else
                {
                    diffRgb[i] = (byte)(actual.Rgb[i] / 3);
                    diffRgb[i + 1] = (byte)(actual.Rgb[i + 1] / 3);
                    diffRgb[i + 2] = (byte)(actual.Rgb[i + 2] / 3);
                }
            }

            double diffPercent = totalPixels > 0 ? differingPixels * 100.0 / totalPixels : 0.0;
            bool matched = diffPercent <= maxAllowedDiffPercent;
            if (!matched)
            {
                SaveFailureArtifact(scenarioName, actual, expected, new RgbImage(actual.Width, actual.Height, diffRgb));
            }

            return new VisualComparisonResult
            {
                Matched = matched,
                Width = actual.Width,
                Height = actual.Height,
                DifferingPixels = differingPixels,
                DiffPercent = diffPercent,
                MaxChannelDelta = maxChannelDelta,
                Message = matched
                    ? null
                    : $"Visual mismatch on '{scenarioName}': {differingPixels}/{totalPixels} px ({diffPercent:F4}%), max channel delta={maxChannelDelta}. Artifacts written to '{RepoPaths.VisualArtifactsDirectory}'.",
            };
        }
        finally
        {
            if (File.Exists(tempPpm))
            {
                File.Delete(tempPpm);
            }
        }
    }

    private static void AssertNotBlank(string scenarioName, RgbImage image)
    {
        if (image.Width < 640 || image.Height < 420)
        {
            throw new InvalidOperationException($"Rendered image for '{scenarioName}' is unexpectedly small ({image.Width}x{image.Height}).");
        }

        byte r0 = image.Rgb[0];
        byte g0 = image.Rgb[1];
        byte b0 = image.Rgb[2];
        for (int i = 3; i < image.Rgb.Length; i += 3)
        {
            if (image.Rgb[i] != r0 || image.Rgb[i + 1] != g0 || image.Rgb[i + 2] != b0)
            {
                return;
            }
        }

        throw new InvalidOperationException($"Rendered image for '{scenarioName}' is a flat solid color ({r0},{g0},{b0}).");
    }

    private static void SaveFailureArtifact(string scenarioName, RgbImage actual, RgbImage? expected, RgbImage? diff)
    {
        Directory.CreateDirectory(RepoPaths.VisualArtifactsDirectory);
        PngImageCodec.WritePng(Path.Combine(RepoPaths.VisualArtifactsDirectory, $"{scenarioName}.actual.png"), actual);
        if (expected is { } exp)
        {
            PngImageCodec.WritePng(Path.Combine(RepoPaths.VisualArtifactsDirectory, $"{scenarioName}.expected.png"), exp);
        }

        if (diff is { } d)
        {
            PngImageCodec.WritePng(Path.Combine(RepoPaths.VisualArtifactsDirectory, $"{scenarioName}.diff.png"), d);
        }
    }

    private static int ParseEnvInt(string name, int defaultValue)
    {
        string? raw = Environment.GetEnvironmentVariable(name);
        return int.TryParse(raw, CultureInfo.InvariantCulture, out int parsed) && parsed >= 0 ? parsed : defaultValue;
    }

    private static double ParseEnvDouble(string name, double defaultValue)
    {
        string? raw = Environment.GetEnvironmentVariable(name);
        return double.TryParse(raw, CultureInfo.InvariantCulture, out double parsed) && parsed >= 0.0 ? parsed : defaultValue;
    }
}
