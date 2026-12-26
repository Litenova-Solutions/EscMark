using System.Diagnostics;
using System.Globalization;
using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Tests.Fixtures;
using EscMark.Wayland;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;
using Xunit.Abstractions;

namespace EscMark.Tests.Performance;

[Trait("Category", "Perf")]
public sealed class EngineAndStartupBenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public EngineAndStartupBenchmarkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void MeasureEngineThroughputOnOneMegabyteDocument()
    {
        string ksText = File.ReadAllText(RepoPaths.KitchenSinkPath);
        int repeatCount = Math.Max(1, (int)Math.Ceiling(1_048_576.0 / (ksText.Length + 2)));
        string doc1m = string.Concat(Enumerable.Repeat(ksText + "\n\n", repeatCount));
        IMarkdownDocumentFactory factory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());

        (double parseMed, double parseP95) = MeasureMs(warmup: 2, iters: 8, () =>
        {
            IMarkdownDocument doc = factory.Create(doc1m);
            DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100, UseScaledHeadings = true });
            return layout.Lines.Count + doc.Highlight().Lines.Count;
        });

        IMarkdownDocument cached = factory.Create(doc1m);
        _ = cached.Blocks;
        int colToggle = 0;
        (double resizeMed, double resizeP95) = MeasureMs(warmup: 2, iters: 10, () =>
        {
            int cols = (colToggle++ & 1) == 0 ? 100 : 120;
            return cached.CreateLayout(new DocumentLayoutOptions { MaxColumns = cols, UseScaledHeadings = true }).Lines.Count;
        });

        using var workspace = new TempWorkspaceFixture();
        string bigPath = workspace.WriteFile("bench-1m.md", doc1m);
        using var session = new WorkbenchTestSession(bigPath, ViewMode.SplitHorizontal, showFileTree: false, widthPx: 1920, heightPx: 1080);
        IWorkbench wb = session.Workbench;

        int findToggle = 0;
        (double findMed, double findP95) = MeasureMs(warmup: 2, iters: 10, () =>
        {
            string q = (findToggle++ & 1) == 0 ? "computeScrollbarThumb" : "MarkdownDocument";
            session.PressKey(KeyCode.Escape);
            wb.Execute(new ViewCommand.Find());
            session.TypeText(q);
            return wb.FindBar.PreviewMatches.Matches.Count + wb.FindBar.EditorMatches.Matches.Count;
        });
        session.PressKey(KeyCode.Escape);

        session.PressKey(KeyCode.I);
        (double keyMed, double keyP95) = MeasureMs(warmup: 3, iters: 15, () =>
        {
            session.TypeText("a");
            session.PressKey(KeyCode.Backspace);
            return wb.Editor.WrapRows.Count;
        });

        _output.WriteLine($"1.0 MB Parse+Layout+Highlight: med={parseMed:F2} ms, p95={parseP95:F2} ms");
        _output.WriteLine($"1.0 MB Resize (cached AST):    med={resizeMed:F2} ms, p95={resizeP95:F2} ms");
        _output.WriteLine($"1.0 MB Dual-pane Find:         med={findMed:F2} ms, p95={findP95:F2} ms");
        _output.WriteLine($"1.0 MB Keystroke + wrap:       med={keyMed:F3} ms, p95={keyP95:F3} ms");

        // Generous upper-bound sanity guards that catch algorithmic regressions without CI timing flakiness.
        Assert.True(parseMed < 250.0, $"1.0 MB parse/layout/highlight regressed severely: {parseMed:F2} ms.");
        Assert.True(resizeMed < 60.0, $"1.0 MB cached-AST resize regressed severely: {resizeMed:F2} ms.");
        Assert.True(findMed < 20.0, $"1.0 MB dual-pane Find regressed severely: {findMed:F2} ms.");
        Assert.True(keyMed < 5.0, $"1.0 MB incremental keystroke regressed severely: {keyMed:F3} ms.");
    }

    [Fact]
    public void MeasureInteractiveFirstFrameAndBinaryFootprint()
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        Assert.True(binaryPath is not null, "Published escmark binary not found for Tier 3 performance benchmark.");

        long sizeBytes = new FileInfo(binaryPath).Length;
        double sizeMiB = sizeBytes / (1024.0 * 1024.0);
        _output.WriteLine($"Published Native AOT binary: {binaryPath} ({sizeMiB:F2} MiB)");
        Assert.True(sizeMiB < 10.0, $"Native AOT binary grew unexpectedly large: {sizeMiB:F2} MiB.");

        // Check direct ELF shared library links via ldd (must stay restricted to libc/libm/ld-linux).
        string lddOut = RunProcess("ldd", [binaryPath], env: null);
        _output.WriteLine(lddOut.Trim());
        Assert.DoesNotContain("libSDL2", lddOut, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("libwayland", lddOut, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("libxkbcommon", lddOut, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("libfreetype", lddOut, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("libfontconfig", lddOut, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("libwebp", lddOut, StringComparison.OrdinalIgnoreCase);

        // Measure first-frame latency via --benchmark-first-frame (headless dummy in CI or native desktop locally).
        Dictionary<string, string>? env = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
            ? new Dictionary<string, string> { ["SDL_VIDEODRIVER"] = "dummy" }
            : null;

        double[] samples = new double[5];
        for (int i = 0; i < 6; i++)
        {
            string stdout = RunProcess(
                binaryPath,
                [RepoPaths.KitchenSinkPath, "--no-settings", "--size", "1440x900", "--style", "islands", "--theme", "rider-dark", "--benchmark-first-frame"],
                env);
            string? line = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault(static l => l.StartsWith("first-frame-ms=", StringComparison.Ordinal));
            Assert.NotNull(line);
            double ms = double.Parse(line["first-frame-ms=".Length..], CultureInfo.InvariantCulture);
            if (i > 0)
            {
                samples[i - 1] = ms;
            }
        }

        Array.Sort(samples);
        _output.WriteLine($"First-frame latency (--benchmark-first-frame, median of 5): {samples[2]:F2} ms");
        Assert.True(samples[2] > 0 && samples[2] < 2000.0);
    }

    [Fact]
    public void MeasureZoomedImageViewerBlitAndBackdropThroughput()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();

        (double svg1xMed, double svg1xP95, double backdrop1xMed) = MeasureViewportBlit(factory, 1440, 900, 84, 84, alpha: 200);
        (double svg2xMed, double svg2xP95, double backdrop2xMed) = MeasureViewportBlit(factory, 2880, 1800, 84, 84, alpha: 200);
        (double photo2xMed, double photo2xP95, _) = MeasureViewportBlit(factory, 2880, 1800, 1250, 480, alpha: 255);
        (double flatSvg2xMed, double flatSvg2xP95) = MeasureFlatSvgViewportBlit(factory, 2880, 1800, 84, 84);

        _output.WriteLine($"Zoomed SVG (84x84 -> 1440x900 canvas, gradient translucent):  med={svg1xMed:F2} ms, p95={svg1xP95:F2} ms, backdrop={backdrop1xMed:F2} ms");
        _output.WriteLine($"Zoomed SVG (84x84 -> 2880x1800 canvas, gradient translucent): med={svg2xMed:F2} ms, p95={svg2xP95:F2} ms, backdrop={backdrop2xMed:F2} ms");
        _output.WriteLine($"Zoomed SVG (84x84 -> 2880x1800 canvas, flat graphic):         med={flatSvg2xMed:F2} ms, p95={flatSvg2xP95:F2} ms");
        _output.WriteLine($"Zoomed PNG (1250x480 -> 2880x1800 canvas, opaque):            med={photo2xMed:F2} ms, p95={photo2xP95:F2} ms");

        Assert.True(svg1xMed < 15.0, $"Zoomed 1x SVG bilinear blit regressed: {svg1xMed:F2} ms.");
        Assert.True(svg2xMed < 35.0, $"Zoomed 2x HiDPI SVG bilinear blit regressed: {svg2xMed:F2} ms.");
        Assert.True(flatSvg2xMed < 25.0, $"Zoomed 2x HiDPI flat SVG blit regressed: {flatSvg2xMed:F2} ms.");
        Assert.True(photo2xMed < 30.0, $"Zoomed 2x HiDPI opaque PNG bilinear blit regressed: {photo2xMed:F2} ms.");
    }

    private static (double BlitMedMs, double BlitP95Ms) MeasureFlatSvgViewportBlit(
        IWindowSurfaceFactory factory,
        int width,
        int height,
        int srcW,
        int srcH)
    {
        using IWindowSurface surface = factory.CreateOffscreenSurface(width, height, dpiScale: 1.0f);
        ISurfaceCanvas canvas = surface.Canvas;
        canvas.Clear(new SurfaceColor(24, 24, 28, 255));

        SurfaceImageHandle img = canvas.CreateRgbaImage(srcW, srcH);
        byte[] pixels = new byte[srcW * srcH * 4];
        for (int y = 0; y < srcH; y++)
        {
            for (int x = 0; x < srcW; x++)
            {
                int o = ((y * srcW) + x) * 4;
                bool insideShape = x >= 12 && x < srcW - 12 && y >= 12 && y < srcH - 12;
                if (insideShape)
                {
                    pixels[o] = 56;
                    pixels[o + 1] = 140;
                    pixels[o + 2] = 240;
                    pixels[o + 3] = 255;
                }
            }
        }

        canvas.UpdateRgbaImage(img, new SurfaceRect(0, 0, srcW, srcH), pixels, srcW * 4);
        var canvasClip = new SurfaceRect(width / 20, height / 10, (width * 9) / 10, (height * 8) / 10);
        var zoomedDst = new SurfaceRect(-width, -height, width * 3, height * 3);

        int pan = 0;
        (double med, double p95) = MeasureMs(warmup: 3, iters: 15, () =>
        {
            int dx = (pan++ & 7) * 5;
            canvas.SetClip(canvasClip);
            canvas.BlitImage(img, new SurfaceRect(0, 0, srcW, srcH), new SurfaceRect(zoomedDst.X + dx, zoomedDst.Y + dx, zoomedDst.Width, zoomedDst.Height));
            return dx;
        });

        canvas.SetClip(null);
        canvas.DestroyImage(img);
        return (med, p95);
    }

    private static (double BlitMedMs, double BlitP95Ms, double BackdropMedMs) MeasureViewportBlit(
        IWindowSurfaceFactory factory,
        int width,
        int height,
        int srcW,
        int srcH,
        byte alpha)
    {
        using IWindowSurface surface = factory.CreateOffscreenSurface(width, height, dpiScale: 1.0f);
        ISurfaceCanvas canvas = surface.Canvas;
        canvas.Clear(new SurfaceColor(24, 24, 28, 255));

        SurfaceImageHandle img = canvas.CreateRgbaImage(srcW, srcH);
        byte[] pixels = new byte[srcW * srcH * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)(i & 0xFF);
            pixels[i + 1] = (byte)((i >> 2) & 0xFF);
            pixels[i + 2] = 180;
            pixels[i + 3] = alpha;
        }

        canvas.UpdateRgbaImage(img, new SurfaceRect(0, 0, srcW, srcH), pixels, srcW * 4);

        var canvasClip = new SurfaceRect(width / 20, height / 10, (width * 9) / 10, (height * 8) / 10);
        var zoomedDst = new SurfaceRect(-width, -height, width * 3, height * 3);

        (double backdropMed, _) = MeasureMs(warmup: 3, iters: 15, () =>
        {
            canvas.SetClip(null);
            canvas.FillRect(0, 0, width, height, new SurfaceColor(0, 0, 0, 175));
            return width;
        });

        int pan = 0;
        (double blitMed, double blitP95) = MeasureMs(warmup: 3, iters: 15, () =>
        {
            int dx = (pan++ & 7) * 5;
            canvas.SetClip(canvasClip);
            canvas.BlitImage(img, new SurfaceRect(0, 0, srcW, srcH), new SurfaceRect(zoomedDst.X + dx, zoomedDst.Y + dx, zoomedDst.Width, zoomedDst.Height));
            return dx;
        });

        canvas.SetClip(null);
        canvas.DestroyImage(img);
        return (blitMed, blitP95, backdropMed);
    }

    private static (double MedianMs, double P95Ms) MeasureMs(int warmup, int iters, Func<int> action)
    {
        long sink = 0;
        for (int i = 0; i < warmup; i++)
        {
            sink += action();
        }

        double[] samples = new double[iters];
        for (int i = 0; i < iters; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            sink += action();
            samples[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        }

        Array.Sort(samples);
        double median = samples[iters / 2];
        double p95 = samples[(int)Math.Min(iters - 1, Math.Ceiling(iters * 0.95) - 1)];
        GC.KeepAlive(sink);
        return (median, p95);
    }

    private static string RunProcess(string fileName, string[] args, Dictionary<string, string>? env)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        for (int i = 0; i < args.Length; i++)
        {
            psi.ArgumentList.Add(args[i]);
        }

        if (env is not null)
        {
            foreach (KeyValuePair<string, string> pair in env)
            {
                psi.Environment[pair.Key] = pair.Value;
            }
        }

        using Process? proc = Process.Start(psi);
        if (proc is null)
        {
            throw new InvalidOperationException($"Failed to start '{fileName}'.");
        }

        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        if (!proc.WaitForExit(30_000) || proc.ExitCode != 0)
        {
            throw new InvalidOperationException($"Command '{fileName}' failed (exit={proc.ExitCode}): {stderr}");
        }

        return stdout;
    }
}
