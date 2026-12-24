using System.Runtime.InteropServices;

namespace EscMark.Linux.Interop;

/// <summary>
/// Resolves Fontconfig pattern specifications to local font file paths.
/// </summary>
internal sealed class FontconfigResolver
{
    /// <summary>Initializes the underlying Fontconfig library.</summary>
    public void Initialize() => FontconfigBindings.Init();

    /// <summary>
    /// Resolves a Fontconfig query string (such as <c>JetBrainsMonoNL Nerd Font Mono:style=Bold</c>) to a local font file path.
    /// </summary>
    /// <param name="patternSpec">Fontconfig pattern query string.</param>
    public string? ResolveFontFile(string patternSpec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(patternSpec);

        nint pattern = FontconfigBindings.NameParse(patternSpec);
        if (pattern == 0)
        {
            return null;
        }

        try
        {
            FontconfigBindings.ConfigSubstitute(0, pattern, FontconfigBindings.MatchPattern);
            FontconfigBindings.DefaultSubstitute(pattern);

            nint matched = FontconfigBindings.FontMatch(0, pattern, out int result);
            if (matched == 0 || result != 0)
            {
                if (matched != 0)
                {
                    FontconfigBindings.PatternDestroy(matched);
                }

                return null;
            }

            try
            {
                if (FontconfigBindings.PatternGetString(matched, "file", 0, out nint pathPtr) == 0 && pathPtr != 0)
                {
                    return Marshal.PtrToStringUTF8(pathPtr);
                }

                return null;
            }
            finally
            {
                FontconfigBindings.PatternDestroy(matched);
            }
        }
        finally
        {
            FontconfigBindings.PatternDestroy(pattern);
        }
    }
}
