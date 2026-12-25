using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Documents.Wrapping;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Domain aggregate entity owning the active file identity, <see cref="TextBuffer"/>,
/// <see cref="IMarkdownDocument"/>, <see cref="DocumentLayout"/>, editor wrap map,
/// saved-version dirty tracking, and edit debounce timer.
/// </summary>
internal sealed class OpenDocument : IOpenDocumentView
{
    private static readonly TimeSpan EditRecompileDebounce = TimeSpan.FromMilliseconds(45);

    private readonly IMarkdownDocumentFactory _markdownDocuments;
    private readonly EditorWrapMap _editorWrapMap;
    private readonly TimeProvider _timeProvider;
    private TextBuffer? _buffer;
    private int _savedVersion;
    private long? _pendingRecompileTimestamp;
    private string _displayFilePath = string.Empty;

    /// <summary>Initializes an empty open document aggregate with a Markdown document factory.</summary>
    public OpenDocument(
        IMarkdownDocumentFactory markdownDocuments,
        EditorWrapMap editorWrapMap,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(markdownDocuments);
        ArgumentNullException.ThrowIfNull(editorWrapMap);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _markdownDocuments = markdownDocuments;
        _editorWrapMap = editorWrapMap;
        _timeProvider = timeProvider;
        MarkdownDocument = _markdownDocuments.Create(string.Empty);
        Layout = DocumentLayout.Empty;
    }

    /// <inheritdoc />
    public FileEntryId? ActiveFile { get; private set; }

    /// <summary>Mutable internal text buffer for the active document, or <see langword="null"/> when showing the welcome screen.</summary>
    public TextBuffer? Buffer => _buffer;

    /// <inheritdoc />
    public IMarkdownDocument MarkdownDocument { get; private set; }

    /// <inheritdoc />
    public DocumentLayout Layout { get; private set; }

    /// <summary>Editor soft-wrapping map for the active document.</summary>
    public EditorWrapMap EditorWrap => _editorWrapMap;

    /// <inheritdoc />
    public bool IsDirty => _buffer is not null && _buffer.Version != _savedVersion;

    /// <inheritdoc />
    public string DisplayFilePath => _displayFilePath;

    /// <summary>Whether an edited document is waiting on the 45ms layout debounce timer.</summary>
    public bool HasPendingEdit => _pendingRecompileTimestamp is not null;

    /// <summary>Updates the formatted display path shown in pane headers and window titles.</summary>
    public void SetDisplayFilePath(string displayPath)
        => _displayFilePath = displayPath ?? string.Empty;

    /// <summary>Loads a file into the document aggregate and parses its Markdown model.</summary>
    public void Load(FileEntryId fileId, string content, string? displayFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ActiveFile = fileId;
        _displayFilePath = displayFilePath ?? fileId.FileName;
        _buffer = new TextBuffer(content);
        _savedVersion = _buffer.Version;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        MarkdownDocument = _markdownDocuments.Create(_buffer.Lines);
    }

    /// <summary>Closes the active document and resets to the welcome screen state.</summary>
    public void Close()
    {
        ActiveFile = null;
        _displayFilePath = string.Empty;
        _buffer = null;
        _savedVersion = 0;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        MarkdownDocument = _markdownDocuments.Create(string.Empty);
        Layout = DocumentLayout.Empty;
    }

    /// <summary>Reloads content into the active buffer while preserving the current file identity.</summary>
    public void Reload(string content, int columns, bool useScaledHeadings = true)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (_buffer is null)
        {
            return;
        }

        _buffer.LoadText(content);
        _savedVersion = _buffer.Version;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        MarkdownDocument = _markdownDocuments.Create(_buffer.Lines);
        Rewrap(columns, useScaledHeadings);
    }

    /// <summary>Records the current buffer version as saved, clearing <see cref="IsDirty"/>.</summary>
    public void MarkSaved()
    {
        if (_buffer is not null)
        {
            _savedVersion = _buffer.Version;
        }
    }

    /// <summary>Rebuilds the laid out Preview model for the supplied column width and heading mode.</summary>
    public void Rewrap(int columns, bool useScaledHeadings = true)
        => Layout = MarkdownDocument.CreateLayout(new DocumentLayoutOptions
        {
            MaxColumns = Math.Max(16, columns),
            UseScaledHeadings = useScaledHeadings,
        });

    /// <summary>Records a buffer mutation, incrementally updates editor syntax highlighting, and schedules debounced Preview relayout.</summary>
    public void NotifyBufferEdited()
    {
        _pendingRecompileTimestamp = _timeProvider.GetTimestamp();
        if (_buffer is not null)
        {
            if (_buffer.LastEditStartLine >= 0)
            {
                MarkdownDocument = MarkdownDocument.WithLineEdit(
                    _buffer.Lines,
                    _buffer.LastEditStartLine,
                    _buffer.LastEditOldLineCount,
                    _buffer.LastEditNewLineCount,
                    _buffer.LastEditMayAffectTables);
            }
            else
            {
                MarkdownDocument = _markdownDocuments.Create(_buffer.Lines);
            }
        }
    }

    /// <summary>Flushes any pending debounced Preview relayout immediately.</summary>
    public void FlushPendingRecompile(int columns, bool useScaledHeadings = true)
    {
        if (_buffer is null || _pendingRecompileTimestamp is null)
        {
            return;
        }

        _pendingRecompileTimestamp = null;
        Rewrap(columns, useScaledHeadings);
    }

    /// <summary>Checks the 45ms edit debounce timer and recompiles when elapsed.</summary>
    public bool TryTickPendingRecompile(int columns, bool useScaledHeadings = true)
    {
        if (_buffer is null || _pendingRecompileTimestamp is not long timestamp)
        {
            return false;
        }

        if (_timeProvider.GetElapsedTime(timestamp) < EditRecompileDebounce)
        {
            return false;
        }

        _pendingRecompileTimestamp = null;
        Rewrap(columns, useScaledHeadings);
        return true;
    }

    /// <summary>Formats all Markdown pipe tables in the active buffer and recompiles when changed.</summary>
    public TableFormatResult FormatTables(int columns, bool useScaledHeadings = true)
    {
        if (_buffer is null)
        {
            return TableFormatResult.Unchanged;
        }

        TableFormatResult result = MarkdownDocument.FormatTables();
        if (!result.Changed)
        {
            return result;
        }

        string formatted = string.Join('\n', result.FormattedLines);
        if (_buffer.ReplaceDocument(formatted))
        {
            _pendingRecompileTimestamp = null;
            MarkdownDocument = _markdownDocuments.Create(_buffer.Lines);
            Rewrap(columns, useScaledHeadings);
        }

        return result;
    }

    /// <summary>Formats a single Markdown pipe table identified by <paramref name="table"/> and recompiles when changed.</summary>
    public TableFormatResult FormatTable(EditorTableRegion table, int columns, bool useScaledHeadings = true)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (_buffer is null)
        {
            return TableFormatResult.Unchanged;
        }

        TableFormatResult result = MarkdownDocument.FormatTable(table.Id);
        if (!result.Changed)
        {
            return result;
        }

        if (_buffer.ReplaceLineRange(table.Lines, result.FormattedLines))
        {
            _pendingRecompileTimestamp = null;
            MarkdownDocument = _markdownDocuments.Create(_buffer.Lines);
            Rewrap(columns, useScaledHeadings);
        }

        return result;
    }
}
