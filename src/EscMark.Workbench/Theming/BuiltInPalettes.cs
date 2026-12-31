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

    /// <summary>Monochrome Zinc dark palette inspired by shadcn/ui.</summary>
    public static ColorPalette ShadcnDark { get; } = new(
        "Shadcn Dark",
        [
            new RgbaColor(5, 5, 7),       // Canvas
            new RgbaColor(9, 9, 11),      // Background (#09090b Zinc-950)
            new RgbaColor(24, 24, 27),    // Surface (#18181b Zinc-900)
            new RgbaColor(228, 228, 231), // ForegroundPrimary (#e4e4e7 Zinc-200)
            new RgbaColor(250, 250, 250), // ForegroundBright (#fafafa Zinc-50)
            new RgbaColor(161, 161, 170), // ForegroundSecondary (#a1a1aa Zinc-400)
            new RgbaColor(124, 124, 134), // ForegroundMuted (Zinc-500+, AA contrast)
            new RgbaColor(82, 82, 91),    // GutterText (#52525b Zinc-600)
            new RgbaColor(34, 211, 238),  // AccentCyan (Cyan-400)
            new RgbaColor(74, 222, 128),  // AccentGreen (Green-400)
            new RgbaColor(251, 146, 60),  // AccentOrange (Orange-400)
            new RgbaColor(96, 165, 250),  // AccentBlue (Blue-400)
            new RgbaColor(192, 132, 252), // AccentPurple (Purple-400)
            new RgbaColor(250, 204, 21),  // AccentYellow (Yellow-400)
            new RgbaColor(248, 113, 113), // AccentRed (Red-400)
            new RgbaColor(39, 39, 42),    // Border (#27272a Zinc-800)
            new RgbaColor(63, 63, 70),    // SelectionBackground (#3f3f46 Zinc-700)
            new RgbaColor(250, 250, 250), // SelectionForeground (#fafafa Zinc-50)
            new RgbaColor(250, 250, 250), // HighlightBackground (#fafafa primary)
            new RgbaColor(24, 24, 27),    // HighlightForeground (#18181b primary-foreground)
        ],
        isLight: false,
        pairedThemeName: "Shadcn Light",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.ShadcnDark },
        pairedBuiltInTheme: BuiltInTheme.ShadcnLight);

    /// <summary>Monochrome Zinc light palette inspired by shadcn/ui.</summary>
    public static ColorPalette ShadcnLight { get; } = new(
        "Shadcn Light",
        [
            new RgbaColor(244, 244, 245), // Canvas (#f4f4f5 Zinc-100)
            new RgbaColor(255, 255, 255), // Background (#ffffff)
            new RgbaColor(244, 244, 245), // Surface (#f4f4f5 Zinc-100)
            new RgbaColor(24, 24, 27),    // ForegroundPrimary (#18181b Zinc-900)
            new RgbaColor(9, 9, 11),      // ForegroundBright (#09090b Zinc-950)
            new RgbaColor(82, 82, 91),    // ForegroundSecondary (#52525b Zinc-600)
            new RgbaColor(113, 113, 122), // ForegroundMuted (#71717a Zinc-500)
            new RgbaColor(161, 161, 170), // GutterText (#a1a1aa Zinc-400)
            new RgbaColor(8, 145, 178),   // AccentCyan (Cyan-600)
            new RgbaColor(22, 163, 74),   // AccentGreen (Green-600)
            new RgbaColor(234, 88, 12),   // AccentOrange (Orange-600)
            new RgbaColor(37, 99, 235),   // AccentBlue (Blue-600)
            new RgbaColor(147, 51, 234),  // AccentPurple (Purple-600)
            new RgbaColor(202, 138, 4),   // AccentYellow (Yellow-600)
            new RgbaColor(220, 38, 38),   // AccentRed (Red-600)
            new RgbaColor(228, 228, 231), // Border (#e4e4e7 Zinc-200)
            new RgbaColor(212, 212, 216), // SelectionBackground (#d4d4d8 Zinc-300)
            new RgbaColor(9, 9, 11),      // SelectionForeground (#09090b Zinc-950)
            new RgbaColor(24, 24, 27),    // HighlightBackground (#18181b primary)
            new RgbaColor(250, 250, 250), // HighlightForeground (#fafafa primary-foreground)
        ],
        isLight: true,
        pairedThemeName: "Shadcn Dark",
        id: new ThemeId.BuiltIn { Theme = BuiltInTheme.ShadcnLight },
        pairedBuiltInTheme: BuiltInTheme.ShadcnDark);

    /// <summary>Ordered list of all built-in palettes.</summary>
    public static IReadOnlyList<ColorPalette> All { get; } =
    [
        JetBrainsRiderDark,
        JetBrainsRiderLight,
        TerminalDark,
        TerminalLight,
        ShadcnDark,
        ShadcnLight,
    ];

    /// <summary>Returns the built-in palette matching <paramref name="theme"/>.</summary>
    public static ColorPalette FromBuiltIn(BuiltInTheme theme) => theme switch
    {
        BuiltInTheme.JetBrainsRiderLight => JetBrainsRiderLight,
        BuiltInTheme.TerminalDark => TerminalDark,
        BuiltInTheme.TerminalLight => TerminalLight,
        BuiltInTheme.ShadcnDark => ShadcnDark,
        BuiltInTheme.ShadcnLight => ShadcnLight,
        _ => JetBrainsRiderDark,
    };

    /// <summary>Returns the next built-in theme in menu cycle order.</summary>
    public static BuiltInTheme NextBuiltIn(BuiltInTheme current) => current switch
    {
        BuiltInTheme.JetBrainsRiderDark => BuiltInTheme.JetBrainsRiderLight,
        BuiltInTheme.JetBrainsRiderLight => BuiltInTheme.TerminalDark,
        BuiltInTheme.TerminalDark => BuiltInTheme.TerminalLight,
        BuiltInTheme.TerminalLight => BuiltInTheme.ShadcnDark,
        BuiltInTheme.ShadcnDark => BuiltInTheme.ShadcnLight,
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
            "shadcn" or "shadcn-dark" or "zinc" or "zinc-dark" => ShadcnDark,
            "shadcn-light" or "zinc-light" => ShadcnLight,
            _ => null,
        };
        return palette is not null;
    }
}
