using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Document.Tabs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Documents.Tabs;
using EscMark.Workbench.Documents.Wrapping;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Domain aggregate entity owning the open document tabs, active <see cref="TextBuffer"/>,
/// <see cref="IMarkdownDocument"/>, <see cref="DocumentLayout"/>, editor wrap map,
/// saved-version dirty tracking, and edit debounce timer.
/// </summary>
internal sealed class OpenDocument : IOpenDocumentView
{
    private static readonly TimeSpan EditRecompileDebounce = TimeSpan.FromMilliseconds(45);

    private readonly IMarkdownDocumentFactory _markdownDocuments;
    private readonly EditorWrapMap _editorWrapMap;
    private readonly TimeProvider _timeProvider;
    private readonly TabStripLayoutComposer _tabStripComposer = new();
    private readonly List<DocumentTabSession> _tabs = [];
    private readonly IMarkdownDocument _emptyDocument;
    private int _activeTabIndex = -1;
    private int _untitledSequence = 1;
    private long? _pendingRecompileTimestamp;
    private IReadOnlyList<DocumentTabInfo> _tabInfos = [];
    private PaneRect _newTabButtonBounds = PaneRect.Empty;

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
        _emptyDocument = _markdownDocuments.Create(string.Empty);
    }

    private DocumentTabSession? ActiveSession =>
        _activeTabIndex >= 0 && _activeTabIndex < _tabs.Count ? _tabs[_activeTabIndex] : null;

    /// <inheritdoc />
    public FileEntryId? ActiveFile => ActiveSession?.FileId;

    /// <inheritdoc />
    public bool HasOpenDocument => ActiveSession is not null;

    /// <inheritdoc />
    public bool IsUntitled => ActiveSession?.IsUntitled ?? false;

    /// <inheritdoc />
    public IReadOnlyList<DocumentTabInfo> Tabs => _tabInfos;

    /// <inheritdoc />
    public int ActiveTabIndex => _activeTabIndex;

    /// <inheritdoc />
    public PaneRect NewTabButtonBounds => _newTabButtonBounds;

    /// <summary>Number of open document tab sessions.</summary>
    public int TabCount => _tabs.Count;

    /// <summary>Mutable internal text buffer for the active document, or <see langword="null"/> when showing the Start Page.</summary>
    public TextBuffer? Buffer => ActiveSession?.Buffer;

    /// <inheritdoc />
    public IMarkdownDocument MarkdownDocument => ActiveSession?.MarkdownDocument ?? _emptyDocument;

    /// <inheritdoc />
    public DocumentLayout Layout => ActiveSession?.Layout ?? DocumentLayout.Empty;

    /// <summary>Editor soft-wrapping map for the active document.</summary>
    public EditorWrapMap EditorWrap => _editorWrapMap;

    /// <inheritdoc />
    public bool IsDirty => ActiveSession?.IsDirty ?? false;

    /// <inheritdoc />
    public string DisplayFilePath => ActiveSession?.DisplayFilePath ?? string.Empty;

    /// <summary>Whether an edited document is waiting on the 45ms layout debounce timer.</summary>
    public bool HasPendingEdit => _pendingRecompileTimestamp is not null;

    /// <summary>Returns the tab session at <paramref name="index"/>, or <see langword="null"/> when out of range.</summary>
    public DocumentTabSession? GetTab(int index)
        => index >= 0 && index < _tabs.Count ? _tabs[index] : null;

    /// <summary>Returns the index of the open tab backed by <paramref name="fileId"/>, or <c>-1</c> if not open.</summary>
    public int FindTabIndex(FileEntryId fileId)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].FileId == fileId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Updates the formatted display path shown in pane headers and window titles.</summary>
    public void SetDisplayFilePath(string displayPath)
    {
        if (ActiveSession is { } session)
        {
            session.DisplayFilePath = displayPath ?? string.Empty;
        }
    }

    /// <summary>
    /// Opens a file-backed tab, switching to it if already open, replacing an untouched empty untitled tab,
    /// or appending a new tab otherwise. Returns <see langword="true"/> when an existing tab was reused.
    /// </summary>
    public bool OpenInTab(FileEntryId fileId, string content, string? displayFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(content);

        int existingIndex = FindTabIndex(fileId);
        if (existingIndex >= 0)
        {
            _activeTabIndex = existingIndex;
            _pendingRecompileTimestamp = null;
            _editorWrapMap.Invalidate();
            RebuildTabMetadataOnly();
            return true;
        }

        string display = displayFilePath ?? fileId.FileName;
        var buffer = new TextBuffer(content);
        IMarkdownDocument markdown = _markdownDocuments.Create(buffer.Lines);
        var session = new DocumentTabSession(fileId, fileId.FileName, display, buffer, markdown, DocumentLayout.Empty);

        if (_tabs.Count == 1 && _tabs[0].IsEmptyUntouchedUntitled)
        {
            _tabs[0] = session;
            _activeTabIndex = 0;
        }
        else
        {
            _tabs.Add(session);
            _activeTabIndex = _tabs.Count - 1;
        }

        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        RebuildTabMetadataOnly();
        return false;
    }

    /// <summary>Loads a file into the document aggregate, delegating to <see cref="OpenInTab"/>.</summary>
    public void Load(FileEntryId fileId, string content, string? displayFilePath = null)
        => OpenInTab(fileId, content, displayFilePath);

    /// <summary>Opens a fresh editable untitled document tab and makes it active.</summary>
    public DocumentTabSession OpenNewUntitled(string? initialTitle = null)
    {
        string name = string.IsNullOrWhiteSpace(initialTitle)
            ? (_untitledSequence == 1 ? "Untitled.md" : $"Untitled-{_untitledSequence}.md")
            : initialTitle;
        _untitledSequence++;

        var buffer = new TextBuffer(string.Empty);
        IMarkdownDocument markdown = _markdownDocuments.Create(buffer.Lines);
        var session = new DocumentTabSession(null, name, name, buffer, markdown, DocumentLayout.Empty);
        _tabs.Add(session);
        _activeTabIndex = _tabs.Count - 1;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        RebuildTabMetadataOnly();
        return session;
    }

    /// <summary>Assigns a saved file identity to the active tab and clears its dirty flag.</summary>
    public void AssignSavedFile(FileEntryId fileId, string displayFilePath)
    {
        if (ActiveSession is not { } session)
        {
            return;
        }

        session.FileId = fileId;
        session.DisplayFilePath = displayFilePath ?? fileId.FileName;
        session.SavedVersion = session.Buffer.Version;
        RebuildTabMetadataOnly();
    }

    /// <summary>Switches the active tab to <paramref name="index"/>.</summary>
    public bool SelectTab(int index)
    {
        if (index < 0 || index >= _tabs.Count || index == _activeTabIndex)
        {
            return false;
        }

        _activeTabIndex = index;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        RebuildTabMetadataOnly();
        return true;
    }

    /// <summary>Closes the tab at <paramref name="index"/> and updates the active tab index.</summary>
    public bool CloseTab(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return false;
        }

        _tabs.RemoveAt(index);
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();

        if (_tabs.Count == 0)
        {
            _activeTabIndex = -1;
            _tabInfos = [];
            _newTabButtonBounds = PaneRect.Empty;
            return true;
        }

        if (_activeTabIndex >= _tabs.Count)
        {
            _activeTabIndex = _tabs.Count - 1;
        }
        else if (index < _activeTabIndex)
        {
            _activeTabIndex--;
        }

        RebuildTabMetadataOnly();
        return true;
    }

    /// <summary>Saves scroll offsets and interactive Preview state into the active tab session.</summary>
    public void SaveActiveTabViewState(float previewScrollPx, float editorScrollPx, TabPreviewState? previewState)
    {
        if (ActiveSession is not { } session)
        {
            return;
        }

        session.PreviewScrollPx = previewScrollPx;
        session.EditorScrollPx = editorScrollPx;
        session.PreviewState = previewState;
    }

    /// <summary>Recomputes clickable tab strip geometry inside <paramref name="headerHostRect"/>.</summary>
    public void RecomputeTabBounds(PaneRect headerHostRect, int cellW, int cellH)
    {
        if (!HasOpenDocument)
        {
            _tabInfos = [];
            _newTabButtonBounds = PaneRect.Empty;
            return;
        }

        (_tabInfos, _newTabButtonBounds) = _tabStripComposer.Compose(_tabs, _activeTabIndex, headerHostRect, cellW, cellH);
    }

    /// <summary>Closes the active document tab and resets to the Start Page when no tabs remain.</summary>
    public void Close()
    {
        if (_activeTabIndex >= 0)
        {
            CloseTab(_activeTabIndex);
        }
    }

    /// <summary>Reloads content into the active buffer while preserving the current file identity.</summary>
    public void Reload(string content, int columns, bool useScaledHeadings = true)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (ActiveSession is not { } session)
        {
            return;
        }

        session.Buffer.LoadText(content);
        session.SavedVersion = session.Buffer.Version;
        _pendingRecompileTimestamp = null;
        _editorWrapMap.Invalidate();
        session.MarkdownDocument = _markdownDocuments.Create(session.Buffer.Lines);
        Rewrap(columns, useScaledHeadings);
        RebuildTabMetadataOnly();
    }

    /// <summary>Records the current buffer version as saved, clearing <see cref="IsDirty"/>.</summary>
    public void MarkSaved()
    {
        if (ActiveSession is { } session)
        {
            session.SavedVersion = session.Buffer.Version;
            RebuildTabMetadataOnly();
        }
    }

    /// <summary>Rebuilds the laid out Preview model for the supplied column width and heading mode.</summary>
    public void Rewrap(int columns, bool useScaledHeadings = true)
    {
        if (ActiveSession is not { } session)
        {
            return;
        }

        session.Layout = session.MarkdownDocument.CreateLayout(new DocumentLayoutOptions
        {
            MaxColumns = Math.Max(16, columns),
            UseScaledHeadings = useScaledHeadings,
        });
    }

    /// <summary>Records a buffer mutation, incrementally updates editor syntax highlighting, and schedules debounced Preview relayout.</summary>
    public void NotifyBufferEdited()
    {
        if (ActiveSession is not { } session)
        {
            return;
        }

        _pendingRecompileTimestamp = _timeProvider.GetTimestamp();
        if (session.Buffer.LastEditStartLine >= 0)
        {
            session.MarkdownDocument = session.MarkdownDocument.WithLineEdit(
                session.Buffer.Lines,
                session.Buffer.LastEditStartLine,
                session.Buffer.LastEditOldLineCount,
                session.Buffer.LastEditNewLineCount,
                session.Buffer.LastEditMayAffectTables);
        }
        else
        {
            session.MarkdownDocument = _markdownDocuments.Create(session.Buffer.Lines);
        }

        RebuildTabMetadataOnly();
    }

    /// <summary>Flushes any pending debounced Preview relayout immediately.</summary>
    public void FlushPendingRecompile(int columns, bool useScaledHeadings = true)
    {
        if (ActiveSession is null || _pendingRecompileTimestamp is null)
        {
            return;
        }

        _pendingRecompileTimestamp = null;
        Rewrap(columns, useScaledHeadings);
    }

    /// <summary>Checks the 45ms edit debounce timer and recompiles when elapsed.</summary>
    public bool TryTickPendingRecompile(int columns, bool useScaledHeadings = true)
    {
        if (ActiveSession is null || _pendingRecompileTimestamp is not long timestamp)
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
        if (ActiveSession is not { } session)
        {
            return TableFormatResult.Unchanged;
        }

        TableFormatResult result = session.MarkdownDocument.FormatTables();
        if (!result.Changed)
        {
            return result;
        }

        string formatted = string.Join('\n', result.FormattedLines);
        if (session.Buffer.ReplaceDocument(formatted))
        {
            _pendingRecompileTimestamp = null;
            session.MarkdownDocument = _markdownDocuments.Create(session.Buffer.Lines);
            Rewrap(columns, useScaledHeadings);
            RebuildTabMetadataOnly();
        }

        return result;
    }

    /// <summary>Formats a single Markdown pipe table identified by <paramref name="table"/> and recompiles when changed.</summary>
    public TableFormatResult FormatTable(EditorTableRegion table, int columns, bool useScaledHeadings = true)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (ActiveSession is not { } session)
        {
            return TableFormatResult.Unchanged;
        }

        TableFormatResult result = session.MarkdownDocument.FormatTable(table.Id);
        if (!result.Changed)
        {
            return result;
        }

        if (session.Buffer.ReplaceLineRange(table.Lines, result.FormattedLines))
        {
            _pendingRecompileTimestamp = null;
            session.MarkdownDocument = _markdownDocuments.Create(session.Buffer.Lines);
            Rewrap(columns, useScaledHeadings);
            RebuildTabMetadataOnly();
        }

        return result;
    }

    private void RebuildTabMetadataOnly()
    {
        if (_tabs.Count == 0)
        {
            _tabInfos = [];
            return;
        }

        if (_tabInfos.Count != _tabs.Count)
        {
            var infos = new DocumentTabInfo[_tabs.Count];
            for (int i = 0; i < _tabs.Count; i++)
            {
                DocumentTabSession s = _tabs[i];
                infos[i] = new DocumentTabInfo
                {
                    Index = i,
                    Title = s.Title,
                    DisplayPath = s.DisplayFilePath,
                    IsDirty = s.IsDirty,
                    IsActive = i == _activeTabIndex,
                    IsUntitled = s.IsUntitled,
                    Bounds = PaneRect.Empty,
                    CloseButtonBounds = PaneRect.Empty,
                };
            }

            _tabInfos = infos;
            return;
        }

        var updated = new DocumentTabInfo[_tabs.Count];
        for (int i = 0; i < _tabs.Count; i++)
        {
            DocumentTabSession s = _tabs[i];
            DocumentTabInfo prev = _tabInfos[i];
            updated[i] = new DocumentTabInfo
            {
                Index = i,
                Title = s.Title,
                DisplayPath = s.DisplayFilePath,
                IsDirty = s.IsDirty,
                IsActive = i == _activeTabIndex,
                IsUntitled = s.IsUntitled,
                Bounds = prev.Bounds,
                CloseButtonBounds = prev.CloseButtonBounds,
            };
        }

        _tabInfos = updated;
    }
}
