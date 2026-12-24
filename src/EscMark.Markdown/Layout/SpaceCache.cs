using System.Runtime.CompilerServices;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Cached strings of repeated ASCII spaces to avoid allocations during layout and table padding.
/// </summary>
internal sealed class SpaceCache
{
    private readonly string[] _spaces = CreateSpaces(65);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string Get(int count)
        => count <= 0 ? string.Empty : (count < _spaces.Length ? _spaces[count] : new string(' ', count));

    private static string[] CreateSpaces(int count)
    {
        string[] arr = new string[count];
        arr[0] = string.Empty;
        for (int i = 1; i < count; i++)
        {
            arr[i] = new string(' ', i);
        }

        return arr;
    }
}
