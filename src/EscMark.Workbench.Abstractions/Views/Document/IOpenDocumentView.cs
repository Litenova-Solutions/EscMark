using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Document.Tabs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Read-only view of the currently open document, dirty state, parsed AST, and laid out Preview model.
/// </summary>
public interface IOpenDocumentView
{
    /// <summary>Identifier of the active file, or <see langword="null"/> when showing the welcome screen.</summary>
    FileEntryId? ActiveFile { get; }

    /// <summary>Whether a document buffer is currently open (backed by a file or untitled).</summary>
    bool HasOpenDocument { get; }

    /// <summary>Whether the active document is an unsaved untitled buffer.</summary>
    bool IsUntitled { get; }

    /// <summary>Ordered metadata and layout bounds for all open document tabs.</summary>
    IReadOnlyList<DocumentTabInfo> Tabs { get; }

    /// <summary>Zero-based index of the active tab in <see cref="Tabs"/>, or <c>-1</c> when no tab is open.</summary>
    int ActiveTabIndex { get; }

    /// <summary>Physical-pixel bounding rectangle of the new-tab button in the tab strip.</summary>
    PaneRect NewTabButtonBounds { get; }

    /// <summary>Whether the open document has unsaved edits.</summary>
    bool IsDirty { get; }

    /// <summary>Parsed Markdown document model for the active file.</summary>
    IMarkdownDocument MarkdownDocument { get; }

    /// <summary>Laid out Preview lines, code blocks, and link regions for the active viewport.</summary>
    DocumentLayout Layout { get; }

    /// <summary>Display path of the active document suitable for pane headers and titlebars.</summary>
    string DisplayFilePath { get; }
}
