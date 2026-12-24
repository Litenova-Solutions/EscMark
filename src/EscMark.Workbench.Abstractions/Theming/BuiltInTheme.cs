namespace EscMark.Workbench.Abstractions.Theming;

/// <summary>
/// Identifiers for the built-in color palettes shipped with EscMark.
/// </summary>
public enum BuiltInTheme : byte
{
    /// <summary>JetBrains Rider Dark palette.</summary>
    JetBrainsRiderDark = 0,

    /// <summary>JetBrains Rider Light palette.</summary>
    JetBrainsRiderLight = 1,

    /// <summary>High-contrast classic dark terminal palette.</summary>
    TerminalDark = 2,

    /// <summary>Classic light terminal paper palette.</summary>
    TerminalLight = 3,
}
