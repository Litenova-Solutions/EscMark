using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Tests.Fixtures;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class RemoteImageTests
{
    [Fact]
    public void StandaloneHtmlAndMarkdownRemoteImagesResolveReflowAndOpenImageViewer()
    {
        using var workspace = new TempWorkspaceFixture();
        string cachedPngPath = workspace.WriteFile("cached-chart.png", string.Empty);
        byte[] pngBytes = CreateSolidPng(160, 120, 220, 40, 180);
        File.WriteAllBytes(cachedPngPath, pngBytes);

        string md = """
            # Remote Images

            ![Remote Chart](https://example.test/chart.png)

            <div align="center">
              <img src="https://example.test/banner.png" alt="Remote Banner" width="320">
            </div>

            Trailing paragraph below images.
            """;
        string docPath = workspace.WriteFile("remote.md", md);

        var remoteStore = new FakeRemoteImageStore();
        var sizeReader = new FixedPngSizeReader(new ImageDimensions(160, 120));
        IMarkdownDocumentFactory mdFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        WorkbenchFactory wbFactory = WorkbenchFactory.CreateDefault(
            mdFactory,
            imageSizeReader: sizeReader,
            remoteImageStore: remoteStore);

        WorkbenchSettings settings = WorkbenchSettings.Default.With(
            viewMode: ViewMode.Preview,
            showFileTree: false,
            loadRemoteImages: true);

        using IWorkbench wb = wbFactory.Open(docPath, settings, "rider-dark");
        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1280,
            HeightPx = 800,
            CellWidthPx = 10,
            CellHeightPx = 20,
            GutterCellWidthPx = 9,
        });

        Assert.Equal(2, wb.Document.Layout.Images.Count);
        ImageRegion chart = wb.Document.Layout.Images[0];
        ImageRegion banner = wb.Document.Layout.Images[1];
        Assert.Equal("https://example.test/chart.png", chart.Source);
        Assert.Equal("https://example.test/banner.png", banner.Source);
        Assert.Equal(320, banner.PreferredWidthPx);

        // Initially both remote URLs are loading.
        ImageVisualBounds? loadingBounds = wb.Preview.ComputeImageBounds(chart);
        Assert.NotNull(loadingBounds);
        Assert.True(loadingBounds.IsRemote);
        Assert.True(loadingBounds.IsRemoteLoading);
        Assert.Null(loadingBounds.ResolvedLocalPath);

        // Complete remote fetches and notify workbench.
        remoteStore.SetReady("https://example.test/chart.png", cachedPngPath);
        remoteStore.SetReady("https://example.test/banner.png", cachedPngPath);
        wb.Dispatch(new InputEvent.RemoteImagesUpdated());

        ImageVisualBounds? readyBounds = wb.Preview.ComputeImageBounds(chart);
        Assert.NotNull(readyBounds);
        Assert.True(readyBounds.IsRemote);
        Assert.False(readyBounds.IsRemoteLoading);
        Assert.Equal(cachedPngPath, readyBounds.ResolvedLocalPath);
        Assert.Equal(new ImageDimensions(160, 120), readyBounds.IntrinsicSize);

        // Clicking an unwrapped loaded remote image opens the Image Viewer modal.
        wb.Dispatch(new InputEvent.PointerDown
        {
            X = readyBounds.BoxRect.X + (readyBounds.BoxRect.Width / 2),
            Y = readyBounds.BoxRect.Y + (readyBounds.BoxRect.Height / 2),
            ClickCount = 1,
            Modifiers = KeyModifiers.None,
        });
        Assert.IsType<ActiveOverlay.ImageViewer>(wb.Dialogs.Overlay);
        wb.Dispatch(new InputEvent.KeyPressed { Key = KeyCode.Escape, Modifiers = KeyModifiers.None });

        // Toggling remote images off reverts bounds to disabled placeholder.
        wb.Execute(new ViewCommand.ToggleLoadRemoteImages());
        Assert.False(wb.Appearance.LoadRemoteImages);
        ImageVisualBounds? disabledBounds = wb.Preview.ComputeImageBounds(chart);
        Assert.NotNull(disabledBounds);
        Assert.True(disabledBounds.IsRemote);
        Assert.False(disabledBounds.IsRemoteLoading);
        Assert.Null(disabledBounds.ResolvedLocalPath);
    }

    [Fact]
    public void HtmlAndMarkdownBadgeStripsResolveRemoteBadgesFallBackOfflineAndActivateLinks()
    {
        using var workspace = new TempWorkspaceFixture();
        string cachedBadgePath = workspace.WriteFile("badge.png", string.Empty);
        File.WriteAllBytes(cachedBadgePath, CreateSolidPng(96, 20, 40, 140, 220));
        string targetDoc = workspace.WriteFile("docs.md", "# Docs\n");

        string md = """
            <div align="center">
              <p>
                <a href="https://example.test/release"><img src="https://example.test/release.svg" alt="Release"></a>
                <a href="docs.md"><img src="https://example.test/docs.svg" alt="Docs"></a>
              </p>
            </div>

            [![Build](https://example.test/build.svg)](https://example.test/ci) [![Guide](https://example.test/guide.svg)](docs.md)
            """;
        string docPath = workspace.WriteFile("badges.md", md);

        var remoteStore = new FakeRemoteImageStore();
        IMarkdownDocumentFactory mdFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        WorkbenchFactory wbFactory = WorkbenchFactory.CreateDefault(
            mdFactory,
            imageSizeReader: new FixedPngSizeReader(new ImageDimensions(96, 20)),
            remoteImageStore: remoteStore);

        WorkbenchSettings settings = WorkbenchSettings.Default.With(
            viewMode: ViewMode.Preview,
            showFileTree: false,
            loadRemoteImages: false);

        using IWorkbench wb = wbFactory.Open(docPath, settings, "rider-dark");
        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1280,
            HeightPx = 800,
            CellWidthPx = 10,
            CellHeightPx = 20,
            GutterCellWidthPx = 9,
        });

        Assert.Equal(2, wb.Document.Layout.ImageStrips.Count);
        ImageStripRegion htmlStrip = wb.Document.Layout.ImageStrips[0];
        ImageStripRegion mdStrip = wb.Document.Layout.ImageStrips[1];
        Assert.True(htmlStrip.Centered);
        Assert.False(mdStrip.Centered);
        Assert.Equal(2, htmlStrip.Items.Count);
        Assert.Equal(2, mdStrip.Items.Count);

        // Offline mode uses text fallback pills without resolving remote paths.
        ImageStripVisualBounds? offlineBounds = wb.Preview.ComputeImageStripBounds(htmlStrip);
        Assert.NotNull(offlineBounds);
        Assert.All(offlineBounds.Items, static item => Assert.Null(item.ResolvedLocalPath));

        // Enable remote images and mark badges ready.
        wb.Execute(new ViewCommand.ToggleLoadRemoteImages());
        remoteStore.SetReady("https://example.test/release.svg", cachedBadgePath);
        remoteStore.SetReady("https://example.test/docs.svg", cachedBadgePath);
        wb.Dispatch(new InputEvent.RemoteImagesUpdated());

        ImageStripVisualBounds? onlineBounds = wb.Preview.ComputeImageStripBounds(htmlStrip);
        Assert.NotNull(onlineBounds);
        Assert.All(onlineBounds.Items, item => Assert.Equal(cachedBadgePath, item.ResolvedLocalPath));
        Assert.True(onlineBounds.Items[1].Rect.X > onlineBounds.Items[0].Rect.Right);

        // Plain click on external badge opens URL; Ctrl+Click on local badge opens new EscMark window.
        wb.DrainEffects();
        PaneRect releaseRect = onlineBounds.Items[0].Rect;
        wb.Dispatch(new InputEvent.PointerDown { X = releaseRect.X + 8, Y = releaseRect.Y + 8, ClickCount = 1, Modifiers = KeyModifiers.None });
        wb.Dispatch(new InputEvent.PointerUp { X = releaseRect.X + 8, Y = releaseRect.Y + 8 });
        Assert.Contains(wb.DrainEffects(), static e => e is HostEffect.OpenUrl { Url: "https://example.test/release" });

        PaneRect docsRect = onlineBounds.Items[1].Rect;
        wb.Dispatch(new InputEvent.PointerDown { X = docsRect.X + 8, Y = docsRect.Y + 8, ClickCount = 1, Modifiers = KeyModifiers.Control });
        wb.Dispatch(new InputEvent.PointerUp { X = docsRect.X + 8, Y = docsRect.Y + 8 });
        Assert.Contains(
            wb.DrainEffects(),
            e => e is HostEffect.OpenInNewWindow win && string.Equals(win.FilePath, Path.GetFullPath(targetDoc), StringComparison.Ordinal));
    }

    [Fact]
    public void ReflowAfterRemoteImageLoadsPreservesViewportScrollAnchor()
    {
        using var workspace = new TempWorkspaceFixture();
        string cachedPngPath = Path.Combine(workspace.RootPath, "tall.png");
        File.WriteAllBytes(cachedPngPath, CreateSolidPng(400, 420, 40, 180, 90));

        var sb = new StringBuilder();
        sb.AppendLine("![Hero](https://example.test/tall.png)");
        sb.AppendLine();
        for (int i = 1; i <= 60; i++)
        {
            sb.AppendLine($"Paragraph line number {i} for scroll anchor verification.");
            sb.AppendLine();
        }

        string docPath = workspace.WriteFile("scroll-anchor.md", sb.ToString());
        var remoteStore = new FakeRemoteImageStore();
        IMarkdownDocumentFactory mdFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        WorkbenchFactory wbFactory = WorkbenchFactory.CreateDefault(
            mdFactory,
            imageSizeReader: new FixedPngSizeReader(new ImageDimensions(400, 420)),
            remoteImageStore: remoteStore);

        WorkbenchSettings settings = WorkbenchSettings.Default.With(
            viewMode: ViewMode.Preview,
            showFileTree: false,
            loadRemoteImages: true);

        using IWorkbench wb = wbFactory.Open(docPath, settings, "rider-dark");
        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1280,
            HeightPx = 600,
            CellWidthPx = 10,
            CellHeightPx = 20,
            GutterCellWidthPx = 9,
        });

        // Scroll down past the hero image placeholder.
        for (int s = 0; s < 10; s++)
        {
            wb.Dispatch(new InputEvent.MouseWheel
            {
                X = 400,
                Y = 300,
                DeltaLines = -3f,
                DeltaHorizontalLines = 0f,
                Modifiers = KeyModifiers.None,
            });
        }

        int scrollBefore = wb.Preview.ScrollOffsetPx;
        Assert.True(scrollBefore > 100);
        int anchorLineBefore = wb.Preview.LineMetrics.FindLineAtY(scrollBefore);
        int offsetWithinLineBefore = scrollBefore - wb.Preview.LineMetrics.GetLineTopY(anchorLineBefore);

        // Now resolve the tall image above the viewport; height grows substantially, so scroll must shift by the same delta.
        remoteStore.SetReady("https://example.test/tall.png", cachedPngPath);
        wb.Dispatch(new InputEvent.RemoteImagesUpdated());

        int scrollAfter = wb.Preview.ScrollOffsetPx;
        Assert.True(scrollAfter > scrollBefore + 150, $"Expected scroll offset to grow with image height above viewport (before={scrollBefore}, after={scrollAfter}).");
        int anchorLineAfter = wb.Preview.LineMetrics.FindLineAtY(scrollAfter);
        Assert.Equal(anchorLineBefore, anchorLineAfter);
        Assert.Equal(offsetWithinLineBefore, scrollAfter - wb.Preview.LineMetrics.GetLineTopY(anchorLineAfter));
    }

    [Fact]
    public async Task NativeBinaryFetchesAndRendersRemotePngRedirectAndSvgOverLocalhost()
    {
        string? binaryPath = RepoPaths.FindPublishedBinary();
        if (binaryPath is null)
        {
            return;
        }

        byte[] magentaPng = CreateSolidPng(80, 60, 235, 30, 190);
        byte[] cyanSvg = Encoding.UTF8.GetBytes(
            """<svg xmlns="http://www.w3.org/2000/svg" width="80" height="60"><rect width="80" height="60" fill="#00dcf5"/></svg>""");

        using var server = new LocalTestHttpServer(magentaPng, cyanSvg);
        using var workspace = new TempWorkspaceFixture();
        string cacheDir = Path.Combine(workspace.RootPath, "xdg-cache");

        string md = $"""
            # Live Remote Render

            ![Redirected PNG]({server.BaseUrl}/redirect.png)

            <img src="{server.BaseUrl}/diagram.svg" alt="SVG Diagram">

            ![Broken]({server.BaseUrl}/missing.png)
            """;
        string mdPath = workspace.WriteFile("live-remote.md", md);
        string ppmEnabled = Path.Combine(workspace.RootPath, "enabled.ppm");
        string ppmDisabled = Path.Combine(workspace.RootPath, "disabled.ppm");

        // 1. With --no-remote-images, zero HTTP requests must be sent.
        RunEscMark(binaryPath, [mdPath, "--no-settings", "--no-remote-images", "--view", "preview", "--size", "1024x768", "--dump-frame", ppmDisabled], cacheDir);
        Assert.Equal(0, server.RequestCount);

        // 2. With --remote-images, localhost PNG (via 302 redirect) and SVG are fetched and rendered.
        RunEscMark(binaryPath, [mdPath, "--no-settings", "--remote-images", "--view", "preview", "--size", "1024x768", "--dump-frame", ppmEnabled], cacheDir);
        Assert.True(server.RequestCount >= 3, $"Expected localhost image requests, observed {server.RequestCount}.");

        RgbImage rendered = PngImageCodec.ReadPpm(ppmEnabled);
        Assert.Equal(1024, rendered.Width);
        Assert.Equal(768, rendered.Height);

        int magentaPixels = CountMatchingPixels(rendered.Rgb, 235, 30, 190, tolerance: 18);
        Assert.True(magentaPixels >= 2000, $"Expected rendered remote PNG magenta pixels, found {magentaPixels}.");

        // If librsvg-2 is installed on this host, the remote SVG must also render its cyan rectangle.
        if (System.Runtime.InteropServices.NativeLibrary.TryLoad("librsvg-2.so.2", out nint rsvgHandle))
        {
            System.Runtime.InteropServices.NativeLibrary.Free(rsvgHandle);
            int cyanPixels = CountMatchingPixels(rendered.Rgb, 0, 220, 245, tolerance: 18);
            Assert.True(cyanPixels >= 2000, $"Expected rendered remote SVG cyan pixels, found {cyanPixels}.");
        }

        // 3. Second run against warm disk cache must serve zero new HTTP requests for cached images.
        int countAfterWarm = server.RequestCount;
        string ppmWarm = Path.Combine(workspace.RootPath, "warm.ppm");
        RunEscMark(binaryPath, [mdPath, "--no-settings", "--remote-images", "--view", "preview", "--size", "1024x768", "--dump-frame", ppmWarm], cacheDir);
        Assert.True(server.PngRequestCount == 1, $"Expected cached PNG to avoid re-downloading (hits={server.PngRequestCount}).");
        await Task.CompletedTask;
    }

    private static void RunEscMark(string binaryPath, string[] args, string xdgCacheHome)
    {
        var psi = new ProcessStartInfo
        {
            FileName = binaryPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.Environment["XDG_CACHE_HOME"] = xdgCacheHome;
        for (int i = 0; i < args.Length; i++)
        {
            psi.ArgumentList.Add(args[i]);
        }

        using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch escmark.");
        string stderr = proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(15_000), "escmark timed out.");
        Assert.True(proc.ExitCode == 0, $"escmark failed (exit={proc.ExitCode}): {stderr}");
    }

    private static int CountMatchingPixels(byte[] rgb, byte tr, byte tg, byte tb, int tolerance)
    {
        int count = 0;
        for (int i = 0; i + 2 < rgb.Length; i += 3)
        {
            if (Math.Abs(rgb[i] - tr) <= tolerance
                && Math.Abs(rgb[i + 1] - tg) <= tolerance
                && Math.Abs(rgb[i + 2] - tb) <= tolerance)
            {
                count++;
            }
        }

        return count;
    }

    private static byte[] CreateSolidPng(int width, int height, byte r, byte g, byte b)
    {
        byte[] rgb = new byte[width * height * 3];
        for (int i = 0; i < rgb.Length; i += 3)
        {
            rgb[i] = r;
            rgb[i + 1] = g;
            rgb[i + 2] = b;
        }

        string tempPath = Path.Combine(Path.GetTempPath(), $"escmark-test-{Guid.NewGuid():N}.png");
        try
        {
            PngImageCodec.WritePng(tempPath, new RgbImage(width, height, rgb));
            return File.ReadAllBytes(tempPath);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private sealed class FakeRemoteImageStore : IRemoteImageStore
    {
        private readonly Dictionary<string, string> _ready = new(StringComparer.Ordinal);

        public void SetReady(string url, string localPath) => _ready[url] = localPath;

        public RemoteImageResolution Resolve(string url, bool allowFetch)
        {
            if (!allowFetch)
            {
                return new RemoteImageResolution(RemoteImageFetchStatus.Disabled, null);
            }

            return _ready.TryGetValue(url, out string? path)
                ? new RemoteImageResolution(RemoteImageFetchStatus.Ready, path)
                : new RemoteImageResolution(RemoteImageFetchStatus.Loading, null);
        }

        public void ResetFailures()
        {
        }
    }

    private sealed class FixedPngSizeReader : IImageSizeReader
    {
        private readonly ImageDimensions _dimensions;

        public FixedPngSizeReader(ImageDimensions dimensions) => _dimensions = dimensions;

        public ImageDimensions? TryReadSize(string fullPath)
            => File.Exists(fullPath) ? _dimensions : null;
    }

    private sealed class LocalTestHttpServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly byte[] _pngBytes;
        private readonly byte[] _svgBytes;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _acceptLoop;
        private int _requestCount;
        private int _pngRequestCount;

        public LocalTestHttpServer(byte[] pngBytes, byte[] svgBytes)
        {
            _pngBytes = pngBytes;
            _svgBytes = svgBytes;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            BaseUrl = $"http://127.0.0.1:{port}";
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        public string BaseUrl { get; }

        public int RequestCount => Volatile.Read(ref _requestCount);

        public int PngRequestCount => Volatile.Read(ref _pngRequestCount);

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    break;
                }

                _ = Task.Run(() => HandleClientAsync(client));
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    await using NetworkStream stream = client.GetStream();
                    byte[] reqBuf = new byte[2048];
                    int read = await stream.ReadAsync(reqBuf, _cts.Token).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        return;
                    }

                    Interlocked.Increment(ref _requestCount);
                    string reqLine = Encoding.ASCII.GetString(reqBuf, 0, read).Split('\n')[0].Trim();
                    string[] parts = reqLine.Split(' ');
                    string path = parts.Length >= 2 ? parts[1] : "/";

                    if (path == "/redirect.png")
                    {
                        byte[] redir = Encoding.ASCII.GetBytes($"HTTP/1.1 302 Found\r\nLocation: {BaseUrl}/actual.png\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(redir, _cts.Token).ConfigureAwait(false);
                    }
                    else if (path == "/actual.png")
                    {
                        Interlocked.Increment(ref _pngRequestCount);
                        byte[] hdr = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: image/png\r\nContent-Length: {_pngBytes.Length}\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(hdr, _cts.Token).ConfigureAwait(false);
                        await stream.WriteAsync(_pngBytes, _cts.Token).ConfigureAwait(false);
                    }
                    else if (path == "/diagram.svg")
                    {
                        byte[] hdr = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: image/svg+xml\r\nContent-Length: {_svgBytes.Length}\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(hdr, _cts.Token).ConfigureAwait(false);
                        await stream.WriteAsync(_svgBytes, _cts.Token).ConfigureAwait(false);
                    }
                    else
                    {
                        byte[] body = Encoding.ASCII.GetBytes("<html><body>Not Found</body></html>");
                        byte[] hdr = Encoding.ASCII.GetBytes($"HTTP/1.1 404 Not Found\r\nContent-Type: text/html\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(hdr, _cts.Token).ConfigureAwait(false);
                        await stream.WriteAsync(body, _cts.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            try
            {
                _acceptLoop.Wait(TimeSpan.FromSeconds(1));
            }
            catch (AggregateException)
            {
            }

            _cts.Dispose();
        }
    }
}
