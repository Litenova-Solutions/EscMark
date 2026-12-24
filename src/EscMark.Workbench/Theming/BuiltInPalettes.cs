using System.Diagnostics.CodeAnalysis;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Theming;

/// <summary>
/// Catalog of built-in EscMark color palettes and alias lookup.
/// </summary>
internal static class BuiltInPalettes
{
    /// <summary>JetBrains Rider Dark palette.</summary>
    public static ColorPalette JetBrainsRiderDark { get; } = new(
        "Rider Dark",
        [
            new RgbaColor(25, 26, 28),    // Canvas
            new RgbaColor(30, 31, 34),    // Background
            new RgbaColor(43, 45, 48),    // Surface
            new RgbaColor(188, 190, 196), // ForegroundPrimary
            new RgbaColor(223, 225, 229), // ForegroundBright
            new RgbaColor(140, 144, 153), // ForegroundSecondary
            new RgbaColor(122, 126, 133), // ForegroundMuted
            new RgbaColor(78, 81, 87),    // GutterText
            new RgbaColor(42, 172, 184),  // AccentCyan
            new RgbaColor(106, 171, 115), // AccentGreen
            new RgbaColor(207, 142, 109), // AccentOrange
            new RgbaColor(86, 168, 245),  // AccentBlue
            new RgbaColor(199, 125, 187), // AccentPurple
            new RgbaColor(229, 192, 123), // AccentYellow
            new RgbaColor(247, 84, 100),  // AccentRed
            new RgbaColor(47, 49, 54),    // Border
            new RgbaColor(46, 74, 126),   // SelectionBackground
            new RgbaColor(228, 232, 238), // SelectionForeground
            new RgbaColor(223, 225, 229), // HighlightBackground
            new RgbaColor(30, 31, 34),    // HighlightForeground
        ],
        isLight: false,
        pairedThemeName: "Rider Light",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.JetBrainsRiderDark },
        pairedBuiltInTheme: BuiltInTheme.JetBrainsRiderLight);

    /// <summary>JetBrains Rider Light palette.</summary>
    public static ColorPalette JetBrainsRiderLight { get; } = new(
        "Rider Light",
        [
            new RgbaColor(232, 235, 240), // Canvas
            new RgbaColor(245, 246, 248), // Background
            new RgbaColor(235, 238, 243), // Surface
            new RgbaColor(38, 42, 48),    // ForegroundPrimary
            new RgbaColor(18, 20, 24),    // ForegroundBright
            new RgbaColor(96, 102, 112),  // ForegroundSecondary
            new RgbaColor(128, 134, 144), // ForegroundMuted
            new RgbaColor(156, 162, 172), // GutterText
            new RgbaColor(0, 122, 134),   // AccentCyan
            new RgbaColor(22, 120, 42),   // AccentGreen
            new RgbaColor(0, 51, 179),    // AccentOrange
            new RgbaColor(0, 98, 122),    // AccentBlue
            new RgbaColor(135, 16, 148),  // AccentPurple
            new RgbaColor(158, 104, 0),   // AccentYellow
            new RgbaColor(198, 44, 48),   // AccentRed
            new RgbaColor(210, 214, 222), // Border
            new RgbaColor(178, 208, 248), // SelectionBackground
            new RgbaColor(20, 24, 30),    // SelectionForeground
            new RgbaColor(32, 36, 44),    // HighlightBackground
            new RgbaColor(245, 246, 248), // HighlightForeground
        ],
        isLight: true,
        pairedThemeName: "Rider Dark",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.JetBrainsRiderLight },
        pairedBuiltInTheme: BuiltInTheme.JetBrainsRiderDark);

    /// <summary>Classic high-contrast dark terminal palette.</summary>
    public static ColorPalette TerminalDark { get; } = new(
        "Terminal Dark",
        [
            new RgbaColor(13, 15, 19),    // Canvas
            new RgbaColor(13, 15, 19),    // Background
            new RgbaColor(24, 28, 35),    // Surface
            new RgbaColor(232, 234, 238), // ForegroundPrimary
            new RgbaColor(255, 255, 255), // ForegroundBright
            new RgbaColor(176, 182, 192), // ForegroundSecondary
            new RgbaColor(122, 130, 144), // ForegroundMuted
            new RgbaColor(96, 104, 118),  // GutterText
            new RgbaColor(44, 212, 232),  // AccentCyan
            new RgbaColor(78, 206, 112),  // AccentGreen
            new RgbaColor(235, 158, 84),  // AccentOrange
            new RgbaColor(82, 162, 255),  // AccentBlue
            new RgbaColor(204, 134, 238), // AccentPurple
            new RgbaColor(238, 204, 92),  // AccentYellow
            new RgbaColor(255, 98, 110),  // AccentRed
            new RgbaColor(92, 102, 118),  // Border
            new RgbaColor(64, 136, 224),  // SelectionBackground
            new RgbaColor(13, 15, 19),    // SelectionForeground
            new RgbaColor(240, 242, 246), // HighlightBackground
            new RgbaColor(13, 15, 19),    // HighlightForeground
        ],
        isLight: false,
        pairedThemeName: "Terminal Light",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.TerminalDark },
        pairedBuiltInTheme: BuiltInTheme.TerminalLight);

    /// <summary>Classic light terminal paper palette.</summary>
    public static ColorPalette TerminalLight { get; } = new(
        "Terminal Light",
        [
            new RgbaColor(244, 244, 238), // Canvas
            new RgbaColor(244, 244, 238), // Background
            new RgbaColor(230, 230, 222), // Surface
            new RgbaColor(26, 28, 32),    // ForegroundPrimary
            new RgbaColor(10, 12, 14),    // ForegroundBright
            new RgbaColor(86, 92, 100),   // ForegroundSecondary
            new RgbaColor(124, 130, 138), // ForegroundMuted
            new RgbaColor(146, 152, 160), // GutterText
            new RgbaColor(0, 128, 144),   // AccentCyan
            new RgbaColor(24, 126, 52),   // AccentGreen
            new RgbaColor(184, 86, 12),   // AccentOrange
            new RgbaColor(20, 92, 204),   // AccentBlue
            new RgbaColor(136, 38, 164),  // AccentPurple
            new RgbaColor(168, 116, 0),   // AccentYellow
            new RgbaColor(204, 38, 48),   // AccentRed
            new RgbaColor(148, 154, 164), // Border
            new RgbaColor(168, 206, 246), // SelectionBackground
            new RgbaColor(14, 16, 20),    // SelectionForeground
            new RgbaColor(26, 28, 32),    // HighlightBackground
            new RgbaColor(244, 244, 238), // HighlightForeground
        ],
        isLight: true,
        pairedThemeName: "Terminal Dark",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.TerminalLight },
        pairedBuiltInTheme: BuiltInTheme.TerminalDark);

    /// <summary>Ordered list of all built-in palettes.</summary>
    public static IReadOnlyList<ColorPalette> All { get; } =
    [
        JetBrainsRiderDark,
        JetBrainsRiderLight,
        TerminalDark,
        TerminalLight,
    ];

    /// <summary>Returns the built-in palette matching <paramref name="theme"/>.</summary>
    public static ColorPalette FromBuiltIn(BuiltInTheme theme) => theme switch
    {
        BuiltInTheme.JetBrainsRiderLight => JetBrainsRiderLight,
        BuiltInTheme.TerminalDark => TerminalDark,
        BuiltInTheme.TerminalLight => TerminalLight,
        _ => JetBrainsRiderDark,
    };

    /// <summary>Returns the next built-in theme in menu cycle order.</summary>
    public static BuiltInTheme NextBuiltIn(BuiltInTheme current) => current switch
    {
        BuiltInTheme.JetBrainsRiderDark => BuiltInTheme.JetBrainsRiderLight,
        BuiltInTheme.JetBrainsRiderLight => BuiltInTheme.TerminalDark,
        BuiltInTheme.TerminalDark => BuiltInTheme.TerminalLight,
        _ => BuiltInTheme.JetBrainsRiderDark,
    };

    /// <summary>Attempts to resolve a typed <see cref="ThemeId"/> if it refers to a built-in palette.</summary>
    public static bool TryGetBuiltIn(ThemeId id, [NotNullWhen(true)] out ColorPalette? palette)
    {
        if (id is ThemeId.BuiltIn builtIn)
        {
            palette = FromBuiltIn(builtIn.Theme);
            return true;
        }

        palette = null;
        return false;
    }

    /// <summary>Attempts to resolve a built-in palette by name or alias.</summary>
    public static bool TryGetByAlias(string name, [NotNullWhen(true)] out ColorPalette? palette)
    {
        string normalized = name.Trim().ToLowerInvariant().Replace(' ', '-');
        palette = normalized switch
        {
            "rider" or "rider-dark" or "rider-islands" or "rider-islands-dark" or "jetbrains" or "jetbrains-rider-dark" or "dark" => JetBrainsRiderDark,
            "light" or "rider-light" or "rider-islands-light" or "jetbrains-light" => JetBrainsRiderLight,
            "terminal" or "terminal-dark" or "classic" or "classic-dark" => TerminalDark,
            "terminal-light" or "classic-light" => TerminalLight,
            _ => null,
        };
        return palette is not null;
    }
}
