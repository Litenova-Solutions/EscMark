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
}
