using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Workspace.Tree;

namespace EscMark.Workbench.Workspace;

/// <summary>
/// Domain aggregate root owning the workspace file tree, file operations, fuzzy matcher, document storage,
/// directory change watcher, and file tree vertical scrollbar state.
/// </summary>
internal sealed class Workspace : IWorkspaceView, IDisposable
{
    private readonly WorkspaceTree _tree;
    private readonly WorkspaceFileOperations _fileOperations;
    private readonly FuzzyPathMatcher _fuzzyMatcher;
    private readonly DocumentStorage _storage;
    private readonly IDirectoryWatcherFactory _watcherFactory;
    private readonly WorkspaceLayout _layout;
    private IDirectoryWatcher? _watcher;
    private int _externalChangeFlag;
    private float _scrollPx;
    private int _dragOffsetY;

    /// <summary>Initializes the workspace aggregate root.</summary>
    public Workspace(
        WorkspaceTree tree,
        WorkspaceFileOperations fileOperations,
        FuzzyPathMatcher fuzzyMatcher,
        DocumentStorage storage,
        IDirectoryWatcherFactory watcherFactory,
        WorkspaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(fileOperations);
        ArgumentNullException.ThrowIfNull(fuzzyMatcher);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(watcherFactory);
        ArgumentNullException.ThrowIfNull(layout);

        _tree = tree;
        _fileOperations = fileOperations;
        _fuzzyMatcher = fuzzyMatcher;
        _storage = storage;
        _watcherFactory = watcherFactory;
        _layout = layout;
    }

    /// <summary>Underlying directory tree model.</summary>
    public WorkspaceTree Tree => _tree;

    /// <summary>Validated file CRUD operations scoped to <see cref="RootDirectory"/>.</summary>
    public WorkspaceFileOperations FileOperations => _fileOperations;

    /// <summary>Fuzzy path matcher used by Quick Open and directory scanning.</summary>
    public FuzzyPathMatcher FuzzyMatcher => _fuzzyMatcher;

    /// <summary>Size-guarded document load/save storage.</summary>
    public DocumentStorage Storage => _storage;

    /// <inheritdoc />
    public string RootDirectory => _tree.RootDirectory;

    /// <inheritdoc />
    public string FilterQuery => _tree.FilterQuery;

    /// <inheritdoc />
    public IReadOnlyList<FileTreeNode> VisibleNodes => _tree.VisibleNodes;

    /// <inheritdoc />
    public int SelectedIndex => _tree.SelectedIndex;

    /// <inheritdoc />
    public FileEntryId? SelectedEntry => _tree.SelectedNode?.Id;

    /// <inheritdoc />
    public int ScrollOffsetPx => (int)MathF.Round(_scrollPx);

    /// <summary>High-precision vertical scroll offset in physical pixels.</summary>
    public float ScrollPx => _scrollPx;

    /// <inheritdoc />
    public bool IsScrollbarDragging { get; private set; }

    /// <summary>Currently selected tree node, or <see langword="null"/> if none.</summary>
    public FileTreeNode? SelectedNode => _tree.SelectedNode;

    /// <summary>Starts or restarts watching <see cref="RootDirectory"/> for external filesystem changes.</summary>
    public void StartWatching()
    {
        _watcher?.Dispose();
        _watcher = _watcherFactory.Watch(_tree.RootDirectory, OnDirectoryChanged);
    }

    /// <summary>Consumes any pending external filesystem change notification reported by the watcher.</summary>
    public bool ConsumeExternalChange()
        => Interlocked.Exchange(ref _externalChangeFlag, 0) != 0;

    /// <summary>Refreshes the directory tree from disk and clamps the scroll offset.</summary>
    public void Refresh()
    {
        _tree.Refresh();
        ClampScroll();
    }

    /// <summary>Moves tree selection by <paramref name="delta"/> rows and ensures visibility.</summary>
    public void MoveSelection(int delta)
    {
        _tree.MoveSelection(delta);
        EnsureSelectionVisible();
    }

    /// <summary>Selects a specific row index in <see cref="VisibleNodes"/>.</summary>
    public void SelectIndex(int index)
    {
        _tree.SelectIndex(index);
        EnsureSelectionVisible();
    }

    /// <summary>Selects the first visible row.</summary>
    public void SelectFirst()
    {
        _tree.SelectFirst();
        EnsureSelectionVisible();
    }

    /// <summary>Selects the last visible row.</summary>
    public void SelectLast()
    {
        _tree.SelectLast();
        EnsureSelectionVisible();
    }

    /// <summary>Expands ancestor folders to reveal <paramref name="entry"/> and selects it.</summary>
    public void RevealFile(FileEntryId entry)
    {
        _tree.RevealFile(entry);
        EnsureSelectionVisible();
    }

    /// <summary>Expands the currently selected directory node.</summary>
    public void ExpandSelected() => _tree.ExpandSelected();

    /// <summary>Collapses the selected directory node or moves selection to its parent directory.</summary>
    public void CollapseSelected()
    {
        _tree.CollapseSelected();
        EnsureSelectionVisible();
    }

    /// <summary>Toggles expansion state of the specified directory.</summary>
    public void ToggleDirectory(FileEntryId directoryId) => _tree.ToggleDirectory(directoryId);

    /// <summary>Applies a real-time filter query to the file tree.</summary>
    public void SetFilter(string query)
    {
        _tree.SetFilter(query);
        ClampScroll();
    }

