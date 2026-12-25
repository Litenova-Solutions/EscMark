using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Platform;

namespace EscMark.Workbench.Workspace.Tree;

/// <summary>
/// Maintains the recursive markdown file tree, expansion state, real-time filtering, and fuzzy finder.
/// Mutating file operations are delegated to <see cref="WorkspaceFileOperations"/>.
/// </summary>
internal sealed class WorkspaceTree
{
    private readonly IFileSystem _fileSystem;
    private readonly FuzzyPathMatcher _fuzzyMatcher;
    private readonly IDiagnosticSink _diagnosticSink;
    private readonly HashSet<string> _expandedDirs;
    private readonly List<FileTreeNode> _visibleNodes;
    private readonly List<FileEntryId> _allMarkdownFiles;

    /// <summary>Creates a workspace tree using the local filesystem and default collaborators.</summary>
    public WorkspaceTree(string rootDirectory)
        : this(rootDirectory, LocalFileSystem.Default, new FuzzyPathMatcher(), NullDiagnosticSink.Instance)
    {
    }

    /// <summary>Creates a workspace tree with explicit filesystem, matcher, and diagnostic collaborators.</summary>
    public WorkspaceTree(
        string rootDirectory,
        IFileSystem fileSystem,
        FuzzyPathMatcher fuzzyMatcher,
        IDiagnosticSink diagnosticSink)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(fuzzyMatcher);
        ArgumentNullException.ThrowIfNull(diagnosticSink);

