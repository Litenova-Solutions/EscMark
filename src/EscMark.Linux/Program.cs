using EscMark.Linux.Abstractions;
using EscMark.Linux.Chrome;
using EscMark.Linux.Dialogs;
using EscMark.Linux.Finding;
using EscMark.Linux.Graphics;
using EscMark.Linux.Imaging;
using EscMark.Linux.Panes;
using EscMark.Linux.Rendering;
using EscMark.Linux.Theming;
using EscMark.Linux.Windowing;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;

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
        IFileSystem fileSystem = WorkbenchFactory.CreateDefaultFileSystem();
        IEnvironment environment = WorkbenchFactory.CreateDefaultEnvironment();
        var konsoleDiscovery = new KonsoleProfileDiscovery(fileSystem, environment);
        KonsoleProfileSettings konsole = konsoleDiscovery.Discover();
        var konsoleReader = new KonsoleThemeReader(fileSystem);
        ThemeId? defaultHostTheme = !string.IsNullOrWhiteSpace(konsole.ColorSchemePath)
            ? new ThemeId.ExternalFile { FilePath = konsole.ColorSchemePath }
            : null;

        IMarkdownDocumentFactory markdownDocuments = MarkdownDocumentFactory.CreateDefault();
        var imageDecoder = new SimdImageDecoder();
        var imageSizeReader = new ImageSizeReader(imageDecoder);
        IWorkbenchFactory workbenchFactory = WorkbenchFactory.CreateDefault(
            markdownDocuments,
            extraThemeReaders: [konsoleReader],
            defaultHostTheme: defaultHostTheme,
            imageSizeReader: imageSizeReader);

        var cliParser = new CliOptionsParser(workbenchFactory.StyleParser, workbenchFactory.ViewModeParser);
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

        WorkbenchSettings saved = workbenchFactory.SettingsStore.Load();
        if (options.Style is { } styleOverride)
        {
            saved = saved.With(style: styleOverride);
        }

        if (options.ViewMode is { } requestedView)
        {
            saved = saved.With(viewMode: requestedView);
        }

        string? initialTheme = options.Theme ?? saved.Theme;
        string fontFamily = options.FontFamily ?? konsole.FontFamily ?? "monospace";
        int fontSize = WorkbenchMetrics.ClampFontSizePoints(options.FontSizePoints ?? konsole.FontSizePoints ?? saved.FontSizePoints);
        float predictedScale = string.Equals(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER"), "dummy", StringComparison.OrdinalIgnoreCase)
            ? 1.0f
            : new Interop.FontPathCache().LoadCachedDpiScale();
        int predictedPixelSize = Math.Max(10, (int)MathF.Round(fontSize * (96f / 72f) * predictedScale));

        var imageTextureCache = new ImageTextureCache(imageDecoder);

        // Overlap document loading, Markdown parsing, image pre-decoding, FreeType init, and CPU atlas pre-baking with SDL2/GPU context startup.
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
                PredecodeLeadingLocalImages(blocks, activeFile.FullPath, imageTextureCache);
            }

            return opened;
        });

        Task<Typography.PrebakedAtlas> prebakedAtlasTask = Task.Run(
            () => Typography.PrebakedAtlas.Bake(fontFamily, predictedPixelSize, new Typography.SdfIconRasterizer()));

        SurfacePainter painter = CreateSurfacePainter(imageTextureCache);
        var effectExecutor = new HostEffectExecutor();
        var keyMapper = new SdlKeyMapper();
        var dumpWriter = new FrameDumpWriter();

        IWorkbench? workbench = null;
        try
        {
            using var surface = new SdlWindowSurface(
                () => workbench ??= workbenchTask.GetAwaiter().GetResult(),
                wb => new BorderlessWindowHitTest(wb, TimeProvider.System),
                workbenchFactory.SettingsStore,
                imageTextureCache,
                fontFamily,
                fontSize,
                saved.WindowWidth,
                saved.WindowHeight,
                saved.UseNativeWindowFrame,
                hiddenForDump: options.DumpFramePath is not null,
                prebakedAtlasTask: prebakedAtlasTask);

            IWorkbench activeWorkbench = workbench ?? workbenchTask.GetAwaiter().GetResult();
            var eventLoop = new SdlEventLoop(activeWorkbench, surface, painter, keyMapper, effectExecutor, dumpWriter);

            if (options.DumpFramePath is { } dumpPath)
            {
                PrepareDumpState(activeWorkbench, options);
                eventLoop.RenderAndDumpFrame(dumpPath);
                return 0;
            }

            eventLoop.Run();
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

    private static SurfacePainter CreateSurfacePainter(ImageTextureCache imageTextureCache)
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
        ];

        return new SurfacePainter(
            batch,
            new TopMenuBarPainter(),
            new StatusBarPainter(),
            new PopupMenuPainter(),
            new HoverTooltipPainter(),
            new FindBarPainter(),
            new OverlayHostPainter(modalPainters),
            new FileTreePainter(),
            new PreviewPanePainter(lineRenderer, new WelcomeScreenPainter(), new CodeBlockPainter(lineRenderer), new ImageBlockPainter(imageTextureCache)),
            new EditorPanePainter(new TableFormatButtonPainter(), new EditorTableBlockPainter()));
    }

    private static void PredecodeLeadingLocalImages(
        IReadOnlyList<Markdown.Abstractions.Parsing.MarkdownBlock> blocks,
        string activeFilePath,
        ImageTextureCache cache)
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

            string src = img.Source;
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
    }
}
