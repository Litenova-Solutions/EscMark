using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Closed union describing an operation deferred until the user resolves unsaved edits.
/// </summary>
public abstract class PendingUnsavedAction
{
    /// <summary>Exit the application after resolving unsaved edits.</summary>
    public sealed class Quit : PendingUnsavedAction
    {
    }

    /// <summary>Open another markdown file after resolving unsaved edits.</summary>
    public sealed class OpenFile : PendingUnsavedAction
    {
        /// <summary>Identifier of the file to open after resolving unsaved edits.</summary>
        public required FileEntryId TargetFile { get; init; }

        /// <summary>Whether to reveal the opened file in the workspace tree.</summary>
        public required bool RevealInTree { get; init; }
    }

    /// <summary>Step backward or forward in document navigation history after resolving unsaved edits.</summary>
    public sealed class NavigateHistory : PendingUnsavedAction
    {
        /// <summary>True to navigate forward; false to navigate back.</summary>
        public required bool Forward { get; init; }
    }

    /// <summary>Close the specified document tab after resolving unsaved edits.</summary>
    public sealed class CloseTab : PendingUnsavedAction
    {
        /// <summary>Zero-based index of the tab to close.</summary>
        public required int TabIndex { get; init; }
    }
}
