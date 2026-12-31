using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Preview;

/// <summary>
/// Manages per-code-block horizontal scroll offsets, scrollbar dragging, and copy-feedback timing in the preview pane.
/// </summary>
internal sealed class CodeBlockViewport
{
    private static readonly TimeSpan CopyFeedbackDuration = TimeSpan.FromMilliseconds(WorkbenchMetrics.CopyFeedbackDurationMs);

    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<CodeBlockId, float> _scrollX = [];
    private long _copiedTimestamp;
    private int _dragOffsetX;

    /// <summary>Creates a new code block viewport state object.</summary>
    public CodeBlockViewport(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Identifier of the code block displaying temporary "Copied" feedback, if any.</summary>
    public CodeBlockId? CopiedBlockId { get; private set; }

    /// <summary>Identifier of the code block whose horizontal scrollbar is being dragged, if any.</summary>
    public CodeBlockId? DraggingScrollbarId { get; private set; }

    /// <summary>Whether copy-feedback confirmation timing is active.</summary>
    public bool HasPendingTimer => CopiedBlockId is not null;

    /// <summary>Resets scroll offsets, dragging state, and copy feedback.</summary>
    public void Reset()
    {
        _scrollX.Clear();
        CopiedBlockId = null;
        _copiedTimestamp = 0;
        DraggingScrollbarId = null;
        _dragOffsetX = 0;
    }

    /// <summary>Clears expired copy-feedback confirmation state.</summary>
    public bool Tick()
    {
        if (CopiedBlockId is not null && _timeProvider.GetElapsedTime(_copiedTimestamp) >= CopyFeedbackDuration)
        {
            CopiedBlockId = null;
            return true;
        }

        return false;
    }

    /// <summary>Marks <paramref name="id"/> as recently copied for confirmation display.</summary>
    public void MarkCopied(CodeBlockId id)
    {
        CopiedBlockId = id;
        _copiedTimestamp = _timeProvider.GetTimestamp();
    }

    /// <summary>Returns the current horizontal scroll offset in physical pixels for <paramref name="id"/>.</summary>
    public float GetScrollX(CodeBlockId id)
        => _scrollX.TryGetValue(id, out float px) ? px : 0f;

    /// <summary>Returns the maximum horizontal scroll offset in physical pixels for <paramref name="block"/>.</summary>
    public float GetMaxScrollX(CodeBlockRegion block, int cellWidthPx)
        => block.NeedsHorizontalScroll
            ? Math.Max(0f, (block.Frame.MaxContentColumns - block.Frame.BoxContentColumns) * cellWidthPx)
            : 0f;

    /// <summary>Computes frame, content clip, and horizontal scrollbar bounds for <paramref name="block"/>.</summary>
    public CodeBlockVisualBounds ComputeVisualBounds(
        CodeBlockRegion block,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(lineMetrics);

        int cellW = geometry.CellWidthPx;
        (int contentX, int contentW) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartX = contentX + geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);

        int boxLeftX = textStartX + (block.Frame.BlockquoteColumns * cellW);
        int desiredRightX = textStartX + (block.Frame.BoxEndColumn * cellW);
        int maxRightX = Math.Min(
            contentX + contentW - 8,
            geometry.PreviewRect.Right - geometry.ScrollbarTrackWidthPx - geometry.ScrollbarRightInsetPx - 4);
        int boxRightX = Math.Max(boxLeftX + (cellW * 10), Math.Min(desiredRightX, maxRightX));

        int bodyTop = geometry.PreviewRect.Y + geometry.DocumentHeaderHeightPx + geometry.PanePaddingY - (int)previewScrollPx;
        int headerY = bodyTop + lineMetrics.GetLineTopY(block.Frame.HeaderLineIndex);
        int headerH = lineMetrics.GetLineHeight(block.Frame.HeaderLineIndex);
        int footerY = bodyTop + lineMetrics.GetLineTopY(block.Frame.EndLineIndex);
        int footerH = lineMetrics.GetLineHeight(block.Frame.EndLineIndex);

        int boxTopY = headerY + (headerH / 2);
        int boxBottomY = footerY + (footerH / 2) + 1;
        PaneRect boxRect = new(boxLeftX, boxTopY, Math.Max(1, boxRightX - boxLeftX), Math.Max(1, boxBottomY - boxTopY));

        int codeLeftX = boxLeftX + (cellW * 2);
        int codeRightX = Math.Max(codeLeftX + cellW, boxRightX - (cellW * 2));
        PaneRect clipRect = new(codeLeftX, headerY + headerH, Math.Max(1, codeRightX - codeLeftX), Math.Max(1, footerY - (headerY + headerH)));

        (PaneRect trackRect, PaneRect thumbRect) = ComputeHorizontalScrollbar(block, boxRect, clipRect, footerY, footerH, cellW);
        return new CodeBlockVisualBounds
        {
            BoxRect = boxRect,
            ContentClipRect = clipRect,
            HorizontalTrackRect = trackRect,
            HorizontalThumbRect = thumbRect,
        };
    }

