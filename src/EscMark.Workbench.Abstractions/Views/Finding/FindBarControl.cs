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
}
