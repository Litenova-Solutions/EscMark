using System.Collections.Frozen;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Platform;

namespace EscMark.Workbench.Workspace.Tree;

/// <summary>
/// Matches markdown file paths and computes fuzzy ranking scores for workspace navigation.
/// </summary>
internal sealed class FuzzyPathMatcher
{
    private static readonly FrozenSet<string> DefaultIgnoredDirectories =
        new[] { ".git", "bin", "obj", "node_modules", "target", ".vs", ".idea", ".agents" }
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink _diagnosticSink;
    private readonly FrozenSet<string> _ignoredDirectories;

    /// <summary>Creates a matcher backed by the local filesystem and no-op diagnostic sink.</summary>
    public FuzzyPathMatcher()
        : this(LocalFileSystem.Default, NullDiagnosticSink.Instance)
    {
    }

    /// <summary>Creates a matcher with explicit filesystem and diagnostic collaborators.</summary>
    public FuzzyPathMatcher(IFileSystem fileSystem, IDiagnosticSink diagnosticSink)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        _fileSystem = fileSystem;
        _diagnosticSink = diagnosticSink;
        _ignoredDirectories = DefaultIgnoredDirectories;
    }

    /// <summary>Returns whether a directory name should be excluded from workspace scanning.</summary>
    public bool IsIgnoredDirectory(string directoryName)
    {
        ArgumentNullException.ThrowIfNull(directoryName);
        return directoryName.StartsWith('.') || _ignoredDirectories.Contains(directoryName);
    }

    /// <summary>Returns whether <paramref name="path"/> has a supported markdown extension.</summary>
    public bool IsMarkdownFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        ReadOnlySpan<char> ext = Path.GetExtension(path.AsSpan());
        return ext.Equals(".md", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".markdown", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".mdx", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns whether <paramref name="dir"/> contains at least one markdown file in its non-ignored subtree.</summary>
    public bool ContainsMarkdown(string dir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dir);
        try
        {
            foreach (string file in _fileSystem.EnumerateFiles(dir))
            {
                if (IsMarkdownFile(file))
                {
                    return true;
                }
            }

            foreach (string sub in _fileSystem.EnumerateDirectories(dir))
            {
                if (!IsIgnoredDirectory(Path.GetFileName(sub)) && ContainsMarkdown(sub))
                {
                    return true;
                }
            }
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FuzzyPathMatcher), $"Failed to scan directory '{dir}': {ex.Message}", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FuzzyPathMatcher), $"Access denied scanning directory '{dir}': {ex.Message}", ex);
        }

        return false;
    }

    /// <summary>Attempts to match <paramref name="query"/> against <paramref name="candidate"/> as a subsequence and compute its score.</summary>
    public bool TryScoreFuzzy(string candidate, string query, out int score)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(query);

        ReadOnlySpan<char> needle = query.AsSpan().Trim();
        score = 0;
        int nIdx = 0;
        int consecutive = 0;
        for (int i = 0; i < candidate.Length && nIdx < needle.Length; i++)
        {
            if (char.ToUpperInvariant(candidate[i]) == char.ToUpperInvariant(needle[nIdx]))
            {
                score += 10 + (consecutive * 8);
                if (i == 0 || candidate[i - 1] is '/' or '-' or '_' or '.')
                {
                    score += 15;
                }

                consecutive++;
                nIdx++;
            }
            else
            {
                consecutive = 0;
                score -= 1;
            }
        }

        if (nIdx == needle.Length)
        {
            score -= candidate.Length / 4;
            return true;
        }

        score = 0;
        return false;
    }
}
