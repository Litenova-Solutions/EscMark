using System.Diagnostics;
using EscMark.Tests.Fixtures;
using EscMark.Tests.Scenarios;
using Xunit;

namespace EscMark.Tests.Visual;

[Trait("Category", "Visual")]
public sealed class VisualParityTests
{
    public static TheoryData<string, string, string[]> Scenarios => new()
    {
        { "islands-dark", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-dark"] },
        { "islands-light", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-light"] },
        { "classic-dark", RepoPaths.KitchenSinkPath, ["--style", "classic", "--theme", "terminal-dark"] },
        { "flat-dark", RepoPaths.KitchenSinkPath, ["--style", "flat", "--theme", "rider-dark"] },
        { "view-menu", RepoPaths.KitchenSinkPath, ["--style", "flat", "--theme", "rider-dark", "--dump-menu", "2"] },
        { "find-code", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-dark", "--dump-find", "computeScrollbarThumb"] },
        { "image-viewer", RepoPaths.ReadmePath, ["--style", "islands", "--theme", "rider-dark", "--dump-image"] },
        { "about", RepoPaths.ReadmePath, ["--style", "islands", "--theme", "rider-dark", "--dump-about"] },
        { "unsaved", RepoPaths.ReadmePath, ["--style", "islands", "--theme", "rider-dark", "--dump-unsaved"] },
        { "table-cell-select", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-dark", "--dump-scenario", "table-cell-select"] },
        { "split-sync", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-dark", "--dump-scenario", "split-sync"] },
        { "readme-html-dark", RepoPaths.ReadmePath, ["--style", "islands", "--theme", "rider-dark"] },
        { "readme-html-light", RepoPaths.ReadmePath, ["--style", "islands", "--theme", "rider-light"] },
        { "start-page", string.Empty, ["--style", "islands", "--theme", "rider-dark"] },
        { "shadcn-dark", RepoPaths.KitchenSinkPath, ["--style", "shadcn", "--theme", "shadcn-dark"] },
        { "outline", RepoPaths.KitchenSinkPath, ["--style", "islands", "--theme", "rider-dark", "--dump-scenario", "outline"] },
    };

    [Fact]
    public void PublishedNativeAotBinaryReportsMatchingVersion()
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(binaryPath is not null, "Published escmark binary not found.");

        string expectedVersion = VersionConsistencyTests.ReadDirectoryBuildPropsVersion();
        var psi = new ProcessStartInfo
        {
            FileName = binaryPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("--version");

        using Process? proc = Process.Start(psi);
        Assert.NotNull(proc);
        string stdout = proc.StandardOutput.ReadToEnd().Trim();
        Assert.True(proc.WaitForExit(10_000) && proc.ExitCode == 0);
        Assert.Equal($"EscMark {expectedVersion}", stdout);
    }

    [Fact]
    public void PublishedNativeAotBinaryExportsHtmlAndPdfWithDiagrams()
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(binaryPath is not null, "Published escmark binary not found.");

        string tempDir = Path.Combine(Path.GetTempPath(), $"escmark-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string mdPath = Path.Combine(tempDir, "doc.md");
            string htmlPath = Path.Combine(tempDir, "doc.html");
            string pdfPath = Path.Combine(tempDir, "doc.pdf");
            File.WriteAllText(mdPath, "# Export Test\n\n> [!NOTE]\n> Native diagrams.\n\n```mermaid\nflowchart LR\n  A --> B\n```\n\n$$\nx = \\frac{1}{2}\n$$\n");

            var psi = new ProcessStartInfo
            {
                FileName = binaryPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.ArgumentList.Add(mdPath);
            psi.ArgumentList.Add("--no-settings");
            psi.ArgumentList.Add("--export-html");
            psi.ArgumentList.Add(htmlPath);
            psi.ArgumentList.Add("--export-pdf");
            psi.ArgumentList.Add(pdfPath);

            using Process? proc = Process.Start(psi);
            Assert.NotNull(proc);
            string stderr = proc.StandardError.ReadToEnd();
            Assert.True(proc.WaitForExit(15_000) && proc.ExitCode == 0, $"Export failed: {stderr}");

            string html = File.ReadAllText(htmlPath);
            Assert.Contains("<svg", html, StringComparison.Ordinal);
            Assert.Contains("Export Test", html, StringComparison.Ordinal);

            byte[] pdfBytes = File.ReadAllBytes(pdfPath);
            Assert.True(pdfBytes.Length > 1000, "Expected non-empty exported PDF.");
            Assert.StartsWith("%PDF-1.", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, Math.Min(16, pdfBytes.Length)), StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void RenderedFrameMatchesGolden(string scenarioName, string targetFile, string[] extraArgs)
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(
            binaryPath is not null,
            "Published escmark binary not found. Publish EscMark.Linux (e.g. dotnet publish src/EscMark.Linux/EscMark.Linux.csproj -r linux-x64 -c Release -o publish/linux-x64) or set ESCMARK_TEST_BINARY.");

        VisualComparisonResult result = VisualFrameRunner.RenderAndCompare(binaryPath, scenarioName, targetFile, extraArgs);
        Assert.True(result.Matched, result.Message ?? $"Visual mismatch on '{scenarioName}'.");
    }

    public static TheoryData<string, string, string[], double> CrossBackendScenarios => new()
    {
        { "islands-dark", RepoPaths.KitchenSinkPath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark"], 0.05 },
        { "table-cell-select", RepoPaths.KitchenSinkPath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-scenario", "table-cell-select"], 0.05 },
        { "start-page", string.Empty, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark"], 0.05 },
        { "outline", RepoPaths.KitchenSinkPath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-scenario", "outline"], 0.05 },
        // Wayland uses premultiplied-alpha bilinear and >2x area box downsampling, while SDL2 software SDL_RenderCopy uses straight-alpha linear sampling on scaled PNGs.
        { "image-viewer", RepoPaths.ReadmePath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-image"], 1.0 },
        { "unsaved", RepoPaths.ReadmePath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-unsaved"], 2.0 },
    };

    [Theory]
    [MemberData(nameof(CrossBackendScenarios))]
    public void Sdl2BackendMatchesWaylandGoldensWithinRoundingTolerance(string scenarioName, string targetFile, string[] extraArgs, double percentTolerance)
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(binaryPath is not null, "Published escmark binary not found.");

        VisualComparisonResult result = VisualFrameRunner.RenderAndCompare(
            binaryPath,
            scenarioName,
            targetFile,
            extraArgs,
            channelToleranceOverride: 4,
            percentToleranceOverride: percentTolerance);
        Assert.True(result.Matched, result.Message ?? $"SDL2 cross-backend mismatch on '{scenarioName}'.");
    }
}
