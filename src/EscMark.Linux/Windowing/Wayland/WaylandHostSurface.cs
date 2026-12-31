using System.ComponentModel;
using System.Diagnostics;
using EscMark.Diagrams.Abstractions;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Export;
using EscMark.Linux.Imaging;
using EscMark.Linux.Interop;
using EscMark.Linux.Platform;
using EscMark.Linux.Rendering;
using EscMark.Linux.Typography;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Linux.Windowing.Wayland;

/// <summary>
/// Owns an <see cref="EscMark.Wayland"/> <see cref="IWindowSurface"/> (direct Wayland SHM or offscreen SIMD),
/// <see cref="FramebufferRenderTarget"/>, FreeType font set, glyph atlas, and borderless hit-testing.
/// </summary>
internal sealed class WaylandHostSurface : IWindowHost, IWindowHitTestClassifier, IDisposable
{
    private readonly IWindowSurface _windowSurface;
    private readonly FramebufferRenderTarget _renderTarget;
    private readonly IWorkbench _workbench;
    private readonly BorderlessWindowHitTest _hitTest;
    private readonly ISettingsStore _settingsStore;
    private readonly ImageTextureCache _imageTextureCache;
    private readonly RemoteImageCache _remoteImageCache;
    private readonly WaylandKeyMapper _keyMapper;
    private readonly IDiagramRenderer _diagramRenderer;
    private readonly IDiagnosticSink? _diagnosticSink;
    private readonly NativeFileDialogHost _fileDialogs;
    private readonly HtmlDocumentExporter _htmlExporter;
    private readonly CairoPdfExporter _pdfExporter;
    private readonly string _fontFamily;
    private readonly int _defaultFontSizePoints;
    private readonly bool _persistOnChanges;
    private readonly bool _isOffscreen;

    private int _pendingSystemTheme = -1;
    private FontSet? _fonts;
    private GlyphAtlas? _atlas;
    private int _fontSizePoints;
    private float _dpiScale = 1.0f;
    private SurfaceCursor? _edgeCursorOverride;
    private bool _closeRequested;
    private bool _disposed;

    /// <summary>Creates a Wayland SHM or offscreen SIMD host surface bound to a pre-started workbench and optional pre-baked atlas.</summary>
    public WaylandHostSurface(
        IWindowSurface windowSurface,
        Func<IWorkbench> resolveWorkbench,
        Func<IWorkbench, BorderlessWindowHitTest> createHitTest,
        ISettingsStore settingsStore,
        ImageTextureCache imageTextureCache,
        RemoteImageCache remoteImageCache,
        WaylandKeyMapper keyMapper,
        string fontFamily,
        int fontSizePoints,
        bool isOffscreen,
        bool persistOnChanges = true,
        Task<PrebakedAtlas>? prebakedAtlasTask = null,
        IDiagramRenderer? diagramRenderer = null,
        IDiagnosticSink? diagnosticSink = null)
    {
        ArgumentNullException.ThrowIfNull(windowSurface);
        ArgumentNullException.ThrowIfNull(resolveWorkbench);
        ArgumentNullException.ThrowIfNull(createHitTest);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(imageTextureCache);
        ArgumentNullException.ThrowIfNull(remoteImageCache);
        ArgumentNullException.ThrowIfNull(keyMapper);
        ArgumentException.ThrowIfNullOrWhiteSpace(fontFamily);

        _windowSurface = windowSurface;
        _renderTarget = new FramebufferRenderTarget(windowSurface);
        _settingsStore = settingsStore;
        _imageTextureCache = imageTextureCache;
        _remoteImageCache = remoteImageCache;
        _keyMapper = keyMapper;
        _diagramRenderer = diagramRenderer ?? Diagrams.DiagramRendererFactory.CreateDefault();
        _diagnosticSink = diagnosticSink;
        _fileDialogs = new NativeFileDialogHost(_windowSurface.Wake, _diagnosticSink);
        _htmlExporter = new HtmlDocumentExporter(_diagnosticSink);
        _pdfExporter = new CairoPdfExporter(_diagnosticSink);
        _fontFamily = fontFamily;
        _defaultFontSizePoints = WorkbenchMetrics.ClampFontSizePoints(fontSizePoints);
        _fontSizePoints = _defaultFontSizePoints;
        _isOffscreen = isOffscreen;
        _persistOnChanges = persistOnChanges && !isOffscreen;

        _workbench = resolveWorkbench();
        _workbench.PlatformBackendName = windowSurface.BackendName;
        _hitTest = createHitTest(_workbench);

        ConfigureHitTest(!_workbench.Appearance.UseNativeWindowFrame);
        _imageTextureCache.SetCompletionNotifier(_windowSurface.Wake);
        _remoteImageCache.SetCompletionNotifier(_windowSurface.Wake);

        PrebakedAtlas? prebaked = prebakedAtlasTask is not null ? prebakedAtlasTask.GetAwaiter().GetResult() : null;
        RebuildTypographyAndLayout(prebaked);
        _imageTextureCache.DrainCompleted(_renderTarget);
    }

