namespace EscMark.Workbench.Workspace;

/// <summary>
/// Verifies canonical filesystem paths remain contained within a workspace root directory.
/// </summary>
internal static class PathContainment
{
    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="candidatePath"/> resolves inside <paramref name="rootDirectory"/>
    /// (or equals it), rejecting <c>..</c> traversal and sibling prefix spoofing such as <c>/root2</c>.
    /// </summary>
    public static bool IsInsideRoot(string rootDirectory, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || string.IsNullOrWhiteSpace(candidatePath))
        {
            return false;
        }

        string canonicalRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
        string canonicalCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath));

        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (string.Equals(canonicalCandidate, canonicalRoot, comparison))
        {
            return true;
        }

        string rootWithSeparator = canonicalRoot + Path.DirectorySeparatorChar;
        return canonicalCandidate.StartsWith(rootWithSeparator, comparison);
    }
}