        _fileSystem = fileSystem;
        _fuzzyMatcher = fuzzyMatcher;
        _diagnosticSink = diagnosticSink;
        RootDirectory = Path.GetFullPath(rootDirectory);
        _expandedDirs = new HashSet<string>(StringComparer.Ordinal) { RootDirectory };
        _visibleNodes = [];
        _allMarkdownFiles = [];
        SelectedIndex = 0;
        FilterQuery = string.Empty;
        Refresh();
    }

    /// <inheritdoc/>
    public string RootDirectory { get; }

    /// <inheritdoc/>
    public IReadOnlyList<FileTreeNode> VisibleNodes => _visibleNodes;

    /// <inheritdoc/>
    public IReadOnlyList<FileEntryId> AllMarkdownFiles => _allMarkdownFiles;

    /// <inheritdoc/>
    public int SelectedIndex { get; private set; }

    /// <inheritdoc/>
    public string FilterQuery { get; private set; }

    /// <inheritdoc/>
    public FileTreeNode? SelectedNode =>
        SelectedIndex >= 0 && SelectedIndex < _visibleNodes.Count ? _visibleNodes[SelectedIndex] : null;

    /// <inheritdoc/>
    public void Refresh()
    {
        string? previousPath = SelectedNode?.Id.FullPath;
        _visibleNodes.Clear();
        _allMarkdownFiles.Clear();

        if (_fileSystem.DirectoryExists(RootDirectory))
        {
            ScanDirectory(RootDirectory, depth: 0, includeInVisible: true);
        }

        int restored = previousPath is null
            ? -1
            : _visibleNodes.FindIndex(n => n.Id.FullPath.Equals(previousPath, StringComparison.Ordinal));
        SelectedIndex = restored >= 0 ? restored : Math.Clamp(SelectedIndex, 0, Math.Max(0, _visibleNodes.Count - 1));
    }

    /// <inheritdoc/>
    public void MoveSelection(int delta)
        => SelectedIndex = _visibleNodes.Count == 0 ? 0 : Math.Clamp(SelectedIndex + delta, 0, _visibleNodes.Count - 1);

    /// <inheritdoc/>
    public void SelectIndex(int index)
        => SelectedIndex = _visibleNodes.Count == 0 ? 0 : Math.Clamp(index, 0, _visibleNodes.Count - 1);

    /// <inheritdoc/>
    public void SelectFirst() => SelectedIndex = 0;

    /// <inheritdoc/>
    public void SelectLast() => SelectedIndex = Math.Max(0, _visibleNodes.Count - 1);

    /// <inheritdoc/>
    public void RevealFile(FileEntryId id)
    {
        string? dir = Path.GetDirectoryName(id.FullPath);
        while (!string.IsNullOrEmpty(dir) && PathContainment.IsInsideRoot(RootDirectory, dir))
        {
            _expandedDirs.Add(dir);
            if (dir.Equals(RootDirectory, StringComparison.Ordinal))
            {
                break;
            }

            dir = Path.GetDirectoryName(dir);
        }

        Refresh();
        int idx = _visibleNodes.FindIndex(n => n.Id.FullPath.Equals(id.FullPath, StringComparison.Ordinal));
        if (idx >= 0)
        {
            SelectedIndex = idx;
        }
    }

    /// <inheritdoc/>
    public void ExpandSelected()
    {
        if (SelectedNode is { Kind: FileEntryKind.Directory } dir && _expandedDirs.Add(dir.Id.FullPath))
        {
            Refresh();
        }
    }

    /// <inheritdoc/>
    public void CollapseSelected()
    {
        if (SelectedNode is not { } node)
        {
            return;
        }

        if (node.Kind == FileEntryKind.Directory && _expandedDirs.Remove(node.Id.FullPath))
        {
            Refresh();
            return;
        }

        string? parent = Path.GetDirectoryName(node.Id.FullPath);
        int parentIdx = parent is null
            ? -1
            : _visibleNodes.FindIndex(n => n.Id.FullPath.Equals(parent, StringComparison.Ordinal));
        if (parentIdx >= 0)
        {
            SelectedIndex = parentIdx;
        }
    }

    /// <inheritdoc/>
    public void ToggleDirectory(FileEntryId directoryId)
    {
        if (!_expandedDirs.Remove(directoryId.FullPath))
        {
            _expandedDirs.Add(directoryId.FullPath);
        }

        Refresh();
    }

    /// <inheritdoc/>
    public void SetFilter(string query)
    {
        FilterQuery = query ?? string.Empty;
        Refresh();
    }

    /// <inheritdoc/>
    public IReadOnlyList<FileEntryId> FindFuzzy(string query, int maxResults = 100)
    {
        int limit = Math.Max(0, maxResults);
        if (string.IsNullOrWhiteSpace(query))
        {
            return _allMarkdownFiles.Count <= limit ? [.. _allMarkdownFiles] : _allMarkdownFiles.GetRange(0, limit);
        }

        List<(FileEntryId Id, int Score)> scored = [];
        foreach (FileEntryId file in _allMarkdownFiles)
        {
            if (_fuzzyMatcher.TryScoreFuzzy(GetRelativePath(file), query, out int score))
            {
                scored.Add((file, score));
            }
        }

        scored.Sort(static (a, b) => b.Score.CompareTo(a.Score));
        int count = Math.Min(scored.Count, limit);
        FileEntryId[] results = new FileEntryId[count];
        for (int i = 0; i < count; i++)
        {
            results[i] = scored[i].Id;
        }

        return results;
    }

    /// <inheritdoc/>
    public string GetRelativePath(FileEntryId id)
        => Path.GetRelativePath(RootDirectory, id.FullPath).Replace('\\', '/');

    internal void ExpandDirectory(string directoryPath) => _expandedDirs.Add(directoryPath);

    private bool ScanDirectory(string directory, int depth, bool includeInVisible)
    {
        if (!TryReadDirectoryEntries(directory, out string[] subDirs, out string[] files))
        {
            return false;
        }

        bool hasFilter = !string.IsNullOrWhiteSpace(FilterQuery);
        bool foundAny = ScanSubdirectories(subDirs, depth, includeInVisible, hasFilter);
        foundAny |= ScanFiles(files, depth, includeInVisible, hasFilter);
        return foundAny;
    }

    private bool TryReadDirectoryEntries(string directory, out string[] subDirs, out string[] files)
    {
        try
        {
            subDirs = [.. _fileSystem.EnumerateDirectories(directory)];
            files = [.. _fileSystem.EnumerateFiles(directory)];
            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return true;
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WorkspaceTree), $"Failed to enumerate '{directory}': {ex.Message}", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WorkspaceTree), $"Access denied enumerating '{directory}': {ex.Message}", ex);
        }

        subDirs = [];
        files = [];
        return false;
    }

    private bool ScanSubdirectories(string[] subDirs, int depth, bool includeInVisible, bool hasFilter)
    {
        bool foundAny = false;
        foreach (string subDir in subDirs)
        {
            string name = Path.GetFileName(subDir);
            if (_fuzzyMatcher.IsIgnoredDirectory(name))
            {
                continue;
            }

            bool expanded = hasFilter || _expandedDirs.Contains(subDir);
            int dirInsertIndex = _visibleNodes.Count;
            if (includeInVisible)
            {
                _visibleNodes.Add(new FileTreeNode
                {
                    Id = new FileEntryId(subDir),
                    Name = name,
                    Kind = FileEntryKind.Directory,
                    Depth = depth,
                    IsExpanded = expanded,
                });
            }

            int beforeChildren = _visibleNodes.Count;
            bool subHasMarkdown = ScanDirectory(subDir, depth + 1, includeInVisible && expanded);
            if (!subHasMarkdown)
            {
                if (includeInVisible)
                {
                    _visibleNodes.RemoveAt(dirInsertIndex);
                }

                continue;
            }

            foundAny = true;
            if (hasFilter && includeInVisible && _visibleNodes.Count == beforeChildren && !name.Contains(FilterQuery, StringComparison.OrdinalIgnoreCase))
            {
                _visibleNodes.RemoveAt(dirInsertIndex);
            }
        }

        return foundAny;
    }

    private bool ScanFiles(string[] files, int depth, bool includeInVisible, bool hasFilter)
    {
        bool foundAny = false;
        foreach (string file in files)
        {
            if (!_fuzzyMatcher.IsMarkdownFile(file))
            {
                continue;
            }

            foundAny = true;
            FileEntryId id = new(file);
            _allMarkdownFiles.Add(id);
            string name = Path.GetFileName(file);
            if (includeInVisible && (!hasFilter || name.Contains(FilterQuery, StringComparison.OrdinalIgnoreCase)))
            {
                _visibleNodes.Add(new FileTreeNode
                {
                    Id = id,
                    Name = name,
                    Kind = FileEntryKind.MarkdownFile,
                    Depth = depth,
                    IsExpanded = false,
                });
            }
        }

        return foundAny;
    }
}
