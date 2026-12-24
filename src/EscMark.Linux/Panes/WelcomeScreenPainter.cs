using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the centered welcome screen shown when no markdown document is open.
/// </summary>
internal sealed class WelcomeScreenPainter : IPanePainter
{
    /// <inheritdoc />
    public void Paint(PaintContext ctx, PaneRect rect)
    {
        using var clip = ClipScope.Enter(ctx, rect);
        ctx.Batch.Reset();

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int startX = rect.X + Math.Max(32, (rect.Width - (56 * cellW)) / 2);
        int startY = rect.Y + Math.Max(48, (rect.Height - (14 * cellH)) / 2);

        AppMetadata metadata = AppMetadata.Current;
        ctx.Batch.DrawTextRun(metadata.Name, startX, startY, new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold), ctx.Palette);
        ctx.Batch.DrawTextRun(metadata.Tagline, startX, startY + (cellH * 1.4f), new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
        ctx.Batch.DrawTextRun($"Workspace: {ctx.Workspace.RootDirectory}", startX, startY + (cellH * 3.0f), new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);

        ReadOnlySpan<(string Key, string Desc)> hints =
        [
            ("Click / Enter", "Open markdown file in Split H mode"),
            ("Bottom Bar / View", "Switch Preview, Split H, Split V, Edit, Dark/Light"),
            ("View -> Style", "Switch between Flat, Classic TUI, and Islands styles"),
            ("Ctrl+P / ff", "Fuzzy file finder"),
            ("Ctrl+B / Space+e", "Toggle file tree"),
            ("Ctrl+F / /", "Search in document (n / N next/prev)"),
            ("[ / ]", "Jump to previous / next heading"),
            ("o / Click link", "Open link picker or click links directly"),
            ("?", "Show all keybindings"),
        ];

        float y = startY + (cellH * 5.0f);
        foreach ((string key, string desc) in hints)
        {
            ctx.Batch.DrawTextRun(key.PadRight(20), startX, y, new TextStyle(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold), ctx.Palette);
            ctx.Batch.DrawTextRun(desc, startX + (20 * cellW), y, new TextStyle(ColorSlot.ForegroundPrimary), ctx.Palette);
            y += cellH * 1.15f;
        }

        ctx.Flush();
    }
}
