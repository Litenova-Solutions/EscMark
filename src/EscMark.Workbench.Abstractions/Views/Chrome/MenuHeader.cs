using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Pairs a top-level menu group with its typed identifier and computed header hit-test bounds.
/// </summary>
public sealed class MenuHeader
{
    /// <summary>Typed identifier of the top-level menu group.</summary>
    public required MenuId Id { get; init; }

    /// <summary>Menu group metadata and dropdown items.</summary>
    public required TopMenuGroup Group { get; init; }

    /// <summary>Physical-pixel header hit-test rectangle.</summary>
    public required PaneRect Bounds { get; init; }
}
