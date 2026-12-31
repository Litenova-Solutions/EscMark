using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Platform;
using EscMark.Workbench.Settings;
using EscMark.Workbench.Theming;

namespace EscMark.Workbench;

/// <summary>
/// Public composition entry point for opening <see cref="IWorkbench"/> sessions against injected markdown and platform abstractions.
/// </summary>
public sealed class WorkbenchFactory : IWorkbenchFactory
{
    private readonly IMarkdownDocumentFactory _markdownDocuments;
    private readonly IDirectoryWatcherFactory _watcherFactory;
    private readonly IImageSizeReader _imageSizeReader;
    private readonly IRemoteImageStore _remoteImageStore;
    private readonly IDiagnosticSink _diagnostics;
    private readonly TimeProvider _timeProvider;
    private readonly ThemeId? _defaultHostTheme;

    /// <summary>
    /// Initializes a new workbench factory with injected markdown processing and optional host platform services.
    /// </summary>
    /// <param name="markdownDocuments">Factory creating lazy <see cref="IMarkdownDocument"/> aggregate roots.</param>
    /// <param name="fileSystem">Optional filesystem abstraction; defaults to the local OS filesystem.</param>
    /// <param name="environment">Optional environment abstraction; defaults to the local process environment.</param>
    /// <param name="watcherFactory">Optional directory watcher factory; defaults to the local OS directory watcher factory.</param>
    /// <param name="extraThemeReaders">Optional host-supplied theme readers (for example, an external terminal theme reader).</param>
    /// <param name="defaultHostTheme">Optional host-discovered default theme identifier.</param>
    /// <param name="diagnosticSink">Optional diagnostic sink for non-fatal I/O and parse errors.</param>
    /// <param name="timeProvider">Optional clock used for debouncing and feedback timers; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <param name="imageSizeReader">Optional header-only image dimension reader used for preview image layout.</param>
    /// <param name="remoteImageStore">Optional asynchronous remote HTTP/HTTPS image cache store.</param>
    public WorkbenchFactory(
        IMarkdownDocumentFactory markdownDocuments,
        IFileSystem? fileSystem = null,
        IEnvironment? environment = null,
        IDirectoryWatcherFactory? watcherFactory = null,
        IReadOnlyList<IThemeReader>? extraThemeReaders = null,
        ThemeId? defaultHostTheme = null,
        IDiagnosticSink? diagnosticSink = null,
        TimeProvider? timeProvider = null,
        IImageSizeReader? imageSizeReader = null,
        IRemoteImageStore? remoteImageStore = null)
    {
        ArgumentNullException.ThrowIfNull(markdownDocuments);

        _markdownDocuments = markdownDocuments;
        FileSystem = fileSystem ?? LocalFileSystem.Default;
        Environment = environment ?? LocalEnvironment.Default;
        _watcherFactory = watcherFactory ?? new LocalDirectoryWatcherFactory();
        _imageSizeReader = imageSizeReader ?? NullImageSizeReader.Instance;
        _remoteImageStore = remoteImageStore ?? NullRemoteImageStore.Instance;
        _diagnostics = diagnosticSink ?? NullDiagnosticSink.Instance;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _defaultHostTheme = defaultHostTheme;

        StyleParser = new UiStyleParser();
        ViewModeParser = new ViewModeParser();
        SettingsStore = new FileSettingsStore(FileSystem, Environment, StyleParser, ViewModeParser, _diagnostics);

        List<IThemeReader> readers = [new WindowsTerminalThemeReader(FileSystem, _diagnostics)];
        if (extraThemeReaders is not null)
        {
            readers.AddRange(extraThemeReaders);
        }

        ThemeResolver = new ThemeResolver(FileSystem, readers);
    }

    /// <summary>Filesystem abstraction used by workbench storage, settings, and theme loading.</summary>
    public IFileSystem FileSystem { get; }

    /// <summary>Environment abstraction used for profile directories and environment variable lookups.</summary>
    public IEnvironment Environment { get; }

    /// <summary>File-backed settings store for persisting user preferences.</summary>
    public ISettingsStore SettingsStore { get; }

    /// <summary>Parser for UI style names.</summary>
    public IUiStyleParser StyleParser { get; }

    /// <summary>Parser for view mode names and aliases.</summary>
    public IViewModeParser ViewModeParser { get; }

    /// <summary>Resolver for built-in palettes and external theme files.</summary>
    public IThemeResolver ThemeResolver { get; }

    /// <summary>Default fallback theme identifier when no preference or host theme is configured.</summary>
    public ThemeId DefaultThemeId => _defaultHostTheme ?? new ThemeId.BuiltIn { Theme = BuiltInTheme.JetBrainsRiderDark };

