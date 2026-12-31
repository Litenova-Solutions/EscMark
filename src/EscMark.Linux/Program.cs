using System.Diagnostics;
using EscMark.Diagrams;
using EscMark.Diagrams.Abstractions;
using EscMark.Html;
using EscMark.Html.Abstractions;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Chrome;
using EscMark.Linux.Diagnostics;
using EscMark.Linux.Dialogs;
using EscMark.Linux.Export;
using EscMark.Linux.Finding;
using EscMark.Linux.Graphics;
using EscMark.Linux.Imaging;
using EscMark.Linux.Panes;
using EscMark.Linux.Platform;
using EscMark.Linux.Rendering;
using EscMark.Linux.Theming;
using EscMark.Linux.Windowing;
using EscMark.Linux.Windowing.Wayland;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Wayland;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Linux;

/// <summary>
/// Command-line entry point and composition root for the Linux Native AOT EscMark desktop host.
/// </summary>
internal static class Program
{
    /// <summary>Starts the EscMark Linux desktop application.</summary>
    /// <param name="args">Command-line arguments passed to the process.</param>
    public static int Main(string[] args)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        var diagnosticSink = new FileDiagnosticSink();
        IFileSystem fileSystem = WorkbenchFactory.CreateDefaultFileSystem();
        IEnvironment environment = WorkbenchFactory.CreateDefaultEnvironment();
        var konsoleReader = new KonsoleThemeReader(fileSystem, diagnosticSink);
        IHtmlParser htmlParser = HtmlParserFactory.CreateDefault();
        IMarkdownDocumentFactory markdownDocuments = MarkdownDocumentFactory.CreateDefault(htmlParser);
        IDiagramRenderer diagramRenderer = DiagramRendererFactory.CreateDefault();
        var imageDecoder = new SimdImageDecoder();
        var imageSizeReader = new ImageSizeReader(imageDecoder);
        using var remoteImageCache = new RemoteImageCache(imageDecoder, diagnosticSink: diagnosticSink);

        IWorkbenchFactory bootstrapFactory = WorkbenchFactory.CreateDefault(
            markdownDocuments,
            extraThemeReaders: [konsoleReader],
            diagnosticSink: diagnosticSink,
            imageSizeReader: imageSizeReader,
            remoteImageStore: remoteImageCache);

        var cliParser = new CliOptionsParser(bootstrapFactory.StyleParser, bootstrapFactory.ViewModeParser);
        if (!cliParser.TryParse(args, out CliOptions? options, out string? errorMessage))
        {
            Console.Error.WriteLine(errorMessage);
            return 2;
        }

        if (options.ShowHelp)
        {
            cliParser.WriteUsage(Console.Out);
            return 0;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine($"{AppMetadata.Current.Name} {AppMetadata.Current.Version}");
            return 0;
        }

        KonsoleProfileSettings konsole = options.IgnoreSavedSettings
            ? new KonsoleProfileSettings()
            : new KonsoleProfileDiscovery(fileSystem, environment, diagnosticSink).Discover();
        ThemeId? defaultHostTheme = !string.IsNullOrWhiteSpace(konsole.ColorSchemePath)
            ? new ThemeId.ExternalFile { FilePath = konsole.ColorSchemePath }
            : null;

        IWorkbenchFactory workbenchFactory = defaultHostTheme is null
            ? bootstrapFactory
            : WorkbenchFactory.CreateDefault(
                markdownDocuments,
                extraThemeReaders: [konsoleReader],
                defaultHostTheme: defaultHostTheme,
                diagnosticSink: diagnosticSink,
                imageSizeReader: imageSizeReader,
                remoteImageStore: remoteImageCache);

        WorkbenchSettings saved = options.IgnoreSavedSettings
            ? WorkbenchSettings.Default
            : workbenchFactory.SettingsStore.Load();
        if (options.Style is { } styleOverride)
        {
            saved = saved.With(style: styleOverride);
        }

        if (options.ViewMode is { } requestedView)
        {
            saved = saved.With(viewMode: requestedView);
        }

