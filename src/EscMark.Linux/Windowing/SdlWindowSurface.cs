using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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

namespace EscMark.Linux.Windowing;

/// <summary>
/// Owns the native SDL2 window, renderer, FreeType font set, glyph atlas, cursor manager, and borderless hit-test callback.
/// </summary>
internal sealed unsafe class SdlWindowSurface : IWindowHost, IDisposable
{
    private readonly IWorkbench _workbench;
    private readonly BorderlessWindowHitTest _hitTest;
    private readonly ISettingsStore _settingsStore;
    private readonly ImageTextureCache _imageTextureCache;
    private readonly RemoteImageCache _remoteImageCache;
    private readonly IDiagramRenderer _diagramRenderer;
    private readonly IDiagnosticSink? _diagnosticSink;
    private readonly NativeFileDialogHost _fileDialogs;
    private readonly HtmlDocumentExporter _htmlExporter;
    private readonly CairoPdfExporter _pdfExporter;
    private readonly string _fontFamily;
    private readonly int _defaultFontSizePoints;
    private readonly bool _persistOnChanges;
    private readonly SdlCursorHost _cursorManager;

    private int _pendingSystemTheme = -1;
    private GCHandle _selfHandle;
    private nint _window;
    private nint _renderer;
    private IRenderTarget? _renderTarget;
    private uint _imageReadyEventType = SdlBindings.EventInvalid;
    private FontSet? _fonts;
    private GlyphAtlas? _atlas;
    private int _fontSizePoints;
    private float _dpiScale = 1.0f;
    private bool _closeRequested;
    private bool _disposed;

    /// <summary>Initializes an SDL2 desktop window surface bound to <paramref name="workbench"/>.</summary>
    public SdlWindowSurface(
        IWorkbench workbench,
        BorderlessWindowHitTest hitTest,
        ISettingsStore settingsStore,
        ImageTextureCache imageTextureCache,
        RemoteImageCache remoteImageCache,
        string fontFamily,
        int fontSizePoints,
        int initialWidth,
        int initialHeight,
        bool hiddenForDump = false)
        : this(
            () => workbench,
            wb => hitTest,
            settingsStore,
            imageTextureCache,
            remoteImageCache,
            fontFamily,
            fontSizePoints,
            initialWidth,
            initialHeight,
            workbench.Appearance.UseNativeWindowFrame,
            hiddenForDump,
            prebakedAtlasTask: null)
    {
    }

    /// <summary>
    /// Initializes SDL2 on the main thread while concurrently awaiting pre-started workbench and pre-baked atlas tasks.
    /// </summary>
    public SdlWindowSurface(
        Func<IWorkbench> resolveWorkbench,
        Func<IWorkbench, BorderlessWindowHitTest> createHitTest,
        ISettingsStore settingsStore,
        ImageTextureCache imageTextureCache,
        RemoteImageCache remoteImageCache,
        string fontFamily,
        int fontSizePoints,
        int initialWidth,
        int initialHeight,
        bool useNativeWindowFrame,
        bool hiddenForDump,
        bool persistOnChanges = true,
        Task<PrebakedAtlas>? prebakedAtlasTask = null,
        IDiagramRenderer? diagramRenderer = null,
        IDiagnosticSink? diagnosticSink = null)
    {
        ArgumentNullException.ThrowIfNull(resolveWorkbench);
        ArgumentNullException.ThrowIfNull(createHitTest);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(imageTextureCache);
        ArgumentNullException.ThrowIfNull(remoteImageCache);
        ArgumentException.ThrowIfNullOrWhiteSpace(fontFamily);

        _settingsStore = settingsStore;
        _imageTextureCache = imageTextureCache;
        _remoteImageCache = remoteImageCache;
        _diagramRenderer = diagramRenderer ?? Diagrams.DiagramRendererFactory.CreateDefault();
        _diagnosticSink = diagnosticSink;
        _fileDialogs = new NativeFileDialogHost(NotifyImageDecoded, _diagnosticSink);
        _htmlExporter = new HtmlDocumentExporter(_diagnosticSink);
        _pdfExporter = new CairoPdfExporter(_diagnosticSink);
        _fontFamily = fontFamily;
        _defaultFontSizePoints = WorkbenchMetrics.ClampFontSizePoints(fontSizePoints);
        _fontSizePoints = _defaultFontSizePoints;
        _persistOnChanges = persistOnChanges && !hiddenForDump;

        InitializeSdl(hiddenForDump, useNativeWindowFrame, initialWidth, initialHeight, out string platformBackendName);
        _renderTarget = new SdlRenderTarget(_renderer);

        _workbench = resolveWorkbench();
        _workbench.PlatformBackendName = platformBackendName;
        _hitTest = createHitTest(_workbench);

        _selfHandle = GCHandle.Alloc(this);
        ConfigureHitTest(!_workbench.Appearance.UseNativeWindowFrame);

        _imageReadyEventType = SdlBindings.RegisterEvents(1);
        _imageTextureCache.SetCompletionNotifier(NotifyImageDecoded);
        _remoteImageCache.SetCompletionNotifier(NotifyImageDecoded);
        _cursorManager = new SdlCursorHost();

        PrebakedAtlas? prebaked = prebakedAtlasTask is not null ? prebakedAtlasTask.GetAwaiter().GetResult() : null;
        RebuildTypographyAndLayout(prebaked);
        _imageTextureCache.DrainCompleted(_renderTarget);
    }

