using System.Text;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Platform;

/// <summary>
/// Default <see cref="IFileSystem"/> implementation backed by the local operating system.
/// </summary>
internal sealed class LocalFileSystem : IFileSystem
{
    /// <summary>Shared local filesystem instance for composition roots.</summary>
    internal static LocalFileSystem Default { get; } = new();

    /// <inheritdoc/>
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public bool DirectoryExists(string path) => Directory.Exists(path);

    /// <inheritdoc/>
    public long GetFileLength(string path) => new FileInfo(path).Length;

    /// <inheritdoc/>
    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    /// <inheritdoc/>
    public string ReadAllText(string path) => File.ReadAllText(path);

    /// <inheritdoc/>
    public IEnumerable<string> ReadLines(string path) => File.ReadLines(path);

    /// <inheritdoc/>
    public void WriteAllText(string path, string content, Encoding encoding) => File.WriteAllText(path, content, encoding);

    /// <inheritdoc/>
    public void WriteAllText(string path, string content) => File.WriteAllText(path, content);

    /// <inheritdoc/>
    public void WriteAllBytes(string path, byte[] bytes) => File.WriteAllBytes(path, bytes);

    /// <inheritdoc/>
    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    /// <inheritdoc/>
    public void MoveFile(string sourcePath, string destinationPath, bool overwrite)
        => File.Move(sourcePath, destinationPath, overwrite);

    /// <inheritdoc/>
    public void MoveDirectory(string sourcePath, string destinationPath)
        => Directory.Move(sourcePath, destinationPath);

    /// <inheritdoc/>
    public void DeleteFile(string path) => File.Delete(path);

    /// <inheritdoc/>
    public void DeleteDirectory(string path, bool recursive) => Directory.Delete(path, recursive);

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateFiles(string directoryPath, string searchPattern, SearchOption searchOption)
        => Directory.EnumerateFiles(directoryPath, searchPattern, searchOption);

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateDirectories(string directoryPath)
        => Directory.EnumerateDirectories(directoryPath);

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateFiles(string directoryPath)
        => Directory.EnumerateFiles(directoryPath);
}
