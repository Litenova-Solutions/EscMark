namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// Interactive controls in the floating Find Bar.
/// </summary>
public enum FindBarControl : byte
{
    /// <summary>Case-sensitivity toggle button.</summary>
    CaseToggle,

    /// <summary>Move to previous match button.</summary>
    Previous,

    /// <summary>Move to next match button.</summary>
    Next,

    /// <summary>Close Find Bar button.</summary>
    Close,

    /// <summary>Regular expression mode toggle button.</summary>
    Regex,

    /// <summary>Toggle button expanding or collapsing the replace row.</summary>
    ReplaceToggle,

    /// <summary>Replace text input box.</summary>
    ReplaceInput,

    /// <summary>Replace the currently selected match button.</summary>
    ReplaceOne,

    /// <summary>Replace all matches in the document button.</summary>
    ReplaceAll,
}
