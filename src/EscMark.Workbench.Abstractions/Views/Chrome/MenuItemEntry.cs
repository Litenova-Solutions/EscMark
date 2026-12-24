using EscMark.Workbench.Abstractions.Commands;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// A single entry inside a top-level menu dropdown or cascading submenu.
/// </summary>
public sealed class MenuItemEntry
{
    /// <summary>Shared horizontal separator entry.</summary>
    public static MenuItemEntry Separator { get; } = new()
    {
        Label = string.Empty,
        Shortcut = string.Empty,
        Command = WorkbenchCommand.NoOp,
    };

    /// <summary>Visible action label.</summary>
    public required string Label { get; init; }

    /// <summary>Right-aligned keyboard shortcut hint.</summary>
    public required string Shortcut { get; init; }

    /// <summary>Command dispatched when clicked.</summary>
    public required WorkbenchCommand Command { get; init; }

    /// <summary>Whether to show an active checkmark next to the item.</summary>
    public bool IsChecked { get; init; }

    /// <summary>Optional cascading submenu entries opened on hover.</summary>
    public IReadOnlyList<MenuItemEntry>? SubItems { get; init; }

    /// <summary>Whether this row renders as a horizontal divider.</summary>
    public bool IsSeparator => ReferenceEquals(this, Separator);

    /// <summary>Whether this entry opens a cascading submenu.</summary>
    public bool HasSubmenu => SubItems is { Count: > 0 };
}
