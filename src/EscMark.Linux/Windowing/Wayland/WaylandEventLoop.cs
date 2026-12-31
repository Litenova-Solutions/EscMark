using EscMark.Linux.Abstractions;
using EscMark.Linux.Rendering;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Linux.Windowing.Wayland;

/// <summary>
/// Pumps <see cref="EscMark.Wayland"/> events into <see cref="IWorkbench"/>, executes drained host effects, drives SIMD frame rendering, and supports screenshot dumps.
/// </summary>
internal sealed class WaylandEventLoop
{
    private readonly IWorkbench _workbench;
    private readonly WaylandHostSurface _surface;
    private readonly ISurfacePainter _painter;
    private readonly WaylandKeyMapper _keyMapper;
    private readonly IHostEffectExecutor _effectExecutor;
    private readonly FrameDumpWriter _dumpWriter;

    private bool _suppressNextTextInput;

    /// <summary>Creates a Wayland/offscreen event loop coordinating window surface, rendering, and effect execution.</summary>
    public WaylandEventLoop(
        IWorkbench workbench,
        WaylandHostSurface surface,
        ISurfacePainter painter,
        WaylandKeyMapper keyMapper,
        IHostEffectExecutor effectExecutor,
        FrameDumpWriter dumpWriter)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(keyMapper);
        ArgumentNullException.ThrowIfNull(effectExecutor);
        ArgumentNullException.ThrowIfNull(dumpWriter);

