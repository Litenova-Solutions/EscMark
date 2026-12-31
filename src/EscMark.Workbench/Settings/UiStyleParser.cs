using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Settings;

/// <summary>
/// Parses user-facing UI style strings into <see cref="UiStyle"/> values.
/// </summary>
internal sealed class UiStyleParser : IUiStyleParser
{
    /// <inheritdoc/>
    public UiStyle Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return UiStyle.Flat;
        }

        string normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "islands" => UiStyle.Islands,
            "classic" or "classic-tui" or "classic-terminal" or "classictui" or "classicterminal" or "tui" => UiStyle.ClassicTui,
            "shadcn" or "shadcn-ui" or "shadcnui" => UiStyle.Shadcn,
            _ => UiStyle.Flat,
        };
    }
}