    /// <summary>Computes the physical-pixel bounding rectangle of the copy button for <paramref name="block"/>.</summary>
    public PaneRect ComputeCopyButtonRect(
        CodeBlockRegion block,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        CodeBlockVisualBounds bounds = ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
        int cellW = geometry.CellWidthPx;
        int cellH = geometry.CellHeightPx;
        int btnSize = Math.Clamp(cellH + 2, 20, 26);

        int btnX = Math.Max(bounds.BoxRect.X + 4, bounds.BoxRect.Right - btnSize - Math.Max(8, cellW));
        int btnY = bounds.BoxRect.Y - (btnSize / 2);

        return new PaneRect(btnX, btnY, btnSize, btnSize);
    }

    /// <summary>Hit-tests code block copy buttons at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public CodeBlockId? HitTestCopyButton(
        DocumentLayout document,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        IReadOnlyList<CodeBlockRegion> blocks = document.CodeBlocks;
        for (int i = 0; i < blocks.Count; i++)
        {
            if (lineMetrics.IsLineHidden(blocks[i].Frame.HeaderLineIndex))
            {
                continue;
            }

            if (ComputeCopyButtonRect(blocks[i], geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers).Contains(x, y))
            {
                return blocks[i].Id;
            }
        }

        return null;
    }

    /// <summary>Hit-tests code block horizontal scrollbars at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public CodeBlockId? HitTestScrollbar(
        DocumentLayout document,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        IReadOnlyList<CodeBlockRegion> blocks = document.CodeBlocks;
        for (int i = 0; i < blocks.Count; i++)
        {
            CodeBlockRegion block = blocks[i];
            if (lineMetrics.IsLineHidden(block.Frame.HeaderLineIndex))
            {
                continue;
            }

            if (block.NeedsHorizontalScroll && ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers).HorizontalTrackRect.Contains(x, y))
            {
                return block.Id;
            }
        }

        return null;
    }

    /// <summary>Attempts to start dragging the horizontal scrollbar for <paramref name="block"/>.</summary>
    public bool TryStartScrollbarDrag(
        CodeBlockRegion block,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        CodeBlockVisualBounds bounds = ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
        if (!block.NeedsHorizontalScroll || !bounds.HorizontalTrackRect.Contains(x, y))
        {
            return false;
        }

        DraggingScrollbarId = block.Id;
        if (bounds.HorizontalThumbRect.Contains(x, y))
        {
            _dragOffsetX = x - bounds.HorizontalThumbRect.X;
        }
        else
        {
            _dragOffsetX = bounds.HorizontalThumbRect.Width / 2;
            UpdateScrollbarDrag(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers, x);
        }

        return true;
    }

    /// <summary>Updates horizontal scroll offset while dragging the code block scrollbar thumb.</summary>
    public bool UpdateScrollbarDrag(
        CodeBlockRegion block,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        int x)
    {
        CodeBlockVisualBounds bounds = ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
        if (DraggingScrollbarId != block.Id || !bounds.HorizontalTrackRect.IsVisible)
        {
            return false;
        }

        int travel = Math.Max(1, bounds.HorizontalTrackRect.Width - bounds.HorizontalThumbRect.Width);
        float thumbLeft = Math.Clamp(x - _dragOffsetX - bounds.HorizontalTrackRect.X, 0f, travel);
        int cellW = geometry.CellWidthPx;
        float maxScroll = GetMaxScrollX(block, cellW);
        return SetScrollX(block, (thumbLeft / travel) * maxScroll, cellW);
    }

    /// <summary>Ends any active code block horizontal scrollbar drag.</summary>
    public void EndScrollbarDrag()
    {
        DraggingScrollbarId = null;
        _dragOffsetX = 0;
    }

    /// <summary>Attempts to scroll a hovered code block horizontally from wheel input.</summary>
    public bool TryScrollByWheel(
        DocumentLayout document,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y,
        float deltaY,
        float deltaX,
        KeyModifiers modifiers)
    {
        bool wantsHorizontal = modifiers.HasFlag(KeyModifiers.Shift) || MathF.Abs(deltaX) > 0.01f;
        if (!wantsHorizontal)
        {
            return false;
        }

        int cellW = geometry.CellWidthPx;
        IReadOnlyList<CodeBlockRegion> blocks = document.CodeBlocks;
        for (int i = 0; i < blocks.Count; i++)
        {
            CodeBlockRegion block = blocks[i];
            if (lineMetrics.IsLineHidden(block.Frame.HeaderLineIndex))
            {
                continue;
            }

            if (block.NeedsHorizontalScroll && ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers).BoxRect.Contains(x, y))
            {
                float hDelta = MathF.Abs(deltaX) > 0.01f ? deltaX * cellW * 4f : -deltaY * cellW * 4f;
                SetScrollX(block, GetScrollX(block.Id) + hDelta, cellW);
                return true;
            }
        }

        return false;
    }

    /// <summary>Scrolls <paramref name="block"/> horizontally so <paramref name="column"/> is visible inside its content clip.</summary>
    public void EnsureColumnVisible(
        CodeBlockRegion block,
        int column,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        if (!block.NeedsHorizontalScroll)
        {
            return;
        }

        CodeBlockVisualBounds bounds = ComputeVisualBounds(block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
        int cellW = geometry.CellWidthPx;
        float targetLeftX = Math.Max(0, column) * cellW;
        float targetRightX = targetLeftX + (cellW * 4);
        float currentScroll = GetScrollX(block.Id);
        float visibleWidth = bounds.ContentClipRect.Width;

        if (targetLeftX < currentScroll)
        {
            SetScrollX(block, Math.Max(0f, targetLeftX - (cellW * 2)), cellW);
        }
        else if (targetRightX > currentScroll + visibleWidth)
        {
            SetScrollX(block, targetRightX - visibleWidth + (cellW * 2), cellW);
        }
    }

    private (PaneRect Track, PaneRect Thumb) ComputeHorizontalScrollbar(
        CodeBlockRegion block,
        PaneRect boxRect,
        PaneRect clipRect,
        int footerY,
        int footerH,
        int cellW)
    {
        if (!block.NeedsHorizontalScroll || clipRect.Width <= 32)
        {
            return (PaneRect.Empty, PaneRect.Empty);
        }

        int trackX = boxRect.X + cellW;
        int trackW = Math.Max(24, boxRect.Width - (cellW * 2));
        int trackH = Math.Max(10, footerH - 4);
        int trackY = footerY + ((footerH - trackH) / 2);
        PaneRect candidateTrack = new(trackX, trackY, trackW, trackH);

        ScrollbarGeometry geometry = ScrollbarGeometry.ComputeHorizontal(
            candidateTrack,
            GetScrollX(block.Id),
            GetMaxScrollX(block, cellW),
            clipRect.Width,
            block.Frame.MaxContentColumns * cellW);

        return geometry.IsVisible ? (geometry.TrackRect, geometry.ThumbRect) : (PaneRect.Empty, PaneRect.Empty);
    }

    private bool SetScrollX(CodeBlockRegion block, float px, int cellWidthPx)
    {
        float clamped = Math.Clamp(px, 0f, GetMaxScrollX(block, cellWidthPx));
        float previous = GetScrollX(block.Id);
        if (MathF.Abs(clamped - previous) <= 0.01f)
        {
            return false;
        }

        _scrollX[block.Id] = clamped;
        return true;
    }
}