    /// <summary>Underlying <see cref="EscMark.Wayland"/> window surface.</summary>
    public IWindowSurface WindowSurface => _windowSurface;

    /// <summary>Active SIMD framebuffer render target.</summary>
    public IRenderTarget RenderTarget => _renderTarget;

    /// <summary>Active glyph, corner mask, and icon atlas.</summary>
    public GlyphAtlas? Atlas => _atlas;

    /// <summary>Whether <see cref="RequestClose"/> has been triggered.</summary>
    public bool CloseRequested => _closeRequested;

    /// <summary>Thread-safe notification queued when the OS light or dark theme preference changes.</summary>
    /// <param name="isDark">Whether the OS prefers a dark appearance.</param>
    public void NotifySystemThemeChanged(bool isDark)
        => Interlocked.Exchange(ref _pendingSystemTheme, isDark ? 1 : 0);

    /// <summary>Uploads any completed background image decodes and drains completed host events on the main thread.</summary>
    public bool DrainDecodedImages()
    {
        if (_disposed)
        {
            return false;
        }

        bool changed = false;
        int pendingTheme = Interlocked.Exchange(ref _pendingSystemTheme, -1);
        if (pendingTheme >= 0)
        {
            _workbench.Dispatch(new InputEvent.SystemThemeChanged { IsDark = pendingTheme == 1 });
            changed = true;
        }

        if (_fileDialogs.DrainEvents(_workbench))
        {
            changed = true;
        }

        if (_remoteImageCache.ConsumeCompletedUpdates())
        {
            _workbench.Dispatch(new InputEvent.RemoteImagesUpdated());
            changed = true;
        }

        if (_imageTextureCache.DrainCompleted(_renderTarget))
        {
            changed = true;
        }

        return changed;
    }

    /// <summary>Waits for all in-flight remote downloads and image decodes to finish uploading on the main thread.</summary>
    public bool WaitForPendingImages(TimeSpan timeout)
    {
        if (_disposed)
        {
            return false;
        }

        bool changed = false;
        if (_remoteImageCache.WaitForPendingDownloads(timeout))
        {
            _workbench.Dispatch(new InputEvent.RemoteImagesUpdated());
            changed = true;
        }

        if (_imageTextureCache.WaitForPendingUploads(_renderTarget, timeout))
        {
            changed = true;
        }

        return changed;
    }

    /// <summary>Updates the edge resize cursor override for the current physical pointer position.</summary>
    public void UpdateEdgeCursor(int physicalX, int physicalY, bool buttonHeld)
    {
        if (buttonHeld || _workbench.Appearance.UseNativeWindowFrame)
        {
            _edgeCursorOverride = null;
            return;
        }

        SurfaceSize logical = _windowSurface.LogicalSize;
        int logicalX = (int)MathF.Round(physicalX / _dpiScale);
        int logicalY = (int)MathF.Round(physicalY / _dpiScale);
        _hitTest.IsMaximized = _windowSurface.IsMaximized;
        _edgeCursorOverride = _keyMapper.MapEdgeCursor(_hitTest.HitTestEdges(logicalX, logicalY, logical.Width, logical.Height));
    }

    /// <summary>Applies the active pointer cursor shape.</summary>
    public void ApplyCursor()
    {
        SurfaceCursor desired = _edgeCursorOverride ?? _keyMapper.MapCursor(_workbench.Chrome.CursorShape);
        _windowSurface.SetCursor(desired);
    }

