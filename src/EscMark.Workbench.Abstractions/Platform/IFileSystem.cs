using System.Text;

namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Abstracts operating system filesystem operations for workspace, settings, and theme access.
/// </summary>
public interface IFileSystem
{
    /// <summary>Returns whether a file exists at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    bool FileExists(string path);

    /// <summary>Returns whether a directory exists at <paramref name="path"/>.</summary>
    /// <param name="path">Target directory path.</param>
    bool DirectoryExists(string path);

    /// <summary>Returns the length in bytes of the file at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    long GetFileLength(string path);

    /// <summary>Reads all bytes from the file at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    byte[] ReadAllBytes(string path);

    /// <summary>Reads all text from the file at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    string ReadAllText(string path);

    /// <summary>Lazily reads lines from the file at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    IEnumerable<string> ReadLines(string path);

    /// <summary>Writes <paramref name="content"/> to <paramref name="path"/> using the specified encoding.</summary>
    /// <param name="path">Target file path.</param>
    /// <param name="content">Text content to write.</param>
    /// <param name="encoding">Text encoding to apply.</param>
    void WriteAllText(string path, string content, Encoding encoding);

    /// <summary>Writes <paramref name="content"/> to <paramref name="path"/> using UTF-8 without a byte order mark.</summary>
    /// <param name="path">Target file path.</param>
    /// <param name="content">Text content to write.</param>
    void WriteAllText(string path, string content);

    /// <summary>Writes raw binary <paramref name="bytes"/> to <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    /// <param name="bytes">Binary payload to write.</param>
    void WriteAllBytes(string path, byte[] bytes);

    /// <summary>Creates the directory and any missing parent directories at <paramref name="path"/>.</summary>
    /// <param name="path">Target directory path.</param>
    void CreateDirectory(string path);

    /// <summary>Moves a file to <paramref name="destinationPath"/>, optionally overwriting an existing file.</summary>
    /// <param name="sourcePath">Existing file path.</param>
    /// <param name="destinationPath">Target file path.</param>
    /// <param name="overwrite">Whether to overwrite an existing destination file.</param>
    void MoveFile(string sourcePath, string destinationPath, bool overwrite);

    /// <summary>Moves a directory from <paramref name="sourcePath"/> to <paramref name="destinationPath"/>.</summary>
    /// <param name="sourcePath">Existing directory path.</param>
    /// <param name="destinationPath">Target directory path.</param>
    void MoveDirectory(string sourcePath, string destinationPath);

    /// <summary>Deletes the file at <paramref name="path"/>.</summary>
    /// <param name="path">Target file path.</param>
    void DeleteFile(string path);

    /// <summary>Deletes the directory at <paramref name="path"/>.</summary>
    /// <param name="path">Target directory path.</param>
    /// <param name="recursive">Whether to delete subdirectories and files recursively.</param>
    void DeleteDirectory(string path, bool recursive);

    /// <summary>Enumerates files matching <paramref name="searchPattern"/> beneath <paramref name="directoryPath"/>.</summary>
    /// <param name="directoryPath">Root directory to search.</param>
    /// <param name="searchPattern">Filename wildcard pattern.</param>
    /// <param name="searchOption">Top-level or recursive search option.</param>
    IEnumerable<string> EnumerateFiles(string directoryPath, string searchPattern, SearchOption searchOption);

    /// <summary>Enumerates immediate child directories of <paramref name="directoryPath"/>.</summary>
    /// <param name="directoryPath">Parent directory path.</param>
    IEnumerable<string> EnumerateDirectories(string directoryPath);

    /// <summary>Enumerates immediate child files of <paramref name="directoryPath"/>.</summary>
    /// <param name="directoryPath">Parent directory path.</param>
    IEnumerable<string> EnumerateFiles(string directoryPath);
}
