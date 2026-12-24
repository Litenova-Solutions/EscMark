using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// A clickable button positioned inside the bottom status bar, integrated titlebar, or floating Find Bar.
/// </summary>
public sealed class ChromeButton : IEquatable<ChromeButton>
{
    /// <summary>Optional short text label drawn beside the icon.</summary>
    public required string Label { get; init; }

    /// <summary>Hover hint shown in tooltips or the status strip.</summary>
    public required string Tooltip { get; init; }

    /// <summary>Optional vector icon rendered inside the button.</summary>
    public ChromeIcon? Icon { get; init; }

    /// <summary>Command executed when clicked.</summary>
    public required WorkbenchCommand Command { get; init; }

    /// <summary>Physical pixel hit-test rectangle.</summary>
    public required PaneRect Bounds { get; init; }

    /// <summary>Whether the button represents the currently active state.</summary>
    public bool IsActive { get; init; }

    /// <summary>Whether the button draws with an accented highlight (such as unsaved Save or Close).</summary>
    public bool IsAccent { get; init; }

    /// <inheritdoc />
    public bool Equals(ChromeButton? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Label, other.Label, StringComparison.Ordinal)
            && string.Equals(Tooltip, other.Tooltip, StringComparison.Ordinal)
            && Icon == other.Icon
            && Equals(Command, other.Command)
            && Bounds == other.Bounds
            && IsActive == other.IsActive
            && IsAccent == other.IsAccent;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ChromeButton other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Label, Tooltip, Icon, Command, Bounds, IsActive, IsAccent);
}
