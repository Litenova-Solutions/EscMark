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
}
