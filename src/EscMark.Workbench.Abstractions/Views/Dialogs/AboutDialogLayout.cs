using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Shared physical-pixel geometry for the centered <c>Help -> About EscMark</c> modal dialog.
/// </summary>
public sealed class AboutDialogLayout
{
    /// <summary>Outer modal bounding rectangle.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Bounding rectangle of the Copy Info button.</summary>
    public required PaneRect CopyInfoButton { get; init; }

    /// <summary>Bounding rectangle of the Close button.</summary>
    public required PaneRect CloseButton { get; init; }

    /// <summary>Returns the dialog button under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    public AboutDialogButton? HitTestButton(int x, int y)
    {
        if (CopyInfoButton.Contains(x, y))
        {
            return AboutDialogButton.CopyInfo;
        }

        if (CloseButton.Contains(x, y))
        {
            return AboutDialogButton.Close;
        }

        return null;
    }
}
