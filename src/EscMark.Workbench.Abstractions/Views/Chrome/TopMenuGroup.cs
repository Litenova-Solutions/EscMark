namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// A top-level menu bar heading and its dropdown items.
/// </summary>
public sealed class TopMenuGroup
{
    /// <summary>Top-level label shown in the menu bar.</summary>
    public required string Title { get; init; }

    /// <summary>Ordered entries in the dropdown panel.</summary>
    public required IReadOnlyList<MenuItemEntry> Items { get; init; }
}