    /// <summary>Active SDL2 render target wrapper.</summary>
    public IRenderTarget RenderTarget => _renderTarget ?? throw new InvalidOperationException("SDL render target is not initialized.");

    /// <summary>Active glyph, corner mask, and icon atlas.</summary>
    public GlyphAtlas? Atlas => _atlas;

    /// <summary>Current logical-to-physical DPI scale factor.</summary>
    public float DpiScale => _dpiScale;

    /// <summary>Whether <see cref="RequestClose"/> has been called by a host effect.</summary>
    public bool CloseRequested => _closeRequested;

    /// <summary>Registered SDL2 user event type pushed when a background image decode finishes.</summary>
    public uint ImageReadyEventType => _imageReadyEventType;

    /// <summary>Thread-safe notification queued when the OS light or dark theme preference changes.</summary>
    /// <param name="isDark">Whether the OS prefers a dark appearance.</param>
    public void NotifySystemThemeChanged(bool isDark)
        => Interlocked.Exchange(ref _pendingSystemTheme, isDark ? 1 : 0);

    /// <summary>Uploads any completed background image decodes and drains completed host events on the main thread.</summary>
    public bool DrainDecodedImages()
    {
        if (_disposed || _renderTarget is null)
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

    /// <summary>Waits for all in-flight remote downloads and image decodes to finish uploading on the main thread for headless frame dumps.</summary>
    /// <param name="timeout">Maximum duration to wait for background image decoding.</param>
    public bool WaitForPendingImages(TimeSpan timeout)
    {
        if (_disposed || _renderTarget is null)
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

    /// <summary>Scales a logical SDL coordinate to physical pixels.</summary>
    /// <param name="logicalCoord">Logical pointer coordinate.</param>
    public int ScaleCoord(int logicalCoord) => (int)MathF.Round(logicalCoord * _dpiScale);

    /// <summary>Updates the edge resize cursor override for the current logical pointer position.</summary>
    /// <param name="logicalX">Logical pointer X coordinate.</param>
    /// <param name="logicalY">Logical pointer Y coordinate.</param>
    /// <param name="buttonHeld">Whether the primary mouse button is currently held.</param>
    public void UpdateEdgeCursor(int logicalX, int logicalY, bool buttonHeld)
    {
        if (buttonHeld || _workbench.Appearance.UseNativeWindowFrame)
        {
            _cursorManager.ClearEdgeOverride();
            return;
        }

        SdlBindings.GetWindowSize(_window, out int w, out int h);
        _hitTest.IsMaximized = (SdlBindings.GetWindowFlags(_window) & SdlBindings.WindowMaximized) != 0;
        _cursorManager.UpdateEdgeOverride(_hitTest.HitTestEdges(logicalX, logicalY, w, h));
    }

    /// <summary>Applies the active pointer cursor shape.</summary>
    public void ApplyCursor() => _cursorManager.Apply(_workbench.Chrome.CursorShape);

    /// <summary>Rebuilds fonts/atlas if DPI or point size changed and dispatches <see cref="InputEvent.ViewportResized"/>.</summary>
    public void RebuildTypographyAndLayout(PrebakedAtlas? prebakedAtlas = null)
    {
        SdlBindings.GetWindowSize(_window, out int winW, out int winH);
        SdlBindings.GetRendererOutputSize(_renderer, out int outW, out int outH);

        float nextScale = winW > 0 ? outW / (float)winW : 1.0f;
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
                _atlas = new GlyphAtlas(RenderTarget, prebakedAtlas);
            }
            else
            {
                prebakedAtlas?.Dispose();
                _fonts = new FontSet(_fontFamily, pixelSize, new FontconfigResolver());
                _atlas = new GlyphAtlas(RenderTarget, _fonts, new SdfIconRasterizer());
                new FontPathCache().UpdateDpiScale(_fontFamily, nextScale);
            }
        }
        else
        {
            prebakedAtlas?.Dispose();
        }

        _workbench.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = outW,
            HeightPx = outH,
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
    public void SetTitle(string title) => SdlBindings.SetWindowTitle(_window, title);

    /// <inheritdoc />
    public void Minimize() => SdlBindings.MinimizeWindow(_window);

    /// <inheritdoc />
    public void ToggleMaximize()
    {
        if ((SdlBindings.GetWindowFlags(_window) & SdlBindings.WindowMaximized) != 0)
        {
            SdlBindings.RestoreWindow(_window);
        }
        else
        {
            SdlBindings.MaximizeWindow(_window);
        }
    }

    /// <inheritdoc />
    public void RequestClose() => _closeRequested = true;

    /// <inheritdoc />
    public void SetCursor(PointerCursor cursor) => _cursorManager.Apply(cursor);

    /// <inheritdoc />
    public void SetClipboardText(string text) => SdlBindings.SetClipboardText(text);

    /// <inheritdoc />
    public string? GetClipboardText()
    {
        nint ptr = SdlBindings.GetClipboardText();
        if (ptr == 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            SdlBindings.Free(ptr);
        }
    }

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
        SdlBindings.SetWindowBordered(_window, useNativeFrame);
        SdlBindings.SetWindowResizable(_window, true);
        ConfigureHitTest(!useNativeFrame);
        if (useNativeFrame)
        {
            _cursorManager.ClearEdgeOverride();
        }
    }