        _workbench = workbench;
        _surface = surface;
        _painter = painter;
        _keyMapper = keyMapper;
        _effectExecutor = effectExecutor;
        _dumpWriter = dumpWriter;
    }

    /// <summary>Runs the interactive event loop until the window closes or a quit effect is processed.</summary>
    public void Run()
    {
        _effectExecutor.Execute(_workbench.DrainEffects(), _surface);
        RenderIfDirty();

        bool running = !_surface.CloseRequested;
        while (running)
        {
            int waitMs = _workbench.HasPendingTimer ? 16 : 250;
            if (_surface.WindowSurface.WaitEvent(waitMs, out WindowEvent? ev) && ev is not null)
            {
                ProcessEvent(ev);
                while (running && _surface.WindowSurface.TryPollEvent(out WindowEvent? next) && next is not null)
                {
                    ProcessEvent(next);
                }
            }

            _workbench.Tick();
            running = _effectExecutor.Execute(_workbench.DrainEffects(), _surface) && !_surface.CloseRequested;
            if (_surface.DrainDecodedImages())
            {
                _workbench.IsRepaintRequired = true;
            }

            _surface.ApplyCursor();
            RenderIfDirty();
        }

        _surface.PersistSettings();
    }

    /// <summary>Renders and presents the first interactive frame, then returns immediately for startup latency measurement.</summary>
    public void RenderFirstFrame()
    {
        _effectExecutor.Execute(_workbench.DrainEffects(), _surface);
        _surface.DrainDecodedImages();
        _workbench.IsRepaintRequired = true;
        RenderIfDirty(ignoreFramePacing: true);
    }

    /// <summary>Renders a single frame and writes it as a binary PPM image.</summary>
    /// <param name="ppmPath">Output PPM file path.</param>
    public void RenderAndDumpFrame(string ppmPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ppmPath);
        _surface.DrainDecodedImages();
        _workbench.IsRepaintRequired = true;
        RenderIfDirty(ignoreFramePacing: true);

        for (int pass = 0; pass < 2; pass++)
        {
            if (!_surface.WaitForPendingImages(TimeSpan.FromSeconds(5)))
            {
                break;
            }

            _workbench.IsRepaintRequired = true;
            RenderIfDirty(ignoreFramePacing: true);
        }

        _dumpWriter.WritePpm(_surface.RenderTarget, ppmPath);
    }

    private void ProcessEvent(WindowEvent ev)
    {
        switch (ev)
        {
            case WindowEvent.Wakeup:
                if (_surface.DrainDecodedImages())
                {
                    _workbench.IsRepaintRequired = true;
                }

                break;

            case WindowEvent.CloseRequested:
                _workbench.RequestQuit(force: false);
                break;

            case WindowEvent.Resized:
                _surface.RebuildTypographyAndLayout();
                break;

            case WindowEvent.Exposed:
                _workbench.IsRepaintRequired = true;
                break;

            case WindowEvent.KeyDown keyDown:
                HandleKeyDown(keyDown);
                break;

            case WindowEvent.TextInput textInput:
                HandleTextInput(textInput);
                break;

            case WindowEvent.PointerMove move:
                _surface.UpdateEdgeCursor(move.X, move.Y, move.PrimaryButtonHeld);
                _workbench.Dispatch(new InputEvent.PointerMoved
                {
                    X = move.X,
                    Y = move.Y,
                    PrimaryButtonHeld = move.PrimaryButtonHeld,
                });
                break;

            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Primary:
                _workbench.Dispatch(new InputEvent.PointerDown
                {
                    X = down.X,
                    Y = down.Y,
                    ClickCount = down.ClickCount,
                    Modifiers = _keyMapper.MapModifiers(down.Modifiers),
                });
                break;

            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Secondary:
                _workbench.Dispatch(new InputEvent.SecondaryPointerDown
                {
                    X = down.X,
                    Y = down.Y,
                });
                break;

            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Middle:
                _workbench.Dispatch(new InputEvent.MiddlePointerDown
                {
                    X = down.X,
                    Y = down.Y,
                });
                break;

            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Back:
                _workbench.Execute(new NavigationCommand.GoBack());
                break;

            case WindowEvent.PointerButtonDown down when down.Button == PointerButton.Forward:
                _workbench.Execute(new NavigationCommand.GoForward());
                break;

            case WindowEvent.PointerButtonUp up when up.Button == PointerButton.Primary:
                _workbench.Dispatch(new InputEvent.PointerUp
                {
                    X = up.X,
                    Y = up.Y,
                });
                break;

            case WindowEvent.PointerWheel wheel:
                _workbench.Dispatch(new InputEvent.MouseWheel
                {
                    X = wheel.X,
                    Y = wheel.Y,
                    DeltaLines = wheel.DeltaY,
                    DeltaHorizontalLines = wheel.DeltaX,
                    Modifiers = _keyMapper.MapModifiers(wheel.Modifiers),
                });
                break;

            case WindowEvent.FilesDropped dropped when dropped.Paths.Count > 0:
                _workbench.Dispatch(new InputEvent.FilesDropped { Paths = dropped.Paths });
                break;
        }
    }

    private void HandleKeyDown(WindowEvent.KeyDown ev)
    {
        _suppressNextTextInput = false;
        KeyModifiers mods = _keyMapper.MapModifiers(ev.Modifiers);
        KeyCode key = _keyMapper.MapKey(ev.Key);

        if (mods.HasFlag(KeyModifiers.Control))
        {
            _suppressNextTextInput = true;
            if (_workbench.Dialogs.Overlay is not ActiveOverlay.ImageViewer)
            {
                if (key == KeyCode.Plus) { _surface.AdjustFontSize(1); return; }
                if (key == KeyCode.Minus) { _surface.AdjustFontSize(-1); return; }
                if (key == KeyCode.Digit0) { _surface.ResetFontSize(); return; }
            }
        }

        bool acceptedTextBefore = AcceptsTextInput();
        if (key != KeyCode.Unknown)
        {
            _workbench.Dispatch(new InputEvent.KeyPressed { Key = key, Modifiers = mods });
        }

        if (!acceptedTextBefore && AcceptsTextInput())
        {
            _suppressNextTextInput = true;
        }
    }

    private void HandleTextInput(WindowEvent.TextInput ev)
    {
        if (_suppressNextTextInput)
        {
            _suppressNextTextInput = false;
            return;
        }

        if (!AcceptsTextInput() || string.IsNullOrEmpty(ev.Text))
        {
            return;
        }

        _workbench.Dispatch(new InputEvent.TextEntered { Text = ev.Text });
    }

    private bool AcceptsTextInput()
    {
        return _workbench.Dialogs.Overlay is ActiveOverlay.FileFinder or ActiveOverlay.LinkPicker or ActiveOverlay.FileAction or ActiveOverlay.WorkspaceSearch
            || (_workbench.FindBar.IsOpen && (_workbench.FindBar.IsInputFocused || _workbench.FindBar.IsReplaceFocused))
            || _workbench.Chrome.Mode is SessionMode.EditInsert or SessionMode.Command or SessionMode.Search;
    }

    private void RenderIfDirty(bool ignoreFramePacing = false)
    {
        if (!_workbench.IsRepaintRequired || _surface.Atlas is null || (!ignoreFramePacing && _surface.WindowSurface.IsFramePending))
        {
            return;
        }

        _workbench.IsRepaintRequired = false;
        _surface.WindowSurface.PrepareFrame();
        _painter.Paint(_surface.RenderTarget, _surface.Atlas, _workbench);
        _surface.RenderTarget.Present();
    }
}
