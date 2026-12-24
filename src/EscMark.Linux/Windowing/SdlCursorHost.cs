using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Linux.Windowing;

/// <summary>
/// Owns creation, edge-resize selection, deduplicated application, and disposal of the 7 native SDL2 system cursors.
/// </summary>
internal sealed class SdlCursorHost : IDisposable
{
    private readonly nint[] _cursors = new nint[Enum.GetValues<PointerCursor>().Length];
    private nint _cursorSizeNwSe;
    private nint _cursorSizeNeSw;
    private nint _windowEdgeCursor;
    private nint _appliedNativeCursor;
    private bool _disposed;

    /// <summary>Creates and initializes the native SDL2 system cursors.</summary>
    public SdlCursorHost()
    {
        _cursors[(int)PointerCursor.Arrow] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorArrow);
        _cursors[(int)PointerCursor.TextBeam] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorIBeam);
        _cursors[(int)PointerCursor.Hand] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorHand);
        _cursors[(int)PointerCursor.ResizeHorizontal] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorSizeWe);
        _cursors[(int)PointerCursor.ResizeVertical] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorSizeNs);
        _cursors[(int)PointerCursor.Move] = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorSizeAll);
        _cursorSizeNwSe = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorSizeNwSe);
        _cursorSizeNeSw = SdlBindings.CreateSystemCursor(SdlBindings.SystemCursorSizeNeSw);
    }

    /// <summary>Clears any active borderless window edge resize cursor override.</summary>
    public void ClearEdgeOverride() => _windowEdgeCursor = 0;

    /// <summary>Updates the active borderless window edge resize cursor override from a <see cref="WindowHitZone"/>.</summary>
    /// <param name="zone">Evaluated hit-test zone.</param>
    public void UpdateEdgeOverride(WindowHitZone zone)
    {
        _windowEdgeCursor = zone switch
        {
            WindowHitZone.ResizeTopLeft or WindowHitZone.ResizeBottomRight => _cursorSizeNwSe,
            WindowHitZone.ResizeTopRight or WindowHitZone.ResizeBottomLeft => _cursorSizeNeSw,
            WindowHitZone.ResizeLeft or WindowHitZone.ResizeRight => _cursors[(int)PointerCursor.ResizeHorizontal],
            WindowHitZone.ResizeTop or WindowHitZone.ResizeBottom => _cursors[(int)PointerCursor.ResizeVertical],
            _ => 0,
        };
    }

    /// <summary>Applies either the edge-resize override or <paramref name="requestedCursor"/> if it differs from the current native cursor.</summary>
    /// <param name="requestedCursor">Logical cursor shape requested by the workbench session.</param>
    public void Apply(PointerCursor requestedCursor)
    {
        nint desired = _windowEdgeCursor != 0 ? _windowEdgeCursor : _cursors[(int)requestedCursor];
        if (desired == 0 || desired == _appliedNativeCursor)
        {
            return;
        }

        _appliedNativeCursor = desired;
        SdlBindings.SetCursor(desired);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (int i = 0; i < _cursors.Length; i++)
        {
            if (_cursors[i] != 0)
            {
                SdlBindings.FreeCursor(_cursors[i]);
                _cursors[i] = 0;
            }
        }

        if (_cursorSizeNwSe != 0)
        {
            SdlBindings.FreeCursor(_cursorSizeNwSe);
            _cursorSizeNwSe = 0;
        }

        if (_cursorSizeNeSw != 0)
        {
            SdlBindings.FreeCursor(_cursorSizeNeSw);
            _cursorSizeNeSw = 0;
        }
    }
}
