using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the left sidebar including Files and Outline tabs, directory filter strip, heading outline, and scrollbar.
/// </summary>
internal sealed class FileTreePainter : IPanePainter
{
    /// <inheritdoc />
    public void Paint(PaintContext ctx, PaneRect rect)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int inset = ctx.Style.GetInnerClipInsetPx(cellW);
        var innerRect = new PaneRect(rect.X + inset, rect.Y + inset, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - (inset * 2)));
        int headerH = ctx.Layout.PaneHeaderHeightPx;

        if (!ctx.Style.HasCardFrames && !ctx.Style.HeavyBoxDrawing)
        {
            using var bgClip = ClipScope.Enter(ctx, innerRect);
            ctx.Batch.Reset();
            ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Canvas]);
            ctx.Flush();
        }

        IWorkspaceView workspace = ctx.Workspace;
        if (headerH > 0)
        {
            using var headerClip = ClipScope.Enter(ctx, innerRect);
            ctx.Batch.Reset();
            if (workspace.FilesTabBounds.IsVisible && workspace.OutlineTabBounds.IsVisible)
            {
                PaintSidebarTabs(ctx, workspace, rect, headerH, cellW, cellH);
            }
            else
            {
                string workspaceTitle = workspace.HasWorkspace
                    ? Path.GetFileName(workspace.RootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                    : "No Folder";
                if (string.IsNullOrEmpty(workspaceTitle))
                {
                    workspaceTitle = "Workspace";
                }

                string fileCountText = workspace.HasWorkspace ? FormatFileCount(workspace.VisibleNodes) : string.Empty;
                ctx.Style.DrawPaneHeader(ctx, rect, headerH, workspaceTitle, fileCountText, ctx.Chrome.Focus == PaneFocus.FileTree);
            }

            ctx.Flush();
        }

        var bodyClip = new PaneRect(rect.X + inset, rect.Y + headerH, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - headerH - inset));
        using var clip = ClipScope.Enter(ctx, bodyClip);
        ctx.Batch.Reset();

        int topOffset = ctx.Layout.TreeContentTopOffsetPx;

        if (workspace.ActiveSidebarTab == SidebarTab.Outline)
        {
            PaintOutline(ctx, workspace, rect, topOffset, cellW, cellH);
            ctx.Flush();
            return;
        }

        if (!workspace.HasWorkspace)
        {
            ctx.Batch.DrawTextRun(
                TextTruncator.TruncateToWidth("No folder open", rect.Width - 28, cellW),
                rect.X + 14,
                rect.Y + topOffset + 4,
                new TextStyle(ColorSlot.ForegroundSecondary, Flags: TextStyleFlags.Bold),
                ctx.Palette);
            ctx.Batch.DrawTextRun(
                TextTruncator.TruncateToWidth("Ctrl+Shift+O to open folder", rect.Width - 28, cellW),
                rect.X + 14,
                rect.Y + topOffset + cellH + 8,
                new TextStyle(ColorSlot.ForegroundMuted),
                ctx.Palette);
            ctx.Flush();
            return;
        }

        if (!string.IsNullOrEmpty(workspace.FilterQuery))
        {
            int filterY = rect.Y + headerH + 2;
            var filterRect = new PaneRect(rect.X + 8, filterY, Math.Max(1, rect.Width - 16), cellH + 4);
            FillRowBox(ctx, filterRect, ctx.Palette[ColorSlot.Surface]);
            ctx.Batch.DrawTextRun(
                TextTruncator.TruncateToWidth($"/{workspace.FilterQuery}", rect.Width - 28, cellW),
                rect.X + 14,
                filterY + 2,
                new TextStyle(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold),
                ctx.Palette);
        }

        IReadOnlyList<FileTreeNode> nodes = workspace.VisibleNodes;
        if (nodes.Count == 0)
        {
            ctx.Batch.DrawTextRun("No markdown files", rect.X + 14, rect.Y + topOffset + 4, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            ctx.Flush();
            return;
        }

        int listBottomReserve = workspace.IsScanTruncated ? cellH + 6 : 0;
        PaintNodes(ctx, workspace, nodes, rect, topOffset, listBottomReserve, cellW, cellH);
        if (workspace.IsScanTruncated)
        {
            int noteY = rect.Bottom - cellH - 4;
            int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
            ctx.Batch.AddRect(rect.X + inset, noteY - 2, Math.Max(1, rect.Width - (inset * 2)), cellH + 6, ctx.Palette[ColorSlot.Canvas]);
            ctx.Batch.DrawSmallText(
                TextTruncator.TruncateToWidth("Folder scan truncated", rect.Width - 20, smallCellW),
                rect.X + 10,
                noteY + 2,
                ctx.Palette[ColorSlot.ForegroundMuted]);
        }

        if (workspace.ComputeScrollbarGeometry() is { } scrollbar)
        {
            ctx.Style.DrawScrollbar(
                ctx,
                scrollbar,
                ctx.Chrome.Hover.Scrollbar == PaneFocus.FileTree,
                workspace.IsScrollbarDragging);
        }

        ctx.Flush();
    }

    private static void PaintSidebarTabs(
        PaintContext ctx,
        IWorkspaceView workspace,
        PaneRect rect,
        int headerH,
        int cellW,
        int cellH)
    {
        RgbaColor border = ctx.Palette[ColorSlot.Border].WithAlpha(150);
        ctx.Batch.AddRect(rect.X + 1, rect.Y + headerH - 1, Math.Max(1, rect.Width - 2), 1, border);

        SidebarTab active = workspace.ActiveSidebarTab;
        SidebarTab? hovered = ctx.Chrome.Hover.SidebarTab;

        PaintSidebarTabItem(ctx, workspace.FilesTabBounds, "Files", active == SidebarTab.Files, hovered == SidebarTab.Files, cellW, cellH);
        PaintSidebarTabItem(ctx, workspace.OutlineTabBounds, "Outline", active == SidebarTab.Outline, hovered == SidebarTab.Outline, cellW, cellH);

        int rightStart = Math.Max(workspace.FilesTabBounds.Right, workspace.OutlineTabBounds.Right) + 8;
        int availRight = rect.Right - rightStart - 10;
        if (availRight >= cellW * 4)
        {
            string countText = active == SidebarTab.Outline
                ? FormatHeadingCount(ctx.Document.HasOpenDocument ? ctx.Document.Layout.Headings.Count : 0)
                : workspace.HasWorkspace
                    ? FormatFileCount(workspace.VisibleNodes)
                    : string.Empty;
            if (countText.Length > 0 && countText.Length * cellW <= availRight)
            {
                float cy = rect.Y + ((headerH - cellH) * 0.5f);
                ctx.Batch.DrawTextRun(
                    countText,
                    rect.Right - 10 - (countText.Length * cellW),
                    cy,
                    new TextStyle(ColorSlot.ForegroundMuted),
                    ctx.Palette);
            }
        }
    }

    private static void PaintSidebarTabItem(
        PaintContext ctx,
        PaneRect tabRect,
        string label,
        bool isActive,
        bool isHovered,
        int cellW,
        int cellH)
    {
        if (isHovered && !isActive)
        {
            FillRowBox(ctx, tabRect, ctx.Palette[ColorSlot.Surface].WithAlpha(120));
        }

        if (isActive)
        {
            ctx.Batch.AddRect(tabRect.X + 4, tabRect.Bottom - 2, Math.Max(1, tabRect.Width - 8), 2, ctx.Palette[ctx.Style.AccentSlots.ActiveItemIndicator]);
        }

        ColorSlot fg = isActive
            ? ColorSlot.ForegroundBright
            : isHovered
                ? ColorSlot.ForegroundPrimary
                : ColorSlot.ForegroundSecondary;
        TextStyleFlags flags = isActive ? TextStyleFlags.Bold : TextStyleFlags.None;
        float tx = tabRect.X + ((tabRect.Width - (label.Length * cellW)) * 0.5f);
        float ty = tabRect.Y + ((tabRect.Height - cellH) * 0.5f);
        ctx.Batch.DrawTextRun(label, tx, ty, new TextStyle(fg, Flags: flags), ctx.Palette);
    }

    private static void PaintOutline(
        PaintContext ctx,
        IWorkspaceView workspace,
        PaneRect rect,
        int topOffset,
        int cellW,
        int cellH)
    {
        IReadOnlyList<DocumentHeading> headings = ctx.Document.Layout.Headings;
        if (!ctx.Document.HasOpenDocument || headings.Count == 0)
        {
            ctx.Batch.DrawTextRun(
                "No headings",
                rect.X + 14,
                rect.Y + topOffset + 4,
                new TextStyle(ColorSlot.ForegroundMuted),
                ctx.Palette);
            return;
        }

        float scrollPx = workspace.OutlineScrollOffsetPx;
        int firstVisible = Math.Max(0, (int)MathF.Floor(scrollPx / cellH));
        int lastVisible = Math.Min(headings.Count - 1, firstVisible + ((rect.Height - topOffset) / cellH) + 2);
        int padX = ctx.Style.HasCardFrames ? 6 : ctx.Style.GetInnerClipInsetPx(cellW);
        RgbaColor activeIndicator = ctx.Palette[ctx.Style.AccentSlots.ActiveItemIndicator];

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            DocumentHeading heading = headings[i];
            float rowY = rect.Y + topOffset + (i * cellH) - scrollPx;
            if (rowY + cellH < rect.Y + topOffset || rowY > rect.Bottom)
            {
                continue;
            }

            bool isActive = i == workspace.ActiveOutlineHeadingIndex;
            bool isHovered = ctx.Chrome.Hover.OutlineIndex == i;

            if (isActive)
            {
                FillRowBox(
                    ctx,
                    new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH),
                    ctx.Palette[ColorSlot.Surface]);
                ctx.Batch.AddRect(rect.X + padX, (int)rowY + 3, 2, Math.Max(1, cellH - 6), activeIndicator);
            }
            else if (isHovered)
            {
                FillRowBox(
                    ctx,
                    new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH),
                    ctx.Palette[ColorSlot.Surface].WithAlpha(95));
            }

            int indentLevel = Math.Max(0, heading.Level - 1);
            int indentPx = indentLevel * cellW * 2;
            float textX = rect.X + 12 + indentPx;
            int availPx = Math.Max(cellW, rect.Width - 24 - indentPx);

            ColorSlot fg = isActive
                ? ColorSlot.ForegroundBright
                : heading.Level switch
                {
                    1 => ColorSlot.AccentBlue,
                    2 => ColorSlot.AccentGreen,
                    3 => ColorSlot.ForegroundPrimary,
                    _ => ColorSlot.ForegroundSecondary,
                };
            TextStyleFlags flags = isActive || heading.Level == 1 ? TextStyleFlags.Bold : TextStyleFlags.None;
            ctx.Batch.DrawTextRun(
                TextTruncator.TruncateToWidth(heading.Title, availPx, cellW),
                textX,
                rowY,
                new TextStyle(fg, Flags: flags),
                ctx.Palette);
        }
    }

    private static string FormatFileCount(IReadOnlyList<FileTreeNode> nodes)
    {
        int fileCount = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Kind == FileEntryKind.MarkdownFile)
            {
                fileCount++;
            }
        }

        return fileCount == 1 ? "1 file" : $"{fileCount} files";
    }

    private static string FormatHeadingCount(int count)
        => count == 1 ? "1 heading" : $"{count} headings";

    private static void PaintNodes(
        PaintContext ctx,
        IWorkspaceView workspace,
        IReadOnlyList<FileTreeNode> nodes,
        PaneRect rect,
        int topOffset,
        int bottomReserve,
        int cellW,
        int cellH)
    {
        float treeScrollPx = workspace.ScrollOffsetPx;
        int visibleHeight = Math.Max(0, rect.Height - topOffset - bottomReserve);
        int firstVisible = Math.Max(0, (int)MathF.Floor(treeScrollPx / cellH));
        int lastVisible = Math.Min(nodes.Count - 1, firstVisible + (visibleHeight / cellH) + 2);
        int padX = ctx.Style.HasCardFrames ? 6 : ctx.Style.GetInnerClipInsetPx(cellW);
        bool treeFocused = ctx.Chrome.Focus == PaneFocus.FileTree;
        int clipBottom = rect.Bottom - bottomReserve;

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            FileTreeNode node = nodes[i];
            float rowY = rect.Y + topOffset + (i * cellH) - treeScrollPx;
            if (rowY + cellH < rect.Y + topOffset || rowY > clipBottom)
            {
                continue;
            }

            bool isSelected = i == workspace.SelectedIndex;
            bool isHovered = ctx.Chrome.Hover.FileTreeRowIndex == i;
            bool isOpenFile = ctx.Document.ActiveFile is { } open
                && open.FullPath.Equals(node.Id.FullPath, StringComparison.Ordinal);

            if (isSelected)
            {
                RgbaColor selBg = treeFocused
                    ? ctx.Palette[ctx.Style.AccentSlots.FocusedRowBackground]
                    : ctx.Palette[ColorSlot.Surface];
                FillRowBox(ctx, new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH), selBg);
            }
            else if (isHovered)
            {
                FillRowBox(ctx, new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH), ctx.Palette[ColorSlot.Surface].WithAlpha(95));
            }

            if (isOpenFile)
            {
                ctx.Batch.AddRect(rect.X + padX, (int)rowY + 3, 2, Math.Max(1, cellH - 6), ctx.Palette[ctx.Style.AccentSlots.ActiveItemIndicator]);
            }

            if (node.Depth > 0)
            {
                RgbaColor guideColor = ctx.Palette[ColorSlot.Border].WithAlpha(85);
                for (int d = 0; d < node.Depth; d++)
                {
                    int guideX = rect.X + 10 + (d * 2 * cellW) + (cellW / 2);
                    ctx.Batch.AddRect(guideX, (int)rowY, 1, cellH, guideColor);
                }
            }

            ColorSlot fg = isSelected && treeFocused
                ? ctx.Style.AccentSlots.FocusedRowForeground
                : node.Kind == FileEntryKind.Directory
                    ? ctx.Style.AccentSlots.DirectoryItemForeground
                    : isOpenFile
                        ? ctx.Style.AccentSlots.ActiveItemIndicator
                        : ColorSlot.ForegroundPrimary;
            TextStyle rowStyle = new(fg, Flags: isOpenFile ? TextStyleFlags.Bold : TextStyleFlags.None);

            int indentPx = node.Depth * 2 * cellW;
            float textX = rect.X + 10 + indentPx;
            int availPx = Math.Max(cellW, rect.Width - 24 - indentPx);
            if (node.Kind == FileEntryKind.Directory)
            {
                textX = ctx.Batch.DrawTextRun(node.IsExpanded ? "v " : "> ", textX, rowY, rowStyle, ctx.Palette);
            }
            else
            {
                textX += cellW * 2;
            }

            availPx = Math.Max(cellW, availPx - (cellW * 2));
            ctx.Batch.DrawTextRun(TextTruncator.TruncateToWidth(node.Name, availPx, cellW), textX, rowY, rowStyle, ctx.Palette);
        }
    }

    private static void FillRowBox(PaintContext ctx, PaneRect rect, RgbaColor fill)
    {
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, fill);
        }
        else
        {
            ctx.Batch.AddRect(rect, fill);
        }
    }
}