    /// <summary>Returns markdown files matching <paramref name="query"/> ordered by fuzzy score.</summary>
    public IReadOnlyList<FileEntryId> FindFuzzy(string query, int maxResults = 100)
        => _tree.FindFuzzy(query, maxResults);

    /// <summary>Creates a markdown file inside the workspace root.</summary>
    public FileOperationResult CreateFile(string relativePath) => _fileOperations.CreateFile(relativePath);

    /// <summary>Creates a directory inside the workspace root.</summary>
    public FileOperationResult CreateDirectory(string relativePath) => _fileOperations.CreateDirectory(relativePath);

    /// <summary>Renames the currently selected entry.</summary>
    public FileOperationResult RenameSelected(string newName) => _fileOperations.RenameSelected(newName);

    /// <summary>Moves the currently selected entry to a path relative to <see cref="RootDirectory"/>.</summary>
    public FileOperationResult MoveSelected(string destinationRelativePath) => _fileOperations.MoveSelected(destinationRelativePath);

    /// <summary>Deletes the currently selected entry.</summary>
    public FileOperationResult DeleteSelected() => _fileOperations.DeleteSelected();

    /// <summary>Loads markdown text for <paramref name="entry"/> with size guards.</summary>
    public DocumentLoadResult LoadDocument(FileEntryId entry) => _storage.Load(entry);

    /// <summary>Saves markdown text to <paramref name="entry"/>.</summary>
    public DocumentSaveResult SaveDocument(FileEntryId entry, string content) => _storage.Save(entry, content);

    /// <summary>Computes the maximum vertical scroll offset in physical pixels.</summary>
    public float GetMaxScrollPx()
        => Math.Max(0f, (_tree.VisibleNodes.Count * _layout.CellHeightPx) - Math.Max(0, _layout.FileTreeRect.Height - _layout.TreeContentTopOffsetPx - 8));

    /// <summary>Clamps the vertical scroll offset to the valid range.</summary>
    public void ClampScroll()
        => _scrollPx = Math.Clamp(_scrollPx, 0f, GetMaxScrollPx());

    /// <summary>Scrolls the file tree vertically by <paramref name="deltaPx"/> pixels.</summary>
    public void ScrollBy(float deltaPx)
        => _scrollPx = Math.Clamp(_scrollPx + deltaPx, 0f, GetMaxScrollPx());

    /// <summary>Ensures the currently selected tree row lies within the visible viewport.</summary>
    public void EnsureSelectionVisible()
    {
        if (!_layout.FileTreeRect.IsVisible)
        {
            return;
        }

        float visibleHeight = Math.Max(_layout.CellHeightPx, _layout.FileTreeRect.Height - _layout.TreeContentTopOffsetPx - 8);
        float rowY = _tree.SelectedIndex * _layout.CellHeightPx;
        if (rowY < _scrollPx)
        {
            _scrollPx = rowY;
        }
        else if (rowY + _layout.CellHeightPx > _scrollPx + visibleHeight)
        {
            _scrollPx = rowY + _layout.CellHeightPx - visibleHeight;
        }

        ClampScroll();
    }

    /// <summary>Begins dragging the file tree vertical scrollbar thumb.</summary>
    public bool StartScrollbarDrag(ScrollbarGeometry geometry, int y)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!geometry.IsVisible)
        {
            return false;
        }

        IsScrollbarDragging = true;
        _dragOffsetY = geometry.ThumbRect.Contains(geometry.ThumbRect.X, y)
            ? y - geometry.ThumbRect.Y
            : geometry.ThumbRect.Height / 2;
        return true;
    }

    /// <summary>Updates the vertical scroll offset while dragging the scrollbar thumb.</summary>
    public bool UpdateScrollbarDrag(int y)
    {
        if (!IsScrollbarDragging)
        {
            return false;
        }

        ScrollbarGeometry? geometry = ComputeScrollbarGeometry();
        if (geometry is null || !geometry.IsVisible)
        {
            return false;
        }

        int travel = Math.Max(1, geometry.TrackRect.Height - geometry.ThumbRect.Height);
        float thumbTop = Math.Clamp(y - _dragOffsetY - geometry.TrackRect.Y, 0f, travel);
        _scrollPx = Math.Clamp((thumbTop / travel) * geometry.MaxScrollPx, 0f, GetMaxScrollPx());
        return true;
    }

    /// <summary>Ends any active scrollbar thumb drag.</summary>
    public void EndScrollbarDrag() => IsScrollbarDragging = false;

    /// <inheritdoc />
    public ScrollbarGeometry? ComputeScrollbarGeometry()
    {
        if (!_layout.FileTreeRect.IsVisible)
        {
            return null;
        }

        int topOffset = _layout.TreeContentTopOffsetPx;
        PaneRect bodyRect = _layout.FileTreeRect with
        {
            Y = _layout.FileTreeRect.Y + topOffset,
            Height = Math.Max(1, _layout.FileTreeRect.Height - topOffset - 6),
        };
        if (bodyRect.Height < 32)
        {
            return null;
        }

        ScrollbarGeometry geometry = ScrollbarGeometry.ComputeVertical(
            bodyRect,
            _scrollPx,
            _tree.VisibleNodes.Count * _layout.CellHeightPx,
            _layout.ScrollbarTrackWidthPx,
            _layout.ScrollbarRightInsetPx);
        return geometry.IsVisible ? geometry : null;
    }

    /// <inheritdoc />
    public string GetRelativePath(FileEntryId entry) => _tree.GetRelativePath(entry);

    /// <inheritdoc />
    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    private void OnDirectoryChanged() => Interlocked.Exchange(ref _externalChangeFlag, 1);
}
