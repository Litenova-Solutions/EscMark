namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands operating on the active document, editor buffer, or workspace files.
/// </summary>
public abstract class DocumentCommand : WorkbenchCommand
{
    /// <summary>Initializes a document command.</summary>
    protected DocumentCommand()
    {
    }

    /// <summary>Create a new markdown file in the workspace.</summary>
    public sealed class NewFile : DocumentCommand;

    /// <summary>Open the fuzzy file finder modal.</summary>
    public sealed class FindFile : DocumentCommand;

    /// <summary>Save the current document to disk.</summary>
    public sealed class Save : DocumentCommand;

    /// <summary>Reload the current document from disk.</summary>
    public sealed class Reload : DocumentCommand;

    /// <summary>Undo the last edit.</summary>
    public sealed class Undo : DocumentCommand;

    /// <summary>Redo the last undone edit.</summary>
    public sealed class Redo : DocumentCommand;

    /// <summary>Copy the active selection to the clipboard.</summary>
    public sealed class Copy : DocumentCommand;

    /// <summary>Paste clipboard text into the editor.</summary>
    public sealed class Paste : DocumentCommand;

    /// <summary>Align Markdown pipe tables in the raw editor.</summary>
    public sealed class FormatTables : DocumentCommand;

    /// <summary>Create a new untitled Markdown document tab.</summary>
    public sealed class NewUntitled : DocumentCommand;

    /// <summary>Prompt the host to open an existing Markdown file.</summary>
    public sealed class OpenFile : DocumentCommand;

    /// <summary>Prompt the host to open a workspace folder.</summary>
    public sealed class OpenFolder : DocumentCommand;

    /// <summary>Open a file from the recent files list.</summary>
    public sealed class OpenRecentFile : DocumentCommand
    {
        /// <summary>Absolute path of the recent file to open.</summary>
        public required string FilePath { get; init; }
    }

    /// <summary>Open a workspace folder from the recent folders list.</summary>
    public sealed class OpenRecentFolder : DocumentCommand
    {
        /// <summary>Absolute path of the recent folder to open.</summary>
        public required string FolderPath { get; init; }
    }

    /// <summary>Prompt the host to save the active document to a chosen path.</summary>
    public sealed class SaveAs : DocumentCommand;

    /// <summary>Close the specified tab, or the active tab when <see cref="TabIndex"/> is <see langword="null"/>.</summary>
    public sealed class CloseTab : DocumentCommand
    {
        /// <summary>Zero-based index of the tab to close, or <see langword="null"/> for the active tab.</summary>
        public int? TabIndex { get; init; }
    }

    /// <summary>Activate the tab at the given index.</summary>
    public sealed class SelectTab : DocumentCommand
    {
        /// <summary>Zero-based index of the tab to activate.</summary>
        public required int TabIndex { get; init; }
    }

    /// <summary>Activate the next open document tab.</summary>
    public sealed class NextTab : DocumentCommand;

    /// <summary>Activate the previous open document tab.</summary>
    public sealed class PreviousTab : DocumentCommand;

    /// <summary>Export the active document as standalone HTML.</summary>
    public sealed class ExportHtml : DocumentCommand;

    /// <summary>Export the active document as PDF.</summary>
    public sealed class ExportPdf : DocumentCommand;

    /// <summary>Toggle bold Markdown formatting around the active selection or caret.</summary>
    public sealed class FormatBold : DocumentCommand;

    /// <summary>Toggle italic Markdown formatting around the active selection or caret.</summary>
    public sealed class FormatItalic : DocumentCommand;

    /// <summary>Toggle inline code Markdown formatting around the active selection or caret.</summary>
    public sealed class FormatInlineCode : DocumentCommand;

    /// <summary>Insert a Markdown hyperlink template around the active selection or caret.</summary>
    public sealed class InsertLink : DocumentCommand;
}