    /// <inheritdoc />
    public void PersistSettings()
    {
        if (!_persistOnChanges || _window == 0)
        {
            return;
        }

        SdlBindings.GetWindowSize(_window, out int winW, out int winH);
        _settingsStore.Save(_workbench.Appearance.CaptureSettings(winW, winH, _fontSizePoints));
    }

    /// <inheritdoc />
    public void SetStatus(string message) => _workbench.IsRepaintRequired = true;

    /// <inheritdoc />
    public void DispatchPaste(string text) => _workbench.Dispatch(new InputEvent.PasteText { Text = text });

    /// <inheritdoc />
    public byte[]? GetClipboardPng()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            byte[]? wlBytes = TryReadClipboardCommand("wl-paste", ["--type", "image/png"]);
            if (wlBytes is not null)
            {
                return wlBytes;
            }
        }

        return TryReadClipboardCommand("xclip", ["-selection", "clipboard", "-t", "image/png", "-o"]);
    }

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
            _diagnosticSink?.ReportWarning(nameof(SdlWindowSurface), error);
        }
    }

    private static byte[]? TryReadClipboardCommand(string command, string[] args)
    {
        try
        {
            var startInfo = new ProcessStartInfo(command)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            for (int i = 0; i < args.Length; i++)
            {
                startInfo.ArgumentList.Add(args[i]);
            }

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            using var ms = new MemoryStream();
            Task copyTask = process.StandardOutput.BaseStream.CopyToAsync(ms);
            if (!process.WaitForExit(500))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }

                return null;
            }

            if (process.ExitCode != 0)
            {
                return null;
            }

            copyTask.GetAwaiter().GetResult();
            byte[] bytes = ms.ToArray();
            if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            {
                return bytes;
            }

            return null;
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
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
        if (_window != 0)
        {
            SdlBindings.SetWindowHitTest(_window, null, 0);
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }

        _imageTextureCache.Dispose();
        _atlas?.Dispose();
        _fonts?.Dispose();
        _cursorManager.Dispose();

        if (_renderer != 0)
        {
            SdlBindings.DestroyRenderer(_renderer);
            _renderer = 0;
        }

        if (_window != 0)
        {
            SdlBindings.DestroyWindow(_window);
            _window = 0;
        }

        SdlBindings.Quit();
    }

    private void InitializeSdl(bool hiddenForDump, bool useNativeWindowFrame, int initialWidth, int initialHeight, out string platformBackendName)
    {
        SdlBindings.SetHint("SDL_APP_ID", "escmark");
        SdlBindings.SetHint("SDL_APP_NAME", AppMetadata.Current.Name);
        SdlBindings.SetHint("SDL_VIDEO_WAYLAND_WMCLASS", "escmark");
        SdlBindings.SetHint("SDL_VIDEO_X11_WMCLASS", "escmark");
        SdlBindings.SetHint("SDL_VIDEODRIVER", Environment.GetEnvironmentVariable("SDL_VIDEODRIVER") ?? "wayland,x11");
        SdlBindings.SetHint("SDL_VIDEO_WAYLAND_ALLOW_LIBDECOR", useNativeWindowFrame ? "1" : "0");
        SdlBindings.SetHint("SDL_RENDER_SCALE_QUALITY", "0");

        if (SdlBindings.Init(SdlBindings.InitVideo) != 0)
        {
            throw new InvalidOperationException($"SDL_Init failed: {ReadSdlError()}");
        }

        platformBackendName = Marshal.PtrToStringUTF8(SdlBindings.GetCurrentVideoDriver()) switch
        {
            "wayland" => "Linux (Wayland)",
            "x11" => "Linux (X11)",
            { Length: > 0 } other => $"Linux ({other})",
            _ => "Linux",
        };

        uint windowFlags = SdlBindings.WindowResizable | SdlBindings.WindowAllowHighDpi
            | (!useNativeWindowFrame ? SdlBindings.WindowBorderless : 0u)
            | (hiddenForDump ? SdlBindings.WindowHidden : 0u);

        _window = SdlBindings.CreateWindow(
            AppMetadata.Current.Name,
            SdlBindings.WindowPosCentered,
            SdlBindings.WindowPosCentered,
            Math.Clamp(initialWidth, 640, 3840),
            Math.Clamp(initialHeight, 420, 2160),
            windowFlags);

        if (_window == 0)
        {
            throw new InvalidOperationException($"SDL_CreateWindow failed: {ReadSdlError()}");
        }

        SdlBindings.SetWindowResizable(_window, true);
        SdlBindings.SetWindowMinimumSize(_window, 640, 420);

        uint rendererFlags = hiddenForDump
            ? SdlBindings.RendererSoftware
            : SdlBindings.RendererAccelerated | SdlBindings.RendererPresentVSync;

        _renderer = SdlBindings.CreateRenderer(_window, -1, rendererFlags);
        if (_renderer == 0)
        {
            _renderer = SdlBindings.CreateRenderer(_window, -1, SdlBindings.RendererSoftware);
        }

        if (_renderer == 0)
        {
            throw new InvalidOperationException($"SDL_CreateRenderer failed: {ReadSdlError()}");
        }

        SdlBindings.SetRenderDrawBlendMode(_renderer, SdlBindings.BlendModeBlend);
        SdlBindings.StartTextInput();
    }

    private void ConfigureHitTest(bool enabled)
    {
        if (_window == 0)
        {
            return;
        }

        if (enabled && _selfHandle.IsAllocated)
        {
            SdlBindings.SetWindowHitTest(_window, &WindowHitTestCallback, GCHandle.ToIntPtr(_selfHandle));
        }
        else
        {
            SdlBindings.SetWindowHitTest(_window, null, 0);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WindowHitTestCallback(nint win, SdlBindings.SdlPoint* area, nint data)
    {
        if (data == 0 || area is null || GCHandle.FromIntPtr(data).Target is not SdlWindowSurface self)
        {
            return SdlBindings.HitTestNormal;
        }

        SdlBindings.GetWindowSize(win, out int w, out int h);
        self._hitTest.IsMaximized = (SdlBindings.GetWindowFlags(win) & SdlBindings.WindowMaximized) != 0;
        return MapHitZone(self._hitTest.HitTest(area->X, area->Y, w, h));
    }

    private static int MapHitZone(WindowHitZone zone) => zone switch
    {
        WindowHitZone.Draggable => SdlBindings.HitTestDraggable,
        WindowHitZone.ResizeTopLeft => SdlBindings.HitTestResizeTopLeft,
        WindowHitZone.ResizeTop => SdlBindings.HitTestResizeTop,
        WindowHitZone.ResizeTopRight => SdlBindings.HitTestResizeTopRight,
        WindowHitZone.ResizeRight => SdlBindings.HitTestResizeRight,
        WindowHitZone.ResizeBottomRight => SdlBindings.HitTestResizeBottomRight,
        WindowHitZone.ResizeBottom => SdlBindings.HitTestResizeBottom,
        WindowHitZone.ResizeBottomLeft => SdlBindings.HitTestResizeBottomLeft,
        WindowHitZone.ResizeLeft => SdlBindings.HitTestResizeLeft,
        _ => SdlBindings.HitTestNormal,
    };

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

    private void NotifyImageDecoded()
    {
        uint eventType = _imageReadyEventType;
        if (_disposed || eventType == SdlBindings.EventInvalid)
        {
            return;
        }

        SdlBindings.SdlEvent ev = default;
        ev.Type = eventType;
        SdlBindings.PushEvent(&ev);
    }

    private static string ReadSdlError() => Marshal.PtrToStringUTF8(SdlBindings.GetError()) ?? "unknown";
}
