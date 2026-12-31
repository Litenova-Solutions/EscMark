using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Documents.Tabs;

/// <summary>
/// Per-tab snapshot holding document identity, text buffer, parsed Markdown model, laid out preview,
/// scroll positions, and interactive preview state across tab switches.
/// </summary>
internal sealed class DocumentTabSession
{
    /// <summary>Initializes a new document tab session.</summary>
    public DocumentTabSession(
        FileEntryId? fileId,
        string untitledName,
        string displayFilePath,
        TextBuffer buffer,
        IMarkdownDocument markdownDocument,
        DocumentLayout layout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(untitledName);
        ArgumentNullException.ThrowIfNull(displayFilePath);
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(markdownDocument);
        ArgumentNullException.ThrowIfNull(layout);

        FileId = fileId;
        UntitledName = untitledName;
        DisplayFilePath = displayFilePath;
        Buffer = buffer;
        SavedVersion = buffer.Version;
        MarkdownDocument = markdownDocument;
        Layout = layout;
    }

    /// <summary>Identifier of the backing file on disk, or <see langword="null"/> for an untitled tab.</summary>
    public FileEntryId? FileId { get; set; }

    /// <summary>Display name used when the tab is untitled (for example, <c>Untitled.md</c>).</summary>
    public string UntitledName { get; set; }

    /// <summary>Formatted display path shown in pane headers, tab tooltips, and window titles.</summary>
    public string DisplayFilePath { get; set; }

    /// <summary>Mutable text buffer owned by this tab.</summary>
    public TextBuffer Buffer { get; set; }

    /// <summary>Buffer version corresponding to the last saved state on disk.</summary>
    public int SavedVersion { get; set; }

    /// <summary>Lazily evaluated Markdown document model for this tab.</summary>
    public IMarkdownDocument MarkdownDocument { get; set; }

    /// <summary>Cached Preview layout for this tab.</summary>
    public DocumentLayout Layout { get; set; }

    /// <summary>Vertical scroll offset of the Preview pane for this tab in physical pixels.</summary>
    public float PreviewScrollPx { get; set; }

    /// <summary>Vertical scroll offset of the Editor pane for this tab in physical pixels.</summary>
    public float EditorScrollPx { get; set; }

    /// <summary>Saved interactive Preview state (details toggles, diagram toggles, and measured diagram sizes).</summary>
    public TabPreviewState? PreviewState { get; set; }

    /// <summary>Whether this tab has not yet been saved to a file path on disk.</summary>
    public bool IsUntitled => FileId is null;

    /// <summary>Whether the tab buffer contains unsaved edits.</summary>
    public bool IsDirty => Buffer.Version != SavedVersion;

    /// <summary>Short title suitable for display inside the document tab strip.</summary>
    public string Title => FileId is { } id ? id.FileName : UntitledName;

    /// <summary>Whether this tab is an untouched, empty untitled buffer eligible for replacement when opening a file.</summary>
    public bool IsEmptyUntouchedUntitled =>
        IsUntitled
        && !IsDirty
        && Buffer.LineCount == 1
        && Buffer.Lines[0].Length == 0;
}
