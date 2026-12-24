namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// Typed identifier wrapping a canonical full filesystem path in the workspace.
/// </summary>
public readonly record struct FileEntryId
{
    /// <summary>
    /// Creates an identifier from a filesystem path, normalizing it to a full path.
    /// </summary>
    public FileEntryId(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        FullPath = Path.GetFullPath(path);
    }

    /// <summary>Canonical full path on disk.</summary>
    public string FullPath { get; }

    /// <summary>Leaf file or directory name.</summary>
    public string FileName => Path.GetFileName(FullPath);

    /// <inheritdoc/>
    public override string ToString() => FullPath;
}
