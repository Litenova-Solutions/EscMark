using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Read-only view of the currently open document, dirty state, parsed AST, and laid out Preview model.
/// </summary>
public interface IOpenDocumentView
{
    /// <summary>Identifier of the active file, or <see langword="null"/> when showing the welcome screen.</summary>
    FileEntryId? ActiveFile { get; }

    /// <summary>Whether the open document has unsaved edits.</summary>
    bool IsDirty { get; }

    /// <summary>Parsed Markdown document model for the active file.</summary>
    IMarkdownDocument MarkdownDocument { get; }

    /// <summary>Laid out Preview lines, code blocks, and link regions for the active viewport.</summary>
    DocumentLayout Layout { get; }

    /// <summary>Display path of the active document suitable for pane headers and titlebars.</summary>
    string DisplayFilePath { get; }
}
