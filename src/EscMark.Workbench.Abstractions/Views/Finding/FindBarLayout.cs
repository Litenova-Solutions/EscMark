using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// Shared physical-pixel geometry for the floating top-right Find Bar.
/// </summary>
public sealed class FindBarLayout
{
    /// <summary>Empty layout when the Find Bar is hidden.</summary>
    public static FindBarLayout Hidden { get; } = new()
    {
        BoxRect = PaneRect.Empty,
        InputRect = PaneRect.Empty,
        CountRect = PaneRect.Empty,
        CaseButton = PaneRect.Empty,
        PrevButton = PaneRect.Empty,
        NextButton = PaneRect.Empty,
        CloseButton = PaneRect.Empty,
    };

    /// <summary>Outer bounding rectangle of the floating Find Bar.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Bounding rectangle of the query text input field.</summary>
    public required PaneRect InputRect { get; init; }

    /// <summary>Bounding rectangle of the match count label.</summary>
    public required PaneRect CountRect { get; init; }

    /// <summary>Bounding rectangle of the case-sensitivity toggle button.</summary>
    public required PaneRect CaseButton { get; init; }

    /// <summary>Bounding rectangle of the previous-match navigation button.</summary>
    public required PaneRect PrevButton { get; init; }

    /// <summary>Bounding rectangle of the next-match navigation button.</summary>
    public required PaneRect NextButton { get; init; }

    /// <summary>Bounding rectangle of the close button.</summary>
    public required PaneRect CloseButton { get; init; }

    /// <summary>Whether the Find Bar is visible.</summary>
    public bool IsVisible => BoxRect.IsVisible;

    /// <summary>Returns the Find Bar control under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    public FindBarControl? HitTestControl(int x, int y)
    {
        if (CaseButton.Contains(x, y))
        {
            return FindBarControl.CaseToggle;
        }

        if (PrevButton.Contains(x, y))
        {
            return FindBarControl.Previous;
        }

        if (NextButton.Contains(x, y))
        {
            return FindBarControl.Next;
        }

        if (CloseButton.Contains(x, y))
        {
            return FindBarControl.Close;
        }

        return null;
    }
}
