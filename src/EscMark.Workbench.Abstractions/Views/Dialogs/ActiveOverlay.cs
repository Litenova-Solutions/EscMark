using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Closed union describing the modal overlay currently displayed above the workspace panes.
/// </summary>
public abstract class ActiveOverlay
{
    /// <summary>No modal overlay is open.</summary>
    public sealed class None : ActiveOverlay
    {
    }

    /// <summary>Keyboard shortcut reference overlay (<c>?</c>).</summary>
    public sealed class Help : ActiveOverlay
    {
    }

    /// <summary>Fuzzy file finder modal (<c>ff</c> or <c>Ctrl+P</c>).</summary>
    public sealed class FileFinder : ActiveOverlay
    {
        /// <summary>Current fuzzy search query text.</summary>
        public required string Query { get; init; }

        /// <summary>Matched workspace file identifiers.</summary>
        public required IReadOnlyList<FileEntryId> Matches { get; init; }

        /// <summary>Zero-based index of the highlighted match.</summary>
        public required int SelectedIndex { get; init; }
    }

    /// <summary>Searchable hyperlink picker modal (<c>o</c>).</summary>
    public sealed class LinkPicker : ActiveOverlay
    {
        /// <summary>Current link filter query text.</summary>
        public required string Query { get; init; }

        /// <summary>Matched document links.</summary>
        public required IReadOnlyList<DocumentLink> Matches { get; init; }

        /// <summary>Zero-based index of the highlighted link match.</summary>
        public required int SelectedIndex { get; init; }
    }

    /// <summary>File creation, rename, move, or delete confirmation dialog.</summary>
    public sealed class FileAction : ActiveOverlay
    {
        /// <summary>File operation being confirmed or configured.</summary>
        public required FileOperationKind Operation { get; init; }

        /// <summary>Dialog title text.</summary>
        public required string Title { get; init; }

        /// <summary>Dialog prompt label.</summary>
        public required string Prompt { get; init; }

        /// <summary>Current text entered in the dialog input field.</summary>
        public required string InputText { get; init; }
    }

    /// <summary>Three-button confirmation dialog shown before discarding unsaved edits on close or file switch.</summary>
    public sealed class UnsavedChanges : ActiveOverlay
    {
        /// <summary>Display name of the document with unsaved edits.</summary>
        public required string DocumentName { get; init; }

        /// <summary>Operation deferred until the user chooses an action.</summary>
        public required PendingUnsavedAction PendingAction { get; init; }

        /// <summary>Currently focused confirmation choice button.</summary>
        public UnsavedChangesChoice FocusedChoice { get; init; } = UnsavedChangesChoice.Save;
    }

    /// <summary>About EscMark modal displaying version, developer credit, and runtime details.</summary>
    public sealed class About : ActiveOverlay
    {
    }

    /// <summary>Interactive lightbox viewer for inspecting, zooming, and panning a local preview image.</summary>
    public sealed class ImageViewer : ActiveOverlay
    {
        /// <summary>Resolved absolute local file path of the displayed image.</summary>
        public required string LocalPath { get; init; }

        /// <summary>Display filename or title shown in the viewer header.</summary>
        public required string Title { get; init; }

        /// <summary>Optional Markdown alt text associated with the image.</summary>
        public required string AltText { get; init; }

        /// <summary>Optional hyperlink destination wrapping this image, or <see langword="null"/> when unlinked.</summary>
        public string? LinkTarget { get; init; }

        /// <summary>Intrinsic pixel dimensions of the image.</summary>
        public required ImageDimensions IntrinsicSize { get; init; }

        /// <summary>Zero-based index of this image among local images in the active document.</summary>
        public required int ImageIndex { get; init; }

        /// <summary>Total number of local images available for prev/next cycling in the active document.</summary>
        public required int ImageCount { get; init; }

        /// <summary>Whether the image automatically scales to fit the viewer canvas.</summary>
        public bool FitToViewport { get; init; } = true;

        /// <summary>Explicit zoom factor applied when <see cref="FitToViewport"/> is <see langword="false"/>.</summary>
        public float Zoom { get; init; } = 1.0f;

        /// <summary>Horizontal pan offset from the canvas center in physical pixels.</summary>
        public float PanX { get; init; }

        /// <summary>Vertical pan offset from the canvas center in physical pixels.</summary>
        public float PanY { get; init; }
    }

    /// <summary>Workspace-wide text search modal searching across files in the open workspace.</summary>
    public sealed class WorkspaceSearch : ActiveOverlay
    {
        /// <summary>Current workspace search query text.</summary>
        public required string Query { get; init; }

        /// <summary>Whether workspace search matching is case-sensitive.</summary>
        public bool MatchCase { get; init; }

        /// <summary>Whether workspace search interprets the query as a regular expression.</summary>
        public bool UseRegex { get; init; }

        /// <summary>Whether the current regular expression query failed to compile.</summary>
        public bool HasInvalidRegex { get; init; }

        /// <summary>Matched lines across workspace files.</summary>
        public required IReadOnlyList<WorkspaceSearchMatch> Matches { get; init; }

        /// <summary>Zero-based index of the highlighted match.</summary>
        public int SelectedIndex { get; init; }
    }
}
