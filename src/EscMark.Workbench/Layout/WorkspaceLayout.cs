using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Layout;

/// <summary>
/// Computes physical-pixel pane rectangles, gutter offsets, preview column bounds, and titlebar drag regions.
/// </summary>
internal sealed class WorkspaceLayout : IWorkspaceLayoutView
{
    private bool _showLineNumbers = true;
    private int _previewWidthPercent = 100;
    private ViewMode _viewMode = ViewMode.Preview;
    private bool _hasOpenDocument;
    private int _sourceLineCount = 1;
    private bool _useNativeWindowFrame;
    private Func<int, int, bool>? _topBarHitTest;

    /// <summary>Pointer hit tolerance around draggable split dividers in physical pixels.</summary>
    public int DividerHitTolerancePx => Math.Max(3, CellWidthPx / 3);

    /// <summary>Horizontal content padding inside scrollable panes in physical pixels.</summary>
    public int PanePaddingX => Math.Max(14, CellWidthPx * 2);

    /// <summary>Measured cell width for H1 headings in physical pixels.</summary>
    public int Heading1CellWidthPx { get; private set; } = 16;

    /// <summary>Measured cell width for H2 headings in physical pixels.</summary>
    public int Heading2CellWidthPx { get; private set; } = 14;

    /// <summary>Measured cell width for H3 headings in physical pixels.</summary>
    public int Heading3CellWidthPx { get; private set; } = 12;

    /// <summary>Ratio of content width allocated to the file tree sidebar.</summary>
    public float TreeWidthRatio { get; private set; } = WorkbenchMetrics.DefaultTreeWidthRatio;

    /// <summary>Ratio of document area allocated to the editor pane in split modes.</summary>
    public float SplitRatio { get; private set; } = WorkbenchMetrics.DefaultSplitRatio;

    /// <inheritdoc />
    public int ViewportWidthPx { get; private set; } = 1280;

    /// <inheritdoc />
    public int ViewportHeightPx { get; private set; } = 800;

    /// <inheritdoc />
    public int CellWidthPx { get; private set; } = 10;

    /// <inheritdoc />
    public int CellHeightPx { get; private set; } = 20;

    /// <inheritdoc />
    public int GutterCellWidthPx { get; private set; } = 8;

    /// <inheritdoc />
    public int TopBarHeightPx => TopBarRect.Height;

    /// <inheritdoc />
    public int StatusBarHeightPx => StatusBarRect.Height;

    /// <inheritdoc />
    public int PaneHeaderHeightPx => Math.Max(24, CellHeightPx + 6);

    /// <inheritdoc />
    public int DocumentHeaderHeightPx => _hasOpenDocument ? PaneHeaderHeightPx : 0;

    /// <inheritdoc />
    public int PanePaddingY => Math.Max(8, CellHeightPx / 2);

    /// <inheritdoc />
    public int ScrollbarTrackWidthPx => Math.Max(12, CellWidthPx);

    /// <inheritdoc />
    public int ScrollbarRightInsetPx => Math.Max(10, CellWidthPx);

    /// <inheritdoc />
    public int TreeContentTopOffsetPx => PaneHeaderHeightPx + 6;

    /// <inheritdoc />
    public int EditorTextStartOffsetPx => GetTextStartOffsetPx(_sourceLineCount, _showLineNumbers);

    /// <inheritdoc />
    public int PreviewContentOriginX => GetPreviewContentBounds(_previewWidthPercent, _viewMode).ContentX;

    /// <inheritdoc />
    public int PreviewContentWidthPx => GetPreviewContentBounds(_previewWidthPercent, _viewMode).ContentWidth;

    /// <inheritdoc />
    public int PreviewTextStartOffsetPx => GetTextStartOffsetPx(_sourceLineCount, _showLineNumbers);

    /// <inheritdoc />
    public PaneRect TopBarRect { get; private set; }

    /// <inheritdoc />
    public PaneRect StatusBarRect { get; private set; }

    /// <inheritdoc />
    public PaneRect FileTreeRect { get; private set; }

    /// <inheritdoc />
    public PaneRect EditorRect { get; private set; }

    /// <inheritdoc />
    public PaneRect PreviewRect { get; private set; }

    /// <inheritdoc />
    public PaneRect TreeSplitterRect { get; private set; }

    /// <inheritdoc />
    public PaneRect SplitDividerRect { get; private set; }

