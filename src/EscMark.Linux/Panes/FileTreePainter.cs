using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the workspace markdown file tree sidebar including optional filter strip and scrollbar.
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
            string workspaceTitle = Path.GetFileName(workspace.RootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(workspaceTitle))
            {
                workspaceTitle = "Workspace";
            }

            int fileCount = 0;
            IReadOnlyList<FileTreeNode> allNodes = workspace.VisibleNodes;
            for (int i = 0; i < allNodes.Count; i++)
            {
                if (allNodes[i].Kind == FileEntryKind.MarkdownFile)
                {
                    fileCount++;
                }
            }

            string fileCountText = fileCount == 1 ? "1 file" : $"{fileCount} files";
            using var headerClip = ClipScope.Enter(ctx, innerRect);
            ctx.Batch.Reset();
            ctx.Style.DrawPaneHeader(ctx, rect, headerH, workspaceTitle, fileCountText, ctx.Chrome.Focus == PaneFocus.FileTree);
            ctx.Flush();
        }

        var bodyClip = new PaneRect(rect.X + inset, rect.Y + headerH, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - headerH - inset));
        using var clip = ClipScope.Enter(ctx, bodyClip);
        ctx.Batch.Reset();

        int topOffset = ctx.Layout.TreeContentTopOffsetPx;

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

        PaintNodes(ctx, workspace, nodes, rect, topOffset, cellW, cellH);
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

    private static void PaintNodes(
        PaintContext ctx,
        IWorkspaceView workspace,
        IReadOnlyList<FileTreeNode> nodes,
        PaneRect rect,
        int topOffset,
        int cellW,
        int cellH)
    {
        float treeScrollPx = workspace.ScrollOffsetPx;
        int firstVisible = Math.Max(0, (int)MathF.Floor(treeScrollPx / cellH));
        int lastVisible = Math.Min(nodes.Count - 1, firstVisible + ((rect.Height - topOffset) / cellH) + 2);
        int padX = ctx.Style.HasCardFrames ? 6 : ctx.Style.GetInnerClipInsetPx(cellW);
        bool treeFocused = ctx.Chrome.Focus == PaneFocus.FileTree;

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            FileTreeNode node = nodes[i];
            float rowY = rect.Y + topOffset + (i * cellH) - treeScrollPx;
            if (rowY + cellH < rect.Y + topOffset || rowY > rect.Bottom)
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
                    ? ctx.Palette[ColorSlot.SelectionBackground]
                    : ctx.Palette[ColorSlot.Surface];
                FillRowBox(ctx, new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH), selBg);
            }
            else if (isHovered)
            {
                FillRowBox(ctx, new PaneRect(rect.X + padX, (int)rowY, Math.Max(1, rect.Width - (padX * 2)), cellH), ctx.Palette[ColorSlot.Surface].WithAlpha(95));
            }

            if (isOpenFile)
            {
                ctx.Batch.AddRect(rect.X + padX, (int)rowY + 3, 2, Math.Max(1, cellH - 6), ctx.Palette[ColorSlot.AccentCyan]);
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
                ? ColorSlot.SelectionForeground
                : node.Kind == FileEntryKind.Directory
                    ? ColorSlot.AccentBlue
                    : isOpenFile
                        ? ColorSlot.AccentCyan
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
