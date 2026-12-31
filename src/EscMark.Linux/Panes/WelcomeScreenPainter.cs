using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.StartPage;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the interactive Start Page shown when no Markdown document is open.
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
        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        StartPageLayout sp = ctx.Workspace.StartPage;

        int headerLeft = sp.Actions.Count > 0
            ? sp.Actions[0].Bounds.X
            : rect.X + Math.Max(32, (rect.Width - (56 * cellW)) / 2);
        int headerRight = sp.Actions.Count > 0
            ? sp.Actions[^1].Bounds.Right
            : Math.Min(rect.Right - 32, headerLeft + (56 * cellW));
        int headerWidth = Math.Max(cellW * 16, headerRight - headerLeft);
        int headerTop = sp.Actions.Count > 0
            ? Math.Max(rect.Y + 24, sp.Actions[0].Bounds.Y - (int)(cellH * (sp.HasWorkspace ? 5.2f : 3.8f)))
            : rect.Y + Math.Max(48, (rect.Height - (14 * cellH)) / 2);

        AppMetadata metadata = AppMetadata.Current;
        ctx.Batch.DrawTextRun(
            metadata.Name,
            headerLeft,
            headerTop,
            new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold),
            ctx.Palette,
            scaledHeadingLevel: 1);
        ReadOnlySpan<char> tagline = TextTruncator.TruncateToWidth(metadata.Tagline, headerWidth, cellW);
        ctx.Batch.DrawTextRun(tagline, headerLeft, headerTop + (cellH * 1.9f), new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);

        if (sp.HasWorkspace && !string.IsNullOrWhiteSpace(ctx.Workspace.RootDirectory))
        {
            string wsText = $"Workspace: {ctx.Workspace.RootDirectory}";
            ReadOnlySpan<char> wsTruncated = TextTruncator.TruncateToWidth(wsText, headerWidth, smallCellW);
            ctx.Batch.DrawSmallText(wsTruncated, headerLeft, headerTop + (cellH * 3.3f), ctx.Palette[ColorSlot.ForegroundMuted]);
        }

        StartPageAction? hoveredAction = ctx.Chrome.Hover.StartPageAction;
        for (int i = 0; i < sp.Actions.Count; i++)
        {
            StartPageButton btn = sp.Actions[i];
            bool isHovered = hoveredAction == btn.Action;
            bool isPrimary = btn.Action == StartPageAction.OpenFile;
            ctx.Style.DrawButtonChrome(ctx, btn.Bounds, isHovered, isActive: false, isPrimary: isPrimary);

            ColorSlot labelSlot = isPrimary
                ? ColorSlot.Background
                : isHovered
                    ? ColorSlot.ForegroundBright
                    : ColorSlot.ForegroundPrimary;
            float textY = btn.Bounds.Y + ((btn.Bounds.Height - cellH) * 0.5f);
            int padX = Math.Max(10, cellW);
            int shortcutW = string.IsNullOrEmpty(btn.Shortcut) ? 0 : (btn.Shortcut.Length * smallCellW) + 12;
            int labelMaxPx = Math.Max(cellW * 4, btn.Bounds.Width - (padX * 2) - shortcutW);

            ReadOnlySpan<char> label = TextTruncator.TruncateToWidth(btn.Label, labelMaxPx, cellW);
            ctx.Batch.DrawTextRun(
                label,
                btn.Bounds.X + padX,
                textY,
                new TextStyle(labelSlot, Flags: TextStyleFlags.Bold),
                ctx.Palette);

            if (!string.IsNullOrEmpty(btn.Shortcut) && btn.Bounds.Width >= (label.Length * cellW) + shortcutW + (padX * 2))
            {
                float shortcutX = btn.Bounds.Right - padX - (btn.Shortcut.Length * smallCellW);
                RgbaColor shortcutColor = isPrimary
                    ? ctx.Palette[ColorSlot.Background].WithAlpha(215)
                    : ctx.Palette[ColorSlot.ForegroundMuted];
                ctx.Batch.DrawSmallText(btn.Shortcut, shortcutX, textY, shortcutColor);
            }
        }

        bool hasRecents = sp.RecentFiles.Count > 0 || sp.RecentFolders.Count > 0;
        if (sp.RecentFiles.Count > 0)
        {
            PaintRecentSection(
                ctx,
                "Recent Files",
                sp.RecentFiles,
                ctx.Chrome.Hover.StartPageRecentFileIndex,
                cellW,
                cellH,
                smallCellW);
        }

        if (sp.RecentFolders.Count > 0)
        {
            PaintRecentSection(
                ctx,
                "Recent Folders",
                sp.RecentFolders,
                ctx.Chrome.Hover.StartPageRecentFolderIndex,
                cellW,
                cellH,
                smallCellW);
        }

        if (!hasRecents)
        {
            int tipsTop = sp.Actions.Count > 0
                ? sp.Actions[^1].Bounds.Bottom + (int)(cellH * 1.6f)
                : headerTop + (int)(cellH * 5.0f);
            PaintQuickTips(ctx, headerLeft, tipsTop, headerWidth, cellW, cellH);
        }

        ctx.Flush();
    }

    private static void PaintRecentSection(
        PaintContext ctx,
        string sectionTitle,
        IReadOnlyList<StartPageEntry> entries,
        int? hoveredIndex,
        int cellW,
        int cellH,
        int smallCellW)
    {
        PaneRect firstBounds = entries[0].Bounds;
        ctx.Batch.DrawSmallText(
            sectionTitle,
            firstBounds.X + 4,
            firstBounds.Y - cellH - 4,
            ctx.Palette[ColorSlot.ForegroundSecondary]);

        for (int i = 0; i < entries.Count; i++)
        {
            StartPageEntry entry = entries[i];
            PaneRect row = entry.Bounds;
            bool isHovered = hoveredIndex == i;
            if (isHovered)
            {
                RgbaColor hoverFill = ctx.Palette[ColorSlot.Surface].WithAlpha(165);
                if (ctx.Style.HasRoundedButtons)
                {
                    ctx.Batch.AddRoundedRect(row.X, row.Y, row.Width, row.Height, CornerRadiusKind.Pill, hoverFill);
                }
                else
                {
                    ctx.Batch.AddRect(row, hoverFill);
                }
            }

            int padX = Math.Max(8, cellW);
            float textY = row.Y + ((row.Height - cellH) * 0.5f);
            int maxRowPx = Math.Max(cellW * 6, row.Width - (padX * 2));
            int parentReservePx = string.IsNullOrWhiteSpace(entry.ParentDirectory)
                ? 0
                : Math.Min(maxRowPx / 2, (entry.ParentDirectory.Length * smallCellW) + 16);
            int nameMaxPx = Math.Max(cellW * 6, maxRowPx - parentReservePx);

            ReadOnlySpan<char> name = TextTruncator.TruncateToWidth(entry.DisplayName, nameMaxPx, cellW);
            ctx.Batch.DrawTextRun(
                name,
                row.X + padX,
                textY,
                new TextStyle(isHovered ? ColorSlot.ForegroundBright : ColorSlot.ForegroundPrimary),
                ctx.Palette);

            if (!string.IsNullOrWhiteSpace(entry.ParentDirectory) && row.Width - (padX * 2) - (name.Length * cellW) > smallCellW * 8)
            {
                int availParentPx = Math.Max(smallCellW * 4, row.Width - (padX * 2) - (name.Length * cellW) - 12);
                ReadOnlySpan<char> parent = TextTruncator.TruncateToWidth(entry.ParentDirectory, availParentPx, smallCellW);
                float parentX = row.Right - padX - (parent.Length * smallCellW);
                ctx.Batch.DrawSmallText(parent, parentX, textY, ctx.Palette[ColorSlot.ForegroundMuted]);
            }
        }
    }

    private static void PaintQuickTips(PaintContext ctx, int startX, int startY, int maxWidth, int cellW, int cellH)
    {
        ReadOnlySpan<(string Key, string Desc)> tips =
        [
            ("Drag & Drop", "Drop a Markdown file or folder onto the window to open it"),
            ("Ctrl+P / ff", "Fuzzy file finder across the active workspace"),
            ("Ctrl+B / Space+e", "Toggle the workspace file tree"),
            ("Ctrl+F / /", "Find text in editor and preview (n / N next/prev)"),
            ("?", "Show all keybindings and navigation shortcuts"),
        ];

        int keyColPx = 18 * cellW;
        int descMaxPx = Math.Max(cellW * 12, maxWidth - keyColPx);
        float y = startY;
        foreach ((string key, string desc) in tips)
        {
            ctx.Batch.DrawTextRun(key, startX, y, new TextStyle(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold), ctx.Palette);
            ReadOnlySpan<char> truncatedDesc = TextTruncator.TruncateToWidth(desc, descMaxPx, cellW);
            ctx.Batch.DrawTextRun(truncatedDesc, startX + keyColPx, y, new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
            y += cellH * 1.3f;
        }
    }
}