    /// <summary>Binds the callback used to determine whether a top-bar coordinate hits an interactive control.</summary>
    public void BindTopBarControlHitTest(Func<int, int, bool> hitsTopBarControl)
    {
        ArgumentNullException.ThrowIfNull(hitsTopBarControl);
        _topBarHitTest = hitsTopBarControl;
    }

    /// <summary>Updates context flags used by derived view properties.</summary>
    public void SyncContext(
        bool showLineNumbers,
        int previewWidthPercent,
        ViewMode viewMode,
        bool hasOpenDocument,
        int sourceLineCount,
        bool useNativeWindowFrame)
    {
        _showLineNumbers = showLineNumbers;
        _previewWidthPercent = previewWidthPercent;
        _viewMode = viewMode;
        _hasOpenDocument = hasOpenDocument;
        _sourceLineCount = Math.Max(1, sourceLineCount);
        _useNativeWindowFrame = useNativeWindowFrame;
    }

    /// <inheritdoc />
    public int GetGutterDividerOffsetPx(int sourceLineCount)
        => GetGutterDividerOffsetPx(sourceLineCount, _showLineNumbers);

    /// <summary>Computes the horizontal offset to the gutter divider line when line numbers are enabled.</summary>
    public int GetGutterDividerOffsetPx(int maxLineNumber, bool showLineNumbers)
    {
        if (!showLineNumbers)
        {
            return 0;
        }

        int digits = Math.Max(2, Math.Max(1, maxLineNumber).ToString().Length);
        return 8 + (digits * GutterCellWidthPx) + 8;
    }

    /// <summary>Computes the horizontal offset to the start of editable or rendered text.</summary>
    public int GetTextStartOffsetPx(int maxLineNumber, bool showLineNumbers)
        => showLineNumbers
            ? GetGutterDividerOffsetPx(maxLineNumber, showLineNumbers: true) + WorkspaceLayoutDefaults.GutterTextGapPx
            : PanePaddingX;

    /// <summary>Computes centered Preview content origin and width.</summary>
    public (int ContentX, int ContentWidth) GetPreviewContentBounds(int previewWidthPercent, ViewMode viewMode)
    {
        if (!PreviewRect.IsVisible)
        {
            return (0, 0);
        }

        if (previewWidthPercent >= 100 || viewMode == ViewMode.SplitHorizontal)
        {
            return (PreviewRect.X, PreviewRect.Width);
        }

        int reservedRight = ScrollbarTrackWidthPx + ScrollbarRightInsetPx;
        int usable = Math.Max(1, PreviewRect.Width - reservedRight);
        int minColPx = Math.Min(480, usable);
        int desired = Math.Clamp((int)MathF.Round(usable * (previewWidthPercent / 100f)), minColPx, usable);
        return (PreviewRect.X + ((usable - desired) / 2), desired);
    }

    /// <summary>Computes available monospace character columns for the Preview pane.</summary>
    public int GetPreviewColumns(int maxSourceLines, bool showLineNumbers, int previewWidthPercent = 100, ViewMode viewMode = ViewMode.Preview)
    {
        if (!PreviewRect.IsVisible || CellWidthPx <= 0)
        {
            return 80;
        }

        (_, int contentWidth) = GetPreviewContentBounds(previewWidthPercent, viewMode);
        int leftOffset = GetTextStartOffsetPx(maxSourceLines, showLineNumbers);
        int rightPad = previewWidthPercent < 100 && viewMode != ViewMode.SplitHorizontal
            ? Math.Max(16, CellWidthPx * 2)
            : Math.Max(22, ScrollbarTrackWidthPx + ScrollbarRightInsetPx + CellWidthPx);
        return Math.Max(20, (contentWidth - leftOffset - rightPad) / CellWidthPx);
    }

    /// <summary>Computes available monospace character columns for the raw Markdown editor pane.</summary>
    public int GetEditorColumns(int maxEditorLines, bool showLineNumbers)
    {
        if (!EditorRect.IsVisible || CellWidthPx <= 0)
        {
            return 80;
        }

        int leftOffset = GetTextStartOffsetPx(maxEditorLines, showLineNumbers);
        int rightPad = Math.Max(22, ScrollbarTrackWidthPx + ScrollbarRightInsetPx + CellWidthPx);
        return Math.Max(16, (EditorRect.Width - leftOffset - rightPad) / CellWidthPx);
    }

