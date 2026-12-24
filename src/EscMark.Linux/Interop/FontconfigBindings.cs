using System.Runtime.InteropServices;

namespace EscMark.Linux.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to system <c>libfontconfig.so.1</c>.
/// </summary>
internal static partial class FontconfigBindings
{
    private const string LibraryName = "libfontconfig.so.1";

    /// <summary>Fontconfig substitution kind for match patterns.</summary>
    public const int MatchPattern = 0;

    /// <summary>Initializes the Fontconfig library.</summary>
    [LibraryImport(LibraryName, EntryPoint = "FcInit")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Init();

    /// <summary>Parses a Fontconfig pattern string into a native pattern handle.</summary>
    /// <param name="name">Pattern specification string.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcNameParse", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint NameParse(string name);

    /// <summary>Applies configuration substitutions to a pattern.</summary>
    /// <param name="config">Configuration handle, or <c>0</c> for default.</param>
    /// <param name="pattern">Pattern handle to mutate.</param>
    /// <param name="kind">Substitution kind.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcConfigSubstitute")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ConfigSubstitute(nint config, nint pattern, int kind);

    /// <summary>Supplies default values for unset fields in <paramref name="pattern"/>.</summary>
    /// <param name="pattern">Pattern handle to update.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcDefaultSubstitute")]
    public static partial void DefaultSubstitute(nint pattern);

    /// <summary>Finds the best matching font pattern for <paramref name="pattern"/>.</summary>
    /// <param name="config">Configuration handle, or <c>0</c> for default.</param>
    /// <param name="pattern">Target pattern handle.</param>
    /// <param name="result">Fontconfig match status code.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcFontMatch")]
    public static partial nint FontMatch(nint config, nint pattern, out int result);

    /// <summary>Retrieves a string property from a Fontconfig pattern.</summary>
    /// <param name="pattern">Pattern handle to query.</param>
    /// <param name="obj">Property name such as <c>file</c>.</param>
    /// <param name="index">Zero-based value index.</param>
    /// <param name="value">Returned UTF-8 string pointer owned by the pattern.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcPatternGetString", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int PatternGetString(nint pattern, string obj, int index, out nint value);

    /// <summary>Releases a Fontconfig pattern handle.</summary>
    /// <param name="pattern">Pattern handle to destroy.</param>
    [LibraryImport(LibraryName, EntryPoint = "FcPatternDestroy")]
    public static partial void PatternDestroy(nint pattern);
}
