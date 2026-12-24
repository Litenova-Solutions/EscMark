using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Linux.Typography;

/// <summary>
/// Extension methods converting <see cref="TextStyleFlags"/> into <see cref="FontStyleVariant"/>.
/// </summary>
internal static class FontStyleVariantExtensions
{
    extension(TextStyleFlags flags)
    {
        /// <summary>Maps bold and italic flags to a concrete <see cref="FontStyleVariant"/>.</summary>
        public FontStyleVariant ToFontVariant() => (flags.HasFlag(TextStyleFlags.Bold), flags.HasFlag(TextStyleFlags.Italic)) switch
        {
            (true, true) => FontStyleVariant.BoldItalic,
            (true, false) => FontStyleVariant.Bold,
            (false, true) => FontStyleVariant.Italic,
            _ => FontStyleVariant.Regular,
        };
    }
}
