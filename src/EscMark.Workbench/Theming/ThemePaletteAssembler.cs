using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Theming;

/// <summary>
/// Single source of truth for assembling a 20-slot <see cref="ColorPalette"/> from terminal ANSI colors
/// using EscMark's shared fallback colors and blend ratios.
/// </summary>
internal sealed class ThemePaletteAssembler
{
    /// <summary>Fallback ANSI red accent color.</summary>
    public static readonly RgbaColor FallbackRed = new(247, 84, 100);

    /// <summary>Fallback ANSI green accent color.</summary>
    public static readonly RgbaColor FallbackGreen = new(106, 171, 115);

    /// <summary>Fallback ANSI yellow accent color.</summary>
    public static readonly RgbaColor FallbackYellow = new(229, 192, 123);

    /// <summary>Fallback ANSI blue accent color.</summary>
    public static readonly RgbaColor FallbackBlue = new(86, 168, 245);

    /// <summary>Fallback ANSI purple accent color.</summary>
    public static readonly RgbaColor FallbackPurple = new(199, 125, 187);

    /// <summary>Fallback ANSI cyan accent color.</summary>
    public static readonly RgbaColor FallbackCyan = new(42, 172, 184);

    /// <summary>Shared default assembler instance.</summary>
    public static ThemePaletteAssembler Default { get; } = new();

    /// <summary>Assembles a semantic <see cref="ColorPalette"/> from base background, foreground, and optional ANSI overrides.</summary>
    public ColorPalette Assemble(AnsiSchemeColors scheme)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        RgbaColor bg = scheme.Background;
        RgbaColor fg = scheme.Foreground;

        RgbaColor canvas = scheme.Canvas ?? bg.Blend(new RgbaColor(0, 0, 0), 0.16f);
        RgbaColor surface = bg.Blend(fg, 0.06f);
        RgbaColor fgBright = scheme.ForegroundBright ?? fg.Blend(new RgbaColor(255, 255, 255), 0.15f);
        RgbaColor fgSecondary = scheme.ForegroundSecondary ?? fg.Blend(bg, 0.28f);
        RgbaColor fgMuted = scheme.Muted ?? fg.Blend(bg, 0.48f);
        RgbaColor gutter = fg.Blend(bg, 0.66f);

        RgbaColor red = scheme.Red ?? FallbackRed;
        RgbaColor green = scheme.Green ?? FallbackGreen;
        RgbaColor yellow = scheme.Yellow ?? FallbackYellow;
        RgbaColor orange = yellow.Blend(red, 0.35f);
        RgbaColor blue = scheme.Blue ?? FallbackBlue;
        RgbaColor purple = scheme.Purple ?? FallbackPurple;
        RgbaColor cyan = scheme.Cyan ?? FallbackCyan;
        RgbaColor border = scheme.Border ?? fg.Blend(bg, 0.78f);
        RgbaColor selectionBg = scheme.SelectionBackground ?? blue.Blend(bg, 0.60f);

        return new ColorPalette(
            scheme.Name,
            [
                canvas,
                bg,
                surface,
                fg,
                fgBright,
                fgSecondary,
                fgMuted,
                gutter,
                cyan,
                green,
                orange,
                blue,
                purple,
                yellow,
                red,
                border,
                selectionBg,
                fgBright,
                fgBright,
                bg,
            ],
            id: new ThemeId.ExternalFile { FilePath = scheme.FilePath });
    }

    /// <summary>Normalized terminal scheme color inputs accepted by <see cref="ThemePaletteAssembler"/>.</summary>
    internal sealed class AnsiSchemeColors
    {
        public required string Name { get; init; }

        public required string FilePath { get; init; }

        public required RgbaColor Background { get; init; }

        public required RgbaColor Foreground { get; init; }

        public RgbaColor? Canvas { get; init; }

        public RgbaColor? ForegroundBright { get; init; }

        public RgbaColor? ForegroundSecondary { get; init; }

        public RgbaColor? Muted { get; init; }

        public RgbaColor? Border { get; init; }

        public RgbaColor? SelectionBackground { get; init; }

        public RgbaColor? Red { get; init; }

        public RgbaColor? Green { get; init; }

        public RgbaColor? Yellow { get; init; }

        public RgbaColor? Blue { get; init; }

        public RgbaColor? Purple { get; init; }

        public RgbaColor? Cyan { get; init; }
    }
}