    /// <summary>Rebuilds fonts/atlas if DPI or point size changed and dispatches <see cref="InputEvent.ViewportResized"/>.</summary>
    public void RebuildTypographyAndLayout(PrebakedAtlas? prebakedAtlas = null)
    {
        SurfaceSize physical = _windowSurface.PhysicalSize;
        float nextScale = _windowSurface.DpiScale > 0.1f ? _windowSurface.DpiScale : 1.0f;
        int pixelSize = Math.Max(10, (int)MathF.Round(_fontSizePoints * (96f / 72f) * nextScale));

        if (_fonts is null || _fonts.PixelSize != pixelSize || MathF.Abs(nextScale - _dpiScale) > 0.01f)
        {
            _dpiScale = nextScale;
            _hitTest.SetDpiScale(nextScale);
            _atlas?.Dispose();
            _fonts?.Dispose();
            if (prebakedAtlas is not null && prebakedAtlas.Fonts.PixelSize == pixelSize)
            {
                _fonts = prebakedAtlas.Fonts;
                _atlas = new GlyphAtlas(_renderTarget, prebakedAtlas);
            }
            else
            {
                prebakedAtlas?.Dispose();
                _fonts = new FontSet(_fontFamily, pixelSize, new FontconfigResolver());
                _atlas = new GlyphAtlas(_renderTarget, _fonts, new SdfIconRasterizer());
                if (!_isOffscreen)
                {
                    new FontPathCache().UpdateDpiScale(_fontFamily, nextScale);
                }
            }
        }
        else
        {
            prebakedAtlas?.Dispose();
        }

        _workbench.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = physical.Width,
            HeightPx = physical.Height,
            CellWidthPx = _fonts.CellWidthPx,
            CellHeightPx = _fonts.CellHeightPx,
            GutterCellWidthPx = _fonts.GutterCellWidthPx,
            Heading1CellWidthPx = _fonts.GetHeadingMetrics(1).CellWidthPx,
            Heading2CellWidthPx = _fonts.GetHeadingMetrics(2).CellWidthPx,
            Heading3CellWidthPx = _fonts.GetHeadingMetrics(3).CellWidthPx,
            DpiScale = _dpiScale,
        });
    }

    /// <inheritdoc />
    public void SetTitle(string title) => _windowSurface.SetTitle(title);

    /// <inheritdoc />
    public void Minimize() => _windowSurface.Minimize();

    /// <inheritdoc />
    public void ToggleMaximize() => _windowSurface.ToggleMaximize();

    /// <inheritdoc />
    public void RequestClose() => _closeRequested = true;

    /// <inheritdoc />
    public void SetCursor(PointerCursor cursor)
        => _windowSurface.SetCursor(_edgeCursorOverride ?? _keyMapper.MapCursor(cursor));

    /// <inheritdoc />
    public void SetClipboardText(string text) => _windowSurface.SetClipboardText(text);

    /// <inheritdoc />
    public string? GetClipboardText() => _windowSurface.GetClipboardText();

    /// <inheritdoc />
    public void OpenExternalUrl(string url) => LaunchExternal("xdg-open", url, "open link");

    /// <inheritdoc />
    public void OpenFileInNewWindow(string filePath) => LaunchSelfWindow(filePath);

    /// <inheritdoc />
    public void ShowInFileManager(string path) => LaunchExternal("xdg-open", Path.GetDirectoryName(path) ?? path, "show file");

    /// <inheritdoc />
    public void SetPalette(ColorPalette palette) => _workbench.IsRepaintRequired = true;

    /// <inheritdoc />
    public void AdjustFontSize(int deltaPoints)
    {
        int next = WorkbenchMetrics.ClampFontSizePoints(_fontSizePoints + deltaPoints);
        if (next != _fontSizePoints)
        {
            _fontSizePoints = next;
            RebuildTypographyAndLayout();
            PersistSettings();
        }
    }

    /// <inheritdoc />
    public void ResetFontSize()
    {
        _fontSizePoints = _defaultFontSizePoints;
        RebuildTypographyAndLayout();
        PersistSettings();
    }

    /// <inheritdoc />
    public void SetNativeWindowFrame(bool useNativeFrame)
    {
        _windowSurface.SetNativeFrame(useNativeFrame);
        ConfigureHitTest(!useNativeFrame);
        if (useNativeFrame)
        {
            _edgeCursorOverride = null;
        }
    }

    /// <inheritdoc />
    public void PersistSettings()
    {
        if (!_persistOnChanges || _disposed)
        {
            return;
        }

        SurfaceSize logical = _windowSurface.LogicalSize;
        _settingsStore.Save(_workbench.Appearance.CaptureSettings(logical.Width, logical.Height, _fontSizePoints));
    }

    /// <inheritdoc />
    public void SetStatus(string message) => _workbench.IsRepaintRequired = true;

    /// <inheritdoc />
    public void DispatchPaste(string text) => _workbench.Dispatch(new InputEvent.PasteText { Text = text });

    /// <inheritdoc />
    public byte[]? GetClipboardPng() => _windowSurface.GetClipboardPng();

    /// <inheritdoc />
    public void DispatchImagePaste(byte[] pngBytes) => _workbench.Dispatch(new InputEvent.ImagePasted { PngBytes = pngBytes });

    /// <inheritdoc />
    public void RequestOpenFileDialog(string? initialDir) => _fileDialogs.RequestOpenFile(initialDir);

    /// <inheritdoc />
    public void RequestOpenFolderDialog(string? initialDir) => _fileDialogs.RequestOpenFolder(initialDir);

    /// <inheritdoc />
    public void RequestSaveFileDialog(string? initialDir, string suggestedName, ExportFormat? exportFormat)
        => _fileDialogs.RequestSaveFile(initialDir, suggestedName, exportFormat);

    /// <inheritdoc />
    public void ExportDocument(ExportFormat format, string outputPath, string title, bool isDarkTheme)
    {
        bool ok;
        string? error;
        if (format == ExportFormat.Html)
        {
            ok = _htmlExporter.Export(
                _workbench.Document.MarkdownDocument,
                _diagramRenderer,
                _workbench.Appearance.Palette,
                title,
                isDarkTheme,
                outputPath,
                out error);
            SetStatus(ok ? $"Exported HTML: {outputPath}" : (error ?? "HTML export failed."));
        }
        else
        {
            ok = _pdfExporter.Export(
                _workbench.Document.MarkdownDocument,
                _diagramRenderer,
                _workbench.Appearance.Palette,
                isDarkTheme,
                outputPath,
                out error);
            SetStatus(ok ? $"Exported PDF: {outputPath}" : (error ?? "PDF export failed."));
        }

        if (!ok && !string.IsNullOrEmpty(error))
        {
            _diagnosticSink?.ReportWarning(nameof(WaylandHostSurface), error);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _imageTextureCache.SetCompletionNotifier(null);
        _remoteImageCache.SetCompletionNotifier(null);
        _windowSurface.SetHitTestClassifier(null);
        _imageTextureCache.Dispose();
        _atlas?.Dispose();
        _fonts?.Dispose();
        _windowSurface.Dispose();
    }

    /// <inheritdoc />
    WindowHitRegion IWindowHitTestClassifier.Classify(SurfacePoint logicalPoint, SurfaceSize logicalSize)
    {
        _hitTest.IsMaximized = _windowSurface.IsMaximized;
        return _keyMapper.MapHitZone(_hitTest.HitTest(logicalPoint.X, logicalPoint.Y, logicalSize.Width, logicalSize.Height));
    }

    private void ConfigureHitTest(bool enabled)
        => _windowSurface.SetHitTestClassifier(enabled ? this : null);

    private static void LaunchSelfWindow(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        try
        {
            ProcessStartInfo startInfo = new(exePath)
            {
                UseShellExecute = false,
            };
            if (string.Equals(Path.GetFileNameWithoutExtension(exePath), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                string[] cmdArgs = Environment.GetCommandLineArgs();
                if (cmdArgs.Length > 0 && !string.IsNullOrWhiteSpace(cmdArgs[0]))
                {
                    startInfo.ArgumentList.Add(cmdArgs[0]);
                }
            }

            startInfo.ArgumentList.Add(filePath);
            Process.Start(startInfo);
        }
        catch (Win32Exception ex)
        {
            Console.Error.WriteLine($"Could not open new window: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"Could not open new window: {ex.Message}");
        }
    }

    private static void LaunchExternal(string command, string argument, string actionLabel)
    {
        try
        {
            ProcessStartInfo startInfo = new(command)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.ArgumentList.Add(argument);
            Process.Start(startInfo);
        }
        catch (Win32Exception ex)
        {
            Console.Error.WriteLine($"Could not {actionLabel}: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"Could not {actionLabel}: {ex.Message}");
        }
    }
}
