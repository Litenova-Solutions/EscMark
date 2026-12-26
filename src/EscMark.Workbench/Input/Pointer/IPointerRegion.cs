using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Unified pointer region participating in a single Z-ordered chain for both click/press and hover/cursor resolution.
/// </summary>
internal interface IPointerRegion
{
    /// <summary>Attempts to handle a primary pointer press. Returns <see langword="true"/> when claimed.</summary>
    bool TryPointerDown(InputEvent.PointerDown down, out IActiveDrag? startedDrag);

    /// <summary>Attempts to handle a secondary (right-click) pointer press.</summary>
    bool TrySecondaryPointerDown(InputEvent.SecondaryPointerDown down);

    /// <summary>Attempts to handle a middle (wheel-click) pointer press.</summary>
    bool TryMiddlePointerDown(InputEvent.MiddlePointerDown down);

    /// <summary>Attempts to resolve hover state and cursor shape at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    bool TryResolveHover(int x, int y, out HoverState hover, out PointerCursor cursor);
}