    /// <summary>Updates viewport metrics and recomputes all pane rectangles.</summary>
    public void Update(LayoutViewportMetrics viewport, LayoutDisplayOptions display)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        ArgumentNullException.ThrowIfNull(display);

        ViewportWidthPx = Math.Max(320, viewport.WidthPx);
        ViewportHeightPx = Math.Max(200, viewport.HeightPx);
        CellWidthPx = Math.Max(4, viewport.CellWidthPx);
        CellHeightPx = Math.Max(8, viewport.CellHeightPx);
        GutterCellWidthPx = Math.Max(4, viewport.GutterCellWidthPx);
        Heading1CellWidthPx = viewport.Heading1CellWidthPx > 0 ? viewport.Heading1CellWidthPx : Math.Max(CellWidthPx, (int)MathF.Round(CellWidthPx * 1.60f));
        Heading2CellWidthPx = viewport.Heading2CellWidthPx > 0 ? viewport.Heading2CellWidthPx : Math.Max(CellWidthPx, (int)MathF.Round(CellWidthPx * 1.35f));
        Heading3CellWidthPx = viewport.Heading3CellWidthPx > 0 ? viewport.Heading3CellWidthPx : Math.Max(CellWidthPx, (int)MathF.Round(CellWidthPx * 1.15f));
        Recompute(display);
    }

    /// <summary>Recomputes all pane bounding rectangles for the supplied display options.</summary>
    public void Recompute(LayoutDisplayOptions display)
    {
        ArgumentNullException.ThrowIfNull(display);
        _viewMode = display.ViewMode;

        int menuHeight = display.ShowMenuBar ? Math.Max(30, CellHeightPx + 10) : 0;
        int statusHeight = Math.Max(34, CellHeightPx + 16);
        TopBarRect = display.ShowMenuBar ? new PaneRect(0, 0, ViewportWidthPx, menuHeight) : PaneRect.Empty;

        int statusY = Math.Max(menuHeight + 1, ViewportHeightPx - statusHeight);
        StatusBarRect = new PaneRect(0, statusY, ViewportWidthPx, ViewportHeightPx - statusY);

        int outerGap = ResolveOuterGap(display.Style);
        int dividerSize = outerGap > 0 ? outerGap : 1;
        int contentY = menuHeight + outerGap;
        int contentHeight = Math.Max(1, statusY - contentY - outerGap);
        int contentLeft = outerGap;
        int contentRight = Math.Max(contentLeft + 1, ViewportWidthPx - outerGap);

        contentLeft = LayoutFileTree(display.ShowFileTree, contentLeft, contentRight, contentY, contentHeight, dividerSize);
        LayoutDocumentPanes(display.ViewMode, contentLeft, contentRight, contentY, contentHeight, dividerSize);
    }

    /// <summary>Sets the clamped file tree width ratio.</summary>
    public void SetTreeWidthRatio(float ratio) => TreeWidthRatio = WorkbenchMetrics.ClampTreeWidthRatio(ratio);

    /// <summary>Sets the clamped editor/preview split ratio.</summary>
    public void SetSplitRatio(float ratio) => SplitRatio = WorkbenchMetrics.ClampSplitRatio(ratio);

    /// <summary>Resets the editor/preview split ratio to 50/50.</summary>
    public void ResetSplitRatio() => SplitRatio = WorkbenchMetrics.DefaultSplitRatio;

    /// <summary>Returns whether (<paramref name="x"/>, <paramref name="y"/>) hits the file tree divider.</summary>
    public bool IsOverTreeDivider(int x, int y)
        => TreeSplitterRect.IsVisible
           && y >= TreeSplitterRect.Y
           && y < TreeSplitterRect.Bottom
           && x >= TreeSplitterRect.X - DividerHitTolerancePx
           && x <= TreeSplitterRect.Right + DividerHitTolerancePx;

    /// <summary>Returns whether (<paramref name="x"/>, <paramref name="y"/>) hits the editor/preview split divider.</summary>
    public bool IsOverSplitDivider(int x, int y, ViewMode viewMode)
    {
        if (!SplitDividerRect.IsVisible)
        {
            return false;
        }

        return viewMode == ViewMode.SplitHorizontal
            ? y >= SplitDividerRect.Y && y < SplitDividerRect.Bottom && x >= SplitDividerRect.X - DividerHitTolerancePx && x <= SplitDividerRect.Right + DividerHitTolerancePx
            : x >= SplitDividerRect.X && x < SplitDividerRect.Right && y >= SplitDividerRect.Y - DividerHitTolerancePx && y <= SplitDividerRect.Bottom + DividerHitTolerancePx;
    }

    /// <inheritdoc />
    public bool IsTopBarDraggablePoint(int x, int y)
    {
        if (!TopBarRect.IsVisible || !TopBarRect.Contains(x, y) || _useNativeWindowFrame)
        {
            return false;
        }

        return _topBarHitTest is null || !_topBarHitTest(x, y);
    }

    private int LayoutFileTree(bool showFileTree, int contentLeft, int contentRight, int contentY, int contentHeight, int dividerSize)
    {
        if (!showFileTree)
        {
            FileTreeRect = PaneRect.Empty;
            TreeSplitterRect = PaneRect.Empty;
            return contentLeft;
        }

        int totalInnerW = Math.Max(1, contentRight - contentLeft);
        int treeWidth = Math.Clamp((int)MathF.Round(totalInnerW * TreeWidthRatio), 110, Math.Max(110, totalInnerW - 240));
        FileTreeRect = new PaneRect(contentLeft, contentY, treeWidth, contentHeight);
        TreeSplitterRect = new PaneRect(contentLeft + treeWidth, contentY, dividerSize, contentHeight);
        return contentLeft + treeWidth + dividerSize;
    }

    private void LayoutDocumentPanes(ViewMode viewMode, int contentLeft, int contentRight, int contentY, int contentHeight, int dividerSize)
    {
        int contentWidth = Math.Max(1, contentRight - contentLeft);
        switch (viewMode)
        {
            case ViewMode.Preview:
                EditorRect = PaneRect.Empty;
                SplitDividerRect = PaneRect.Empty;
                PreviewRect = new PaneRect(contentLeft, contentY, contentWidth, contentHeight);
                break;
            case ViewMode.Editor:
                EditorRect = new PaneRect(contentLeft, contentY, contentWidth, contentHeight);
                SplitDividerRect = PaneRect.Empty;
                PreviewRect = PaneRect.Empty;
                break;
            case ViewMode.SplitHorizontal:
                LayoutSplitHorizontal(contentLeft, contentRight, contentY, contentWidth, contentHeight, dividerSize);
                break;
            case ViewMode.SplitVertical:
                LayoutSplitVertical(contentLeft, contentY, contentWidth, contentHeight, dividerSize);
                break;
        }
    }

    private void LayoutSplitHorizontal(int contentLeft, int contentRight, int contentY, int contentWidth, int contentHeight, int dividerSize)
    {
        int avail = Math.Max(1, contentWidth - dividerSize);
        int editorWidth = Math.Clamp((int)MathF.Round(avail * SplitRatio), 160, Math.Max(160, avail - 160));
        EditorRect = new PaneRect(contentLeft, contentY, editorWidth, contentHeight);
        SplitDividerRect = new PaneRect(contentLeft + editorWidth, contentY, dividerSize, contentHeight);
        int previewX = contentLeft + editorWidth + dividerSize;
        PreviewRect = new PaneRect(previewX, contentY, Math.Max(1, contentRight - previewX), contentHeight);
    }

    private void LayoutSplitVertical(int contentLeft, int contentY, int contentWidth, int contentHeight, int dividerSize)
    {
        int avail = Math.Max(1, contentHeight - dividerSize);
        int editorHeight = Math.Clamp((int)MathF.Round(avail * SplitRatio), 100, Math.Max(100, avail - 100));
        EditorRect = new PaneRect(contentLeft, contentY, contentWidth, editorHeight);
        SplitDividerRect = new PaneRect(contentLeft, contentY + editorHeight, contentWidth, dividerSize);
        int previewY = contentY + editorHeight + dividerSize;
        PreviewRect = new PaneRect(contentLeft, previewY, contentWidth, Math.Max(1, (contentY + contentHeight) - previewY));
    }

    private static int ResolveOuterGap(UiStyle style) => style switch
    {
        UiStyle.Islands => WorkspaceLayoutDefaults.IslandGapPx,
        UiStyle.ClassicTui => WorkspaceLayoutDefaults.ClassicGapPx,
        _ => 0,
    };
}
