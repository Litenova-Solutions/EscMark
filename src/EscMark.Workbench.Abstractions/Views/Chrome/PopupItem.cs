using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Pairs a dropdown, submenu, or popup menu entry with its index and computed hit-test rectangle.
/// </summary>
public sealed class PopupItem
{
    /// <summary>Zero-based index within its enclosing popup menu.</summary>
    public required int Index { get; init; }

    /// <summary>Menu entry metadata and command.</summary>
    public required MenuItemEntry Entry { get; init; }

    /// <summary>Physical-pixel hit-test rectangle for this row.</summary>
    public required PaneRect Bounds { get; init; }
}
