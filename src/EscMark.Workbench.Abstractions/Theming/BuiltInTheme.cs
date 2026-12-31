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

    /// <summary>Monochrome Zinc dark palette inspired by shadcn/ui.</summary>
    ShadcnDark = 4,

    /// <summary>Monochrome Zinc light palette inspired by shadcn/ui.</summary>
    ShadcnLight = 5,
}
