using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Workspace.Tree;

/// <summary>
/// Executes validated create, rename, move, and delete operations strictly inside the workspace root directory.
/// </summary>
internal sealed class WorkspaceFileOperations
{
    private readonly WorkspaceTree _tree;
    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink _diagnosticSink;

    /// <summary>Initializes workspace file operations bound to <paramref name="tree"/>.</summary>
    public WorkspaceFileOperations(WorkspaceTree tree, IFileSystem fileSystem, IDiagnosticSink diagnosticSink)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        _tree = tree;
        _fileSystem = fileSystem;
        _diagnosticSink = diagnosticSink;
    }

    /// <inheritdoc/>
    public FileOperationResult CreateFile(string relativePath)
        => ExecuteGuarded("create file", () => CreateFileCore(relativePath));

    /// <inheritdoc/>
    public FileOperationResult CreateDirectory(string relativePath)
        => ExecuteGuarded("create directory", () => CreateDirectoryCore(relativePath));

    /// <inheritdoc/>
    public FileOperationResult RenameSelected(string newName)
        => ExecuteGuarded("rename entry", () => MoveSelectedCore(newName, useRootBase: false));

    /// <inheritdoc/>
    public FileOperationResult MoveSelected(string destinationRelativePath)
        => ExecuteGuarded("move entry", () => MoveSelectedCore(destinationRelativePath, useRootBase: true));

    /// <inheritdoc/>
    public FileOperationResult DeleteSelected()
        => ExecuteGuarded("delete entry", DeleteSelectedCore);

    private FileOperationResult CreateFileCore(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return Fail("File name cannot be empty.");
        }

        string trimmed = relativePath.Trim();
        string fileRel = trimmed.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? trimmed : $"{trimmed}.md";
        string fullNewFile = Path.GetFullPath(Path.Combine(GetSelectedBaseDirectory(), fileRel));
        if (!PathContainment.IsInsideRoot(_tree.RootDirectory, fullNewFile))
        {
            return Fail("Target file path must stay inside the workspace root.");
        }

        EnsureParentDirectory(fullNewFile);
        if (!_fileSystem.FileExists(fullNewFile))
        {
            _fileSystem.WriteAllText(fullNewFile, $"# {Path.GetFileNameWithoutExtension(fullNewFile)}\n\n");
        }

        FileEntryId createdFile = new(fullNewFile);
        _tree.RevealFile(createdFile);
        return new FileOperationResult.Succeeded { AffectedEntry = createdFile };
    }

    private FileOperationResult CreateDirectoryCore(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return Fail("Directory name cannot be empty.");
        }

        string fullNewDir = Path.GetFullPath(Path.Combine(GetSelectedBaseDirectory(), relativePath.Trim()));
        if (!PathContainment.IsInsideRoot(_tree.RootDirectory, fullNewDir))
        {
            return Fail("Target directory path must stay inside the workspace root.");
        }

        _fileSystem.CreateDirectory(fullNewDir);
        _tree.ExpandDirectory(fullNewDir);
        _tree.Refresh();
        return new FileOperationResult.Succeeded();
    }

    private FileOperationResult MoveSelectedCore(string inputPath, bool useRootBase)
    {
        if (_tree.SelectedNode is not { } targetNode)
        {
            return Fail("No item selected.");
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return Fail("Target path cannot be empty.");
        }

        if (!PathContainment.IsInsideRoot(_tree.RootDirectory, targetNode.Id.FullPath))
        {
            return Fail("Selected entry is outside the workspace root.");
        }

        string destBase = useRootBase
            ? _tree.RootDirectory
            : (Path.GetDirectoryName(targetNode.Id.FullPath) ?? _tree.RootDirectory);
        string destPath = Path.GetFullPath(Path.Combine(destBase, inputPath.Trim()));
        if (!PathContainment.IsInsideRoot(_tree.RootDirectory, destPath))
        {
            return Fail("Destination path must stay inside the workspace root.");
        }

        EnsureParentDirectory(destPath);
        FileEntryId? movedFile = null;
        if (targetNode.Kind == FileEntryKind.Directory)
        {
            _fileSystem.MoveDirectory(targetNode.Id.FullPath, destPath);
        }
        else
        {
            _fileSystem.MoveFile(targetNode.Id.FullPath, destPath, overwrite: false);
            movedFile = new FileEntryId(destPath);
        }

        _tree.Refresh();
        return new FileOperationResult.Succeeded { AffectedEntry = movedFile };
    }

    private FileOperationResult DeleteSelectedCore()
    {
        if (_tree.SelectedNode is not { } deleteNode)
        {
            return Fail("No item selected.");
        }

        if (!PathContainment.IsInsideRoot(_tree.RootDirectory, deleteNode.Id.FullPath))
        {
            return Fail("Selected entry is outside the workspace root.");
        }

        if (deleteNode.Kind == FileEntryKind.Directory)
        {
            _fileSystem.DeleteDirectory(deleteNode.Id.FullPath, recursive: true);
        }
        else
        {
            _fileSystem.DeleteFile(deleteNode.Id.FullPath);
        }

        _tree.Refresh();
        return new FileOperationResult.Succeeded();
    }

    private FileOperationResult ExecuteGuarded(string actionName, Func<FileOperationResult> action)
    {
        if (!_tree.HasWorkspace)
        {
            return Fail("No workspace folder is open.");
        }

        try
        {
            return action();
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WorkspaceFileOperations), $"Failed to {actionName}: {ex.Message}", ex);
            return Fail(ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WorkspaceFileOperations), $"Access denied to {actionName}: {ex.Message}", ex);
            return Fail(ex.Message);
        }
    }

    private string GetSelectedBaseDirectory() => _tree.SelectedNode switch
    {
        { Kind: FileEntryKind.Directory } dir => dir.Id.FullPath,
        { Kind: FileEntryKind.MarkdownFile } file => Path.GetDirectoryName(file.Id.FullPath) ?? _tree.RootDirectory,
        _ => _tree.RootDirectory,
    };

    private void EnsureParentDirectory(string targetPath)
    {
        string? parentDir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(parentDir))
        {
            _fileSystem.CreateDirectory(parentDir);
        }
    }

    private static FileOperationResult.Failed Fail(string message) => new() { ErrorMessage = message };
}
