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

    public static TheoryData<string, string, string[]> CrossBackendScenarios => new()
    {
        { "islands-dark", RepoPaths.KitchenSinkPath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark"] },
        { "table-cell-select", RepoPaths.KitchenSinkPath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-scenario", "table-cell-select"] },
        { "image-viewer", RepoPaths.ReadmePath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-image"] },
        { "unsaved", RepoPaths.ReadmePath, ["--backend", "sdl2", "--style", "islands", "--theme", "rider-dark", "--dump-unsaved"] },
    };

    [Theory]
    [MemberData(nameof(CrossBackendScenarios))]
    public void Sdl2BackendMatchesLiteWaylandGoldensWithinRoundingTolerance(string scenarioName, string targetFile, string[] extraArgs)
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(binaryPath is not null, "Published escmark binary not found.");

        VisualComparisonResult result = VisualFrameRunner.RenderAndCompare(
            binaryPath,
            scenarioName,
            targetFile,
            extraArgs,
            channelToleranceOverride: 4,
            percentToleranceOverride: 0.05);
        Assert.True(result.Matched, result.Message ?? $"SDL2 cross-backend mismatch on '{scenarioName}'.");
    }
}
