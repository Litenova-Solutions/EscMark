namespace EscMark.Linux.Dialogs;

/// <summary>
/// Semantic visual style categories for modal dialog action buttons.
/// </summary>
internal enum DialogButtonKind : byte
{
    /// <summary>Default neutral button styling.</summary>
    Neutral,

    /// <summary>Primary accented call-to-action button styling.</summary>
    Primary,

    /// <summary>Destructive warning button styling (such as Don't Save).</summary>
    Destructive,
}
