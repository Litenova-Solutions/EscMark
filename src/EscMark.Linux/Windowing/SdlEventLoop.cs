using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Interop;
using EscMark.Linux.Rendering;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Windowing;

/// <summary>
/// Pumps SDL2 events into <see cref="IWorkbench"/>, executes drained host effects, drives frame rendering, and supports screenshot dumps.
/// </summary>
internal sealed unsafe class SdlEventLoop
{
    private readonly IWorkbench _workbench;
    private readonly SdlWindowSurface _surface;
    private readonly ISurfacePainter _painter;
    private readonly IKeyMapper _keyMapper;
    private readonly IHostEffectExecutor _effectExecutor;
    private readonly FrameDumpWriter _dumpWriter;

    private bool _suppressNextTextInput;
    private bool _leftMouseDown;
    private int _lastMouseX;
    private int _lastMouseY;

    /// <summary>Creates an SDL2 event loop coordinating window surface, rendering, and effect execution.</summary>
    public SdlEventLoop(
        IWorkbench workbench,
        SdlWindowSurface surface,
        ISurfacePainter painter,
        IKeyMapper keyMapper,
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

        SdlBindings.SdlEvent ev;
        bool running = !_surface.CloseRequested;
        while (running)
        {
            int waitMs = _workbench.HasPendingTimer ? 16 : 250;
            if (SdlBindings.WaitEventTimeout(&ev, waitMs) != 0)
            {
                ProcessEvent(in ev);
                while (running && SdlBindings.PollEvent(&ev) != 0)
                {
                    ProcessEvent(in ev);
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
        RenderIfDirty();
    }

    /// <summary>Renders a single frame and writes it as a binary PPM image.</summary>
    /// <param name="ppmPath">Output PPM file path.</param>
    public void RenderAndDumpFrame(string ppmPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ppmPath);
        _surface.DrainDecodedImages();
        _workbench.IsRepaintRequired = true;
        RenderIfDirty();

        for (int pass = 0; pass < 2; pass++)
        {
            if (!_surface.WaitForPendingImages(TimeSpan.FromSeconds(5)))
            {
                break;
            }

            _workbench.IsRepaintRequired = true;
            RenderIfDirty();
        }

        _dumpWriter.WritePpm(_surface.RenderTarget, ppmPath);
    }

    private void ProcessEvent(in SdlBindings.SdlEvent ev)
    {
        if (ev.Type == _surface.ImageReadyEventType && ev.Type != SdlBindings.EventInvalid)
        {
            if (_surface.DrainDecodedImages())
            {
                _workbench.IsRepaintRequired = true;
            }

            return;
        }

        switch (ev.Type)
        {
            case SdlBindings.EventQuit:
                _workbench.RequestQuit(force: false);
                break;

            case SdlBindings.EventWindow when ev.WindowEventType is SdlBindings.WindowEventResized or SdlBindings.WindowEventSizeChanged:
                _surface.RebuildTypographyAndLayout();
                break;

            case SdlBindings.EventWindow when ev.WindowEventType == SdlBindings.WindowEventExposed:
                _workbench.IsRepaintRequired = true;
                break;

            case SdlBindings.EventKeyDown:
                HandleKeyDown(in ev);
                break;

            case SdlBindings.EventTextInput:
                HandleTextInput(in ev);
                break;

            case SdlBindings.EventMouseMotion:
                HandleMouseMotion(in ev);
                break;

            case SdlBindings.EventMouseButtonDown when ev.Button == 1:
                _leftMouseDown = true;
                _lastMouseX = ev.ButtonX;
                _lastMouseY = ev.ButtonY;
                _workbench.Dispatch(new InputEvent.PointerDown
                {
                    X = _surface.ScaleCoord(ev.ButtonX),
                    Y = _surface.ScaleCoord(ev.ButtonY),
                    ClickCount = ev.ButtonClicks,
                    Modifiers = _keyMapper.MapModifiers(SdlBindings.GetModState()),
                });
                break;

            case SdlBindings.EventMouseButtonDown when ev.Button == 3:
                _lastMouseX = ev.ButtonX;
                _lastMouseY = ev.ButtonY;
                _workbench.Dispatch(new InputEvent.SecondaryPointerDown
                {
                    X = _surface.ScaleCoord(ev.ButtonX),
                    Y = _surface.ScaleCoord(ev.ButtonY),
                });
                break;

            case SdlBindings.EventMouseButtonDown when ev.Button == 2:
                _lastMouseX = ev.ButtonX;
                _lastMouseY = ev.ButtonY;
                _workbench.Dispatch(new InputEvent.MiddlePointerDown
                {
                    X = _surface.ScaleCoord(ev.ButtonX),
                    Y = _surface.ScaleCoord(ev.ButtonY),
                });
                break;

            case SdlBindings.EventMouseButtonDown when ev.Button == 4:
                _workbench.Execute(new NavigationCommand.GoBack());
                break;

            case SdlBindings.EventMouseButtonDown when ev.Button == 5:
                _workbench.Execute(new NavigationCommand.GoForward());
                break;

            case SdlBindings.EventMouseButtonUp when ev.Button == 1:
                _leftMouseDown = false;
                _lastMouseX = ev.ButtonX;
                _lastMouseY = ev.ButtonY;
                _workbench.Dispatch(new InputEvent.PointerUp
                {
                    X = _surface.ScaleCoord(ev.ButtonX),
                    Y = _surface.ScaleCoord(ev.ButtonY),
                });
                break;

            case SdlBindings.EventMouseWheel:
                HandleMouseWheel(in ev);
                break;

            case 0x1000u:
                HandleDropFile(in ev);
                break;
        }
    }

    private void HandleMouseMotion(in SdlBindings.SdlEvent ev)
    {
        _lastMouseX = ev.MotionX;
        _lastMouseY = ev.MotionY;
        bool held = _leftMouseDown || (ev.MotionState & 1u) != 0;
        _surface.UpdateEdgeCursor(ev.MotionX, ev.MotionY, held);
        _workbench.Dispatch(new InputEvent.PointerMoved
        {
            X = _surface.ScaleCoord(ev.MotionX),
            Y = _surface.ScaleCoord(ev.MotionY),
            PrimaryButtonHeld = held,
        });
    }

    private void HandleMouseWheel(in SdlBindings.SdlEvent ev)
    {
        float deltaY = MathF.Abs(ev.WheelPreciseY) > 0.001f ? ev.WheelPreciseY : ev.WheelY;
        float deltaX = MathF.Abs(ev.WheelPreciseX) > 0.001f ? ev.WheelPreciseX : ev.WheelX;
        if (ev.WheelDirection == 1u)
        {
            deltaY = -deltaY;
            deltaX = -deltaX;
        }

        int wheelX = ev.WheelMouseX != 0 || ev.WheelMouseY != 0 ? ev.WheelMouseX : _lastMouseX;
        int wheelY = ev.WheelMouseX != 0 || ev.WheelMouseY != 0 ? ev.WheelMouseY : _lastMouseY;

        _workbench.Dispatch(new InputEvent.MouseWheel
        {
            X = _surface.ScaleCoord(wheelX),
            Y = _surface.ScaleCoord(wheelY),
            DeltaLines = deltaY,
            DeltaHorizontalLines = deltaX,
            Modifiers = _keyMapper.MapModifiers(SdlBindings.GetModState()),
        });
    }

    private void HandleKeyDown(in SdlBindings.SdlEvent ev)
    {
        _suppressNextTextInput = false;
        KeyModifiers mods = _keyMapper.MapModifiers(ev.KeyMod);
        KeyCode key = _keyMapper.MapKey(ev.KeySym, mods);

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

    private void HandleTextInput(in SdlBindings.SdlEvent ev)
    {
        if (_suppressNextTextInput)
        {
            _suppressNextTextInput = false;
            return;
        }

        if (!AcceptsTextInput())
        {
            return;
        }

        fixed (byte* textPtr = ev.TextBytes)
        {
            string? text = Marshal.PtrToStringUTF8((nint)textPtr);
            if (!string.IsNullOrEmpty(text))
            {
                _workbench.Dispatch(new InputEvent.TextEntered { Text = text });
            }
        }
    }

    private void HandleDropFile(in SdlBindings.SdlEvent ev)
    {
        nint filePtr = Unsafe.ReadUnaligned<nint>(ref Unsafe.Add(ref Unsafe.As<SdlBindings.SdlEvent, byte>(ref Unsafe.AsRef(in ev)), 8));
        if (filePtr == 0)
        {
            return;
        }

        try
        {
            string? path = Marshal.PtrToStringUTF8(filePtr);
            if (!string.IsNullOrWhiteSpace(path))
            {
                _workbench.Dispatch(new InputEvent.FilesDropped { Paths = [path] });
            }
        }
        finally
        {
            SdlBindings.Free(filePtr);
        }
    }

    private bool AcceptsTextInput()
    {
        return _workbench.Dialogs.Overlay is ActiveOverlay.FileFinder or ActiveOverlay.LinkPicker or ActiveOverlay.FileAction or ActiveOverlay.WorkspaceSearch
            || (_workbench.FindBar.IsOpen && (_workbench.FindBar.IsInputFocused || _workbench.FindBar.IsReplaceFocused))
            || _workbench.Chrome.Mode is SessionMode.EditInsert or SessionMode.Command or SessionMode.Search;
    }

    private void RenderIfDirty()
    {
        if (!_workbench.IsRepaintRequired || _surface.Atlas is null)
        {
            return;
        }

        _workbench.IsRepaintRequired = false;
        _painter.Paint(_surface.RenderTarget, _surface.Atlas, _workbench);
        _surface.RenderTarget.Present();
    }
}