    /// <summary>
    /// Creates a <see cref="WorkbenchFactory"/> configured with default local OS platform services and optional host overrides.
    /// </summary>
    /// <param name="markdownDocuments">Factory creating lazy <see cref="IMarkdownDocument"/> aggregate roots.</param>
    /// <param name="extraThemeReaders">Optional host-supplied theme readers.</param>
    /// <param name="defaultHostTheme">Optional host-discovered default theme identifier.</param>
    /// <param name="diagnosticSink">Optional diagnostic sink for non-fatal I/O and parse errors.</param>
    /// <param name="timeProvider">Optional clock used for debouncing and feedback timers.</param>
    /// <param name="imageSizeReader">Optional header-only image dimension reader used for preview image layout.</param>
    /// <param name="remoteImageStore">Optional asynchronous remote HTTP/HTTPS image cache store.</param>
    public static WorkbenchFactory CreateDefault(
        IMarkdownDocumentFactory markdownDocuments,
        IReadOnlyList<IThemeReader>? extraThemeReaders = null,
        ThemeId? defaultHostTheme = null,
        IDiagnosticSink? diagnosticSink = null,
        TimeProvider? timeProvider = null,
        IImageSizeReader? imageSizeReader = null,
        IRemoteImageStore? remoteImageStore = null)
        => new(
            markdownDocuments,
            fileSystem: LocalFileSystem.Default,
            environment: LocalEnvironment.Default,
            watcherFactory: new LocalDirectoryWatcherFactory(),
            extraThemeReaders: extraThemeReaders,
            defaultHostTheme: defaultHostTheme,
            diagnosticSink: diagnosticSink,
            timeProvider: timeProvider,
            imageSizeReader: imageSizeReader,
            remoteImageStore: remoteImageStore);

    /// <summary>Returns the default local OS <see cref="IFileSystem"/> implementation for host composition roots.</summary>
    public static IFileSystem CreateDefaultFileSystem() => LocalFileSystem.Default;

    /// <summary>Returns the default local OS <see cref="IEnvironment"/> implementation for host composition roots.</summary>
    public static IEnvironment CreateDefaultEnvironment() => LocalEnvironment.Default;

    /// <summary>
    /// Opens a new <see cref="IWorkbench"/> aggregate root wired with the factory's injected markdown and platform services.
    /// </summary>
    /// <param name="targetPath">Optional initial file or workspace directory path. Pass <see langword="null"/> or empty to open the Start Page without scanning disk.</param>
    /// <param name="settings">Persisted workbench preferences.</param>
    /// <param name="initialThemeName">Optional initial active color theme name or path.</param>
    /// <param name="maxFileSizeBytes">Maximum allowed document size in bytes.</param>
    /// <param name="deferInitialLayout">When <see langword="true"/>, skips initial placeholder layout until the host dispatches <see cref="Abstractions.Input.InputEvent.ViewportResized"/>.</param>
    public IWorkbench Open(
        string? targetPath,
        WorkbenchSettings settings,
        string? initialThemeName = null,
        long maxFileSizeBytes = WorkbenchMetrics.DefaultMaxFileSizeBytes,
        bool deferInitialLayout = false)
        => new Workbench(
            targetPath,
            settings,
            initialThemeName ?? settings.Theme,
            _markdownDocuments,
            ThemeResolver,
            FileSystem,
            _watcherFactory,
            _diagnostics,
            _timeProvider,
            _imageSizeReader,
            _remoteImageStore,
            maxFileSizeBytes,
            deferInitialLayout);

    /// <summary>
    /// Assembles a complete 20-slot <see cref="ColorPalette"/> from terminal ANSI colors using EscMark's shared fallback colors and blend ratios.
    /// </summary>
    /// <param name="name">Display name of the palette.</param>
    /// <param name="filePath">Source theme file path.</param>
    /// <param name="background">Primary background color.</param>
    /// <param name="foreground">Primary foreground color.</param>
    /// <param name="red">Optional ANSI red accent override.</param>
    /// <param name="green">Optional ANSI green accent override.</param>
    /// <param name="yellow">Optional ANSI yellow accent override.</param>
    /// <param name="blue">Optional ANSI blue accent override.</param>
    /// <param name="purple">Optional ANSI purple accent override.</param>
    /// <param name="cyan">Optional ANSI cyan accent override.</param>
    /// <param name="foregroundBright">Optional bright foreground override.</param>
    /// <param name="foregroundSecondary">Optional secondary foreground override.</param>
    /// <param name="muted">Optional muted foreground override.</param>
    /// <param name="canvas">Optional outer canvas override.</param>
    /// <param name="border">Optional border color override.</param>
    /// <param name="selectionBackground">Optional selection background override.</param>
    public static ColorPalette AssemblePaletteFromAnsi(
        string name,
        string filePath,
        RgbaColor background,
        RgbaColor foreground,
        RgbaColor? red = null,
        RgbaColor? green = null,
        RgbaColor? yellow = null,
        RgbaColor? blue = null,
        RgbaColor? purple = null,
        RgbaColor? cyan = null,
        RgbaColor? foregroundBright = null,
        RgbaColor? foregroundSecondary = null,
        RgbaColor? muted = null,
        RgbaColor? canvas = null,
        RgbaColor? border = null,
        RgbaColor? selectionBackground = null)
        => ThemePaletteAssembler.Default.Assemble(new ThemePaletteAssembler.AnsiSchemeColors
        {
            Name = name,
            FilePath = filePath,
            Background = background,
            Foreground = foreground,
            Red = red,
            Green = green,
            Yellow = yellow,
            Blue = blue,
            Purple = purple,
            Cyan = cyan,
            ForegroundBright = foregroundBright,
            ForegroundSecondary = foregroundSecondary,
            Muted = muted,
            Canvas = canvas,
            Border = border,
            SelectionBackground = selectionBackground,
        });
}
