using System.Text.RegularExpressions;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Workspace.Tree;

namespace EscMark.Workbench.Workspace.Search;

/// <summary>
/// Searches across Markdown files in the active workspace with match-case and timeout-guarded regex support.
/// </summary>
internal sealed class WorkspaceSearcher
{
    private const int MaxMatches = 250;
    private const long MaxFileSizeBytes = 2 * 1024 * 1024;
    private const int MaxPreviewLength = 160;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private readonly IFileSystem _fileSystem;

    /// <summary>Creates a workspace searcher backed by <paramref name="fileSystem"/>.</summary>
    public WorkspaceSearcher(IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        _fileSystem = fileSystem;
    }

    /// <summary>Whether the last search query failed to compile as a regular expression.</summary>
    public bool HasInvalidRegex { get; private set; }

    /// <summary>Executes a bounded search across <paramref name="tree"/> Markdown files.</summary>
    public IReadOnlyList<WorkspaceSearchMatch> Search(
        WorkspaceTree tree,
        string query,
        bool matchCase,
        bool useRegex)
    {
        ArgumentNullException.ThrowIfNull(tree);
        HasInvalidRegex = false;

        if (!tree.HasWorkspace || string.IsNullOrEmpty(query))
        {
            return [];
        }

        Regex? regex = null;
        if (useRegex)
        {
            try
            {
                RegexOptions options = RegexOptions.Compiled | (matchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
                regex = new Regex(query, options, RegexTimeout);
            }
            catch (ArgumentException)
            {
                HasInvalidRegex = true;
                return [];
            }
        }

        StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        List<WorkspaceSearchMatch> matches = [];
        IReadOnlyList<FileEntryId> files = tree.AllMarkdownFiles;

        for (int i = 0; i < files.Count && matches.Count < MaxMatches; i++)
        {
            FileEntryId fileId = files[i];
            if (!TryReadFileText(fileId.FullPath, out string? content) || content is null)
            {
                continue;
            }

            string relativePath = tree.GetRelativePath(fileId);
            SearchFileContent(fileId, relativePath, content, query, comparison, regex, matches);
        }

        return matches;
    }

    private bool TryReadFileText(string fullPath, out string? content)
    {
        content = null;
        try
        {
            FileInfo info = new(fullPath);
            if (!info.Exists || info.Length > MaxFileSizeBytes)
            {
                return false;
            }

            content = _fileSystem.ReadAllText(fullPath);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void SearchFileContent(
        FileEntryId fileId,
        string relativePath,
        string content,
        string query,
        StringComparison comparison,
        Regex? regex,
        List<WorkspaceSearchMatch> matches)
    {
        int lineNumber = 1;
        int lineStart = 0;
        while (lineStart <= content.Length && matches.Count < MaxMatches)
        {
            int lineEnd = content.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = content.Length;
            }

            int trimmedEnd = lineEnd > lineStart && content[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;
            string line = content[lineStart..trimmedEnd];

            if (regex is not null)
            {
                try
                {
                    Match match = regex.Match(line);
                    if (match.Success)
                    {
                        matches.Add(CreateMatch(fileId, relativePath, lineNumber, match.Index + 1, line));
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    // Skip pathological line without stalling workspace search.
                }
            }
            else
            {
                int col = line.IndexOf(query, comparison);
                if (col >= 0)
                {
                    matches.Add(CreateMatch(fileId, relativePath, lineNumber, col + 1, line));
                }
            }

            if (lineEnd == content.Length)
            {
                break;
            }

            lineStart = lineEnd + 1;
            lineNumber++;
        }
    }

    private static WorkspaceSearchMatch CreateMatch(
        FileEntryId fileId,
        string relativePath,
        int lineNumber,
        int column,
        string line)
    {
        string preview = line.Trim();
        if (preview.Length > MaxPreviewLength)
        {
            preview = preview[..MaxPreviewLength];
        }

        return new WorkspaceSearchMatch
        {
            FileId = fileId,
            RelativePath = relativePath,
            LineNumber = lineNumber,
            Column = column,
            LinePreview = preview,
        };
    }
}