        if (options.WindowWidth.HasValue || options.WindowHeight.HasValue)
        {
            saved = saved.With(
                windowWidth: options.WindowWidth ?? saved.WindowWidth,
                windowHeight: options.WindowHeight ?? saved.WindowHeight);
        }

        if (options.LoadRemoteImages is { } remoteOverride)
        {
            saved = saved.With(loadRemoteImages: remoteOverride);
        }
        else if (options.DumpFramePath is not null || options.BenchmarkFirstFrame)
        {
            saved = saved.With(loadRemoteImages: false);
        }

        string? initialTheme = options.Theme ?? saved.Theme;
        if (options.ExportHtmlPath is not null || options.ExportPdfPath is not null)
        {
            return RunHeadlessExport(options, workbenchFactory, diagramRenderer, diagnosticSink, saved, initialTheme);
        }

        string fontFamily = options.FontFamily ?? konsole.FontFamily ?? "monospace";
        int fontSize = WorkbenchMetrics.ClampFontSizePoints(options.FontSizePoints ?? konsole.FontSizePoints ?? saved.FontSizePoints);

        IWindowSurfaceFactory surfaceFactory = WaylandSurfaceFactory.CreateDefault();
        string selectedBackend = ResolveBackend(options, surfaceFactory);
        bool useHeadlessScale = selectedBackend == "offscreen"
            || string.Equals(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER"), "dummy", StringComparison.OrdinalIgnoreCase);

        float predictedScale = useHeadlessScale
            ? 1.0f
            : new Interop.FontPathCache().LoadCachedDpiScale();
        int predictedPixelSize = Math.Max(10, (int)MathF.Round(fontSize * (96f / 72f) * predictedScale));

        var imageTextureCache = new ImageTextureCache(imageDecoder);

        // Overlap document loading, Markdown parsing, image pre-decoding, FreeType init, and CPU atlas pre-baking with display connection startup.
        Task<IWorkbench> workbenchTask = Task.Run(() =>
        {
            IWorkbench opened = workbenchFactory.Open(
                options.TargetPath,
                saved,
                initialTheme,
                options.MaxFileSizeBytes,
                deferInitialLayout: true);
            IReadOnlyList<Markdown.Abstractions.Parsing.MarkdownBlock> blocks = opened.Document.MarkdownDocument.Blocks;
            if (saved.ViewMode != ViewMode.Preview)
            {
                _ = opened.Document.MarkdownDocument.Highlight();
            }

            if (opened.Document.ActiveFile is { } activeFile)
            {
                RgbaColor bg = opened.Appearance.Palette[ColorSlot.Background];
                bool isDark = ((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) < 128_000;
                PredecodeLeadingLocalImages(blocks, activeFile.FullPath, imageTextureCache, isDark);
            }

            return opened;
        });

        Task<Typography.PrebakedAtlas> prebakedAtlasTask = Task.Run(
            () => Typography.PrebakedAtlas.Bake(fontFamily, predictedPixelSize, new Typography.SdfIconRasterizer()));

        SurfacePainter painter = CreateSurfacePainter(imageTextureCache, diagramRenderer);
        var effectExecutor = new HostEffectExecutor();
        var dumpWriter = new FrameDumpWriter();
        bool isInteractive = options.DumpFramePath is null && !options.BenchmarkFirstFrame;

        IWorkbench? workbench = null;
        try
        {
            if (selectedBackend is "wayland" or "offscreen")
            {
                IWindowSurface? nativeSurface = null;
                if (selectedBackend == "offscreen")
                {
                    nativeSurface = surfaceFactory.CreateOffscreenSurface(
                        Math.Clamp(saved.WindowWidth, 640, 3840),
                        Math.Clamp(saved.WindowHeight, 420, 2160),
                        dpiScale: 1.0f);
                }
                else
                {
                    try
                    {
                        nativeSurface = surfaceFactory.CreateWaylandWindow(new WindowOptions
                        {
                            Title = AppMetadata.Current.Name,
                            AppId = "escmark",
                            LogicalWidth = Math.Clamp(saved.WindowWidth, 640, 3840),
                            LogicalHeight = Math.Clamp(saved.WindowHeight, 420, 2160),
                            MinWidth = 640,
                            MinHeight = 420,
                            UseNativeFrame = saved.UseNativeWindowFrame,
                            InitialDpiScale = predictedScale,
                        });
                    }
                    catch (InvalidOperationException) when (string.IsNullOrEmpty(options.Backend) || options.Backend == "auto")
                    {
                        nativeSurface = null;
                    }
                }

                if (nativeSurface is not null)
                {
                    var waylandKeyMapper = new WaylandKeyMapper();
                    using var hostSurface = new WaylandHostSurface(
                        nativeSurface,
                        () => workbench ??= workbenchTask.GetAwaiter().GetResult(),
                        wb => new BorderlessWindowHitTest(wb, TimeProvider.System),
                        workbenchFactory.SettingsStore,
                        imageTextureCache,
                        remoteImageCache,
                        waylandKeyMapper,
                        fontFamily,
                        fontSize,
                        isOffscreen: selectedBackend == "offscreen",
                        persistOnChanges: !options.IgnoreSavedSettings && !options.BenchmarkFirstFrame,
                        prebakedAtlasTask: prebakedAtlasTask,
                        diagramRenderer: diagramRenderer,
                        diagnosticSink: diagnosticSink);

                    using SystemThemeMonitor? themeMonitor = isInteractive
                        ? new SystemThemeMonitor(hostSurface.NotifySystemThemeChanged, nativeSurface.Wake, diagnosticSink)
                        : null;

                    IWorkbench activeWorkbench = workbench ?? workbenchTask.GetAwaiter().GetResult();
                    var eventLoop = new WaylandEventLoop(activeWorkbench, hostSurface, painter, waylandKeyMapper, effectExecutor, dumpWriter);

                    if (options.BenchmarkFirstFrame)
                    {
                        eventLoop.RenderFirstFrame();
                        double elapsedMs = (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
                        Console.WriteLine(FormattableString.Invariant($"first-frame-ms={elapsedMs:F2}"));
                        return 0;
                    }

                    if (options.DumpFramePath is { } dumpPath)
                    {
                        PrepareDumpState(activeWorkbench, options);
                        eventLoop.RenderAndDumpFrame(dumpPath);
                        return 0;
                    }

                    eventLoop.Run();
                    return 0;
                }
            }

            var keyMapper = new SdlKeyMapper();
            using var surface = new SdlWindowSurface(
                () => workbench ??= workbenchTask.GetAwaiter().GetResult(),
                wb => new BorderlessWindowHitTest(wb, TimeProvider.System),
                workbenchFactory.SettingsStore,
                imageTextureCache,
                remoteImageCache,
                fontFamily,
                fontSize,
                saved.WindowWidth,
                saved.WindowHeight,
                saved.UseNativeWindowFrame,
                hiddenForDump: options.DumpFramePath is not null,
                persistOnChanges: !options.IgnoreSavedSettings && !options.BenchmarkFirstFrame,
                prebakedAtlasTask: prebakedAtlasTask,
                diagramRenderer: diagramRenderer,
                diagnosticSink: diagnosticSink);

            using SystemThemeMonitor? sdlThemeMonitor = isInteractive
                ? new SystemThemeMonitor(surface.NotifySystemThemeChanged, () => { }, diagnosticSink)
                : null;

            IWorkbench sdlWorkbench = workbench ?? workbenchTask.GetAwaiter().GetResult();
            var sdlEventLoop = new SdlEventLoop(sdlWorkbench, surface, painter, keyMapper, effectExecutor, dumpWriter);

            if (options.BenchmarkFirstFrame)
            {
                sdlEventLoop.RenderFirstFrame();
                double elapsedMs = (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
                Console.WriteLine(FormattableString.Invariant($"first-frame-ms={elapsedMs:F2}"));
                return 0;
            }

            if (options.DumpFramePath is { } sdlDumpPath)
            {
                PrepareDumpState(sdlWorkbench, options);
                sdlEventLoop.RenderAndDumpFrame(sdlDumpPath);
                return 0;
            }

            sdlEventLoop.Run();
            return 0;
        }
        finally
        {
            if (workbench is not null)
            {
                workbench.Dispose();
            }
            else if (workbenchTask.IsCompletedSuccessfully)
            {
                workbenchTask.Result.Dispose();
            }
        }
    }

    private static string ResolveBackend(CliOptions options, IWindowSurfaceFactory surfaceFactory)
    {
        if (!string.IsNullOrEmpty(options.Backend) && options.Backend != "auto")
        {
            return options.Backend;
        }

        if (options.DumpFramePath is not null
            || string.Equals(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER"), "dummy", StringComparison.OrdinalIgnoreCase))
        {
            return "offscreen";
        }

        return surfaceFactory.IsWaylandAvailable ? "wayland" : "sdl2";
    }

    private static SurfacePainter CreateSurfacePainter(ImageTextureCache imageTextureCache, IDiagramRenderer diagramRenderer)
    {
        var batch = new GpuFrameBatch(new RoundedBoxGeometry(), new TextRunRenderer(new BoxDrawingGeometry()));
        var lineRenderer = new StyledLineRenderer();
        var modalChrome = new ModalChromePainter();
        IModalPainter[] modalPainters =
        [
            new UnsavedChangesDialogPainter(modalChrome),
            new AboutDialogPainter(modalChrome),
            new ImageViewerDialogPainter(modalChrome, imageTextureCache),
            new HelpDialogPainter(modalChrome),
            new FilterListDialogPainter(modalChrome),
            new FileActionDialogPainter(modalChrome),
            new WorkspaceSearchDialogPainter(modalChrome),
        ];

        var previewPainter = new PreviewPanePainter(
            lineRenderer,
            new WelcomeScreenPainter(),
            new CodeBlockPainter(lineRenderer),
            new ImageBlockPainter(imageTextureCache),
            new DiagramBlockPainter(diagramRenderer, imageTextureCache),
            new CalloutPainter());
        var editorPainter = new EditorPanePainter(new TableFormatButtonPainter(), new EditorTableBlockPainter());

        return new SurfacePainter(
            batch,
            new TopMenuBarPainter(),
            new StatusBarPainter(),
            new PopupMenuPainter(),
            new HoverTooltipPainter(),
            new FindBarPainter(),
            new OverlayHostPainter(modalPainters),
            new FileTreePainter(),
            previewPainter,
            editorPainter,
            new TabStripPainter());
    }

    private static void PredecodeLeadingLocalImages(
        IReadOnlyList<Markdown.Abstractions.Parsing.MarkdownBlock> blocks,
        string activeFilePath,
        ImageTextureCache cache,
        bool isDarkTheme)
    {
        string? baseDir = Path.GetDirectoryName(activeFilePath);
        if (string.IsNullOrEmpty(baseDir))
        {
            return;
        }

        int blockLimit = Math.Min(blocks.Count, 25);
        for (int i = 0; i < blockLimit; i++)
        {
            if (blocks[i] is not Markdown.Abstractions.Parsing.MarkdownBlock.Image img)
            {
                continue;
            }

            string src = isDarkTheme ? (img.DarkSource ?? img.Source) : (img.LightSource ?? img.Source);
            if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                string resolved = Path.GetFullPath(Path.Combine(baseDir, src));
                if (File.Exists(resolved))
                {
                    cache.Predecode(resolved);
                    return;
                }
            }
            catch (ArgumentException)
            {
            }
        }
    }

    private static void PrepareDumpState(IWorkbench workbench, CliOptions options)
    {
        if (options.DumpUnsaved)
        {
            workbench.Dispatch(new InputEvent.KeyPressed { Key = KeyCode.I, Modifiers = KeyModifiers.None });
            workbench.Dispatch(new InputEvent.TextEntered { Text = " " });
            workbench.RequestQuit(force: false);
        }
        else if (options.DumpAbout)
        {
            workbench.Execute(new DialogCommand.ShowAbout());
        }
        else if (options.DumpImage)
        {
            workbench.Execute(new DialogCommand.ShowImageViewer());
        }
        else if (options.DumpFindQuery is { } findQuery)
        {
            workbench.Execute(new ViewCommand.Find());
            workbench.Dispatch(new InputEvent.TextEntered { Text = findQuery });
        }
        else if (options.DumpHelp)
        {
            workbench.Execute(new DialogCommand.ShowHelp());
        }
        else if (options.DumpOpenMenu is { } menuIdx
                 && menuIdx >= 0
                 && menuIdx < workbench.Chrome.Snapshot.MenuHeaders.Count)
        {
            PaneRect header = workbench.Chrome.Snapshot.MenuHeaders[menuIdx].Bounds;
            workbench.Dispatch(new InputEvent.PointerDown { X = header.X + 4, Y = header.Y + 4, ClickCount = 1, Modifiers = KeyModifiers.None });
        }
        else if (options.DumpScenario is { Length: > 0 } scenario)
        {
            ApplyDumpScenario(workbench, scenario);
        }
    }

    private static void ApplyDumpScenario(IWorkbench workbench, string scenario)
    {
        if (string.Equals(scenario, "table-cell-select", StringComparison.OrdinalIgnoreCase))
        {
            workbench.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.Preview });
            var layout = workbench.Document.Layout;
            int line1 = -1;
            for (int i = 0; i + 1 < layout.Lines.Count; i++)
            {
                string t1 = layout.Lines[i].ExtractPlainText();
                string t2 = layout.Lines[i + 1].ExtractPlainText();
                if (t1.Contains("Proportional", StringComparison.Ordinal)
                    && t1.Contains("0.4 ms", StringComparison.Ordinal)
                    && t2.Contains('│'))
                {
                    line1 = i;
                    break;
                }
            }

            if (line1 >= 0)
            {
                string text1 = layout.Lines[line1].ExtractPlainText();
                int colStart = text1.IndexOf("Proportional", StringComparison.Ordinal);
                int borderBefore = text1.LastIndexOf('│', colStart);
                int borderAfter = text1.IndexOf('│', colStart);
                int endCol2 = Math.Min(borderAfter - 2, borderBefore + 24);

                int previewTopY = workbench.Layout.PreviewRect.Y + workbench.Layout.DocumentHeaderHeightPx + workbench.Layout.PanePaddingY;
                int desiredY = workbench.Layout.PreviewRect.Y + 260;
                for (int step = 0; step < 30; step++)
                {
                    int curY = previewTopY + workbench.Preview.LineMetrics.GetLineTopY(line1) - workbench.Preview.ScrollOffsetPx;
                    if (curY <= desiredY)
                    {
                        break;
                    }

                    workbench.Dispatch(new InputEvent.MouseWheel
                    {
                        X = workbench.Layout.PreviewRect.X + 100,
                        Y = workbench.Layout.PreviewRect.Y + 100,
                        DeltaLines = -3f,
                        DeltaHorizontalLines = 0f,
                        Modifiers = KeyModifiers.None,
                    });
                }

                int textStartX = workbench.Layout.PreviewContentOriginX + workbench.Layout.PreviewTextStartOffsetPx;
                int cellW = workbench.Preview.LineMetrics.GetLineCellWidth(line1);
                int y1 = previewTopY + workbench.Preview.LineMetrics.GetLineTopY(line1) + 4 - workbench.Preview.ScrollOffsetPx;
                int y2 = previewTopY + workbench.Preview.LineMetrics.GetLineTopY(line1 + 1) + 4 - workbench.Preview.ScrollOffsetPx;
                int x1 = textStartX + (colStart * cellW);
                int x2 = textStartX + (endCol2 * cellW);
                workbench.Dispatch(new InputEvent.PointerDown { X = x1, Y = y1, ClickCount = 1, Modifiers = KeyModifiers.None });
                workbench.Dispatch(new InputEvent.PointerMoved { X = x2, Y = y2, PrimaryButtonHeld = true });
                workbench.Dispatch(new InputEvent.PointerUp { X = x2, Y = y2 });
            }
        }
        else if (string.Equals(scenario, "split-sync", StringComparison.OrdinalIgnoreCase))
        {
            workbench.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal });
            var layout = workbench.Document.Layout;
            for (int i = 0; i < layout.Lines.Count; i++)
            {
                string t = layout.Lines[i].ExtractPlainText();
                int idx = t.IndexOf("native", StringComparison.Ordinal);
                if (idx >= 0)
                {
                    int previewTopY = workbench.Layout.PreviewRect.Y + workbench.Layout.DocumentHeaderHeightPx + workbench.Layout.PanePaddingY;
                    int textStartX = workbench.Layout.PreviewContentOriginX + workbench.Layout.PreviewTextStartOffsetPx;
                    int cellW = workbench.Preview.LineMetrics.GetLineCellWidth(i);
                    int y = previewTopY + workbench.Preview.LineMetrics.GetLineTopY(i) + 4 - workbench.Preview.ScrollOffsetPx;
                    int x = textStartX + ((idx + 2) * cellW);
                    workbench.Dispatch(new InputEvent.PointerDown { X = x, Y = y, ClickCount = 2, Modifiers = KeyModifiers.None });
                    workbench.Dispatch(new InputEvent.PointerUp { X = x, Y = y });
                    break;
                }
            }
        }
        else if (string.Equals(scenario, "outline", StringComparison.OrdinalIgnoreCase))
        {
            workbench.Execute(new ViewCommand.SetSidebarTab { Tab = EscMark.Workbench.Abstractions.Views.Workspace.SidebarTab.Outline });
        }
        else if (string.Equals(scenario, "find-replace", StringComparison.OrdinalIgnoreCase))
        {
            workbench.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal });
            workbench.Execute(new ViewCommand.FindAndReplace());
            workbench.Dispatch(new InputEvent.TextEntered { Text = "EscMark" });
        }
        else if (string.Equals(scenario, "workspace-search", StringComparison.OrdinalIgnoreCase))
        {
            workbench.Execute(new ViewCommand.SearchWorkspace());
            workbench.Dispatch(new InputEvent.TextEntered { Text = "Mermaid" });
        }
    }

    private static int RunHeadlessExport(
        CliOptions options,
        IWorkbenchFactory workbenchFactory,
        IDiagramRenderer diagramRenderer,
        IDiagnosticSink diagnosticSink,
        WorkbenchSettings settings,
        string? initialTheme)
    {
        if (string.IsNullOrWhiteSpace(options.TargetPath))
        {
            Console.Error.WriteLine("Export requires a target Markdown file path.");
            return 2;
        }

        using IWorkbench workbench = workbenchFactory.Open(
            options.TargetPath,
            settings,
            initialTheme,
            options.MaxFileSizeBytes,
            deferInitialLayout: true);

        if (!workbench.Document.HasOpenDocument)
        {
            Console.Error.WriteLine($"Could not open Markdown document '{options.TargetPath}'.");
            return 1;
        }

        IMarkdownDocument doc = workbench.Document.MarkdownDocument;
        ColorPalette palette = workbench.Appearance.Palette;
        RgbaColor bg = palette[ColorSlot.Background];
        bool isDark = ((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) < 128_000;
        string title = workbench.Document.ActiveFile is { } activeFile
            ? Path.GetFileNameWithoutExtension(activeFile.FullPath)
            : "Untitled";

        if (options.ExportHtmlPath is { } htmlPath)
        {
            var htmlExporter = new HtmlDocumentExporter(diagnosticSink);
            if (!htmlExporter.Export(doc, diagramRenderer, palette, title, isDark, htmlPath, out string? error))
            {
                Console.Error.WriteLine(error ?? "HTML export failed.");
                return 1;
            }
        }

        if (options.ExportPdfPath is { } pdfPath)
        {
            var pdfExporter = new CairoPdfExporter(diagnosticSink);
            if (!pdfExporter.Export(doc, diagramRenderer, palette, isDarkTheme: false, pdfPath, out string? error))
            {
                Console.Error.WriteLine(error ?? "PDF export failed.");
                return 1;
            }
        }

        return 0;
    }
}
