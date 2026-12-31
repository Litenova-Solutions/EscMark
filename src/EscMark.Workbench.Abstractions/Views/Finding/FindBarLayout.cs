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
        RegexButton = PaneRect.Empty,
        ReplaceToggleButton = PaneRect.Empty,
        ReplaceInputRect = PaneRect.Empty,
        ReplaceOneButton = PaneRect.Empty,
        ReplaceAllButton = PaneRect.Empty,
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

    /// <summary>Bounding rectangle of the regular expression toggle button.</summary>
    public PaneRect RegexButton { get; init; } = PaneRect.Empty;

    /// <summary>Bounding rectangle of the replace-row toggle button.</summary>
    public PaneRect ReplaceToggleButton { get; init; } = PaneRect.Empty;

    /// <summary>Bounding rectangle of the replace text input field.</summary>
    public PaneRect ReplaceInputRect { get; init; } = PaneRect.Empty;

    /// <summary>Bounding rectangle of the replace-one action button.</summary>
    public PaneRect ReplaceOneButton { get; init; } = PaneRect.Empty;

    /// <summary>Bounding rectangle of the replace-all action button.</summary>
    public PaneRect ReplaceAllButton { get; init; } = PaneRect.Empty;

    /// <summary>Whether the replace row is currently expanded inside the Find Bar.</summary>
    public bool IsReplaceVisible { get; init; }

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

        if (RegexButton.Contains(x, y))
        {
            return FindBarControl.Regex;
        }

        if (ReplaceToggleButton.Contains(x, y))
        {
            return FindBarControl.ReplaceToggle;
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

        if (IsReplaceVisible)
        {
            if (ReplaceInputRect.Contains(x, y))
            {
                return FindBarControl.ReplaceInput;
            }

            if (ReplaceOneButton.Contains(x, y))
            {
                return FindBarControl.ReplaceOne;
            }

            if (ReplaceAllButton.Contains(x, y))
            {
                return FindBarControl.ReplaceAll;
            }
        }

        return null;
    }
}
