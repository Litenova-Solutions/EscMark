using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Settings;

namespace EscMark.Workbench.Panes.Preview;

/// <summary>
/// Domain aggregate root for the rendered Markdown preview pane, owning line metrics, vertical scroll state,
/// scrollbar dragging, selection, synced editor source range, code block viewports, details toggles, and diagram state.
/// </summary>
internal sealed class PreviewPane : IPreviewPaneView
{
    private const int DiagramHeaderHeightPx = 30;
    private const int DiagramMarginPx = 14;

    private readonly OpenDocument _document;
    private readonly WorkspaceLayout _layout;
    private readonly WorkbenchAppearance _appearance;
    private readonly PreviewLineMetrics _lineMetrics;
    private readonly CodeBlockViewport _codeBlocks;
    private readonly PreviewSelection _selection;
    private readonly PreviewImageResolver _imageResolver;
    private readonly string _workspaceRoot;
    private readonly HashSet<DetailsSectionId> _toggledDetailsIds = [];
    private readonly HashSet<DiagramId> _sourceDiagramIds = [];
    private readonly Dictionary<DiagramId, (int WidthPx, int HeightPx)> _diagramSizes = [];
    private float _scrollPx;
    private int _dragOffsetY;

    /// <summary>Initializes the preview pane aggregate.</summary>
    public PreviewPane(
        OpenDocument document,
        WorkspaceLayout layout,
        WorkbenchAppearance appearance,
        PreviewLineMetrics lineMetrics,
        CodeBlockViewport codeBlocks,
        PreviewSelection selection,
        PreviewImageResolver imageResolver,
        string workspaceRoot)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(lineMetrics);
        ArgumentNullException.ThrowIfNull(codeBlocks);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(imageResolver);
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        _document = document;
        _layout = layout;
        _appearance = appearance;
        _lineMetrics = lineMetrics;
        _codeBlocks = codeBlocks;
        _selection = selection;
        _imageResolver = imageResolver;
        _workspaceRoot = workspaceRoot;
    }

    /// <summary>Underlying cached line metrics calculator.</summary>
    public PreviewLineMetrics Metrics => _lineMetrics;

    /// <summary>Code block horizontal scroll and copy-feedback state.</summary>
    public CodeBlockViewport CodeBlocks => _codeBlocks;

    /// <summary>Preview text selection and source-range sync helper.</summary>
    public PreviewSelection Selection => _selection;

    /// <inheritdoc />
    public IPreviewLineMetrics LineMetrics => _lineMetrics;

    /// <inheritdoc />
    public int ScrollOffsetPx => (int)MathF.Round(_scrollPx);

    /// <summary>High-precision vertical scroll offset in physical pixels.</summary>
    public float ScrollPx
    {
        get => _scrollPx;
        set => _scrollPx = value;
    }

    /// <inheritdoc />
    public bool IsScrollbarDragging { get; private set; }

    /// <inheritdoc />
    public bool HasSelection => _selection.HasSelection;

    /// <inheritdoc />
    public SourceRange? SyncedSourceRange
        => _selection.ComputeSyncedEditorSourceRange(_document.Buffer, _document.HasPendingEdit, _document.Layout);

    /// <inheritdoc />
    public CodeBlockId? DraggingCodeBlockScrollbarId => _codeBlocks.DraggingScrollbarId;

    /// <summary>Whether code block copy-feedback confirmation timing is active.</summary>
    public bool HasPendingTimer => _codeBlocks.HasPendingTimer;

    /// <summary>Exports scroll, details toggle, diagram source toggle, and diagram size state for tab switching.</summary>
    public (float ScrollPx, DetailsSectionId[] ToggledDetails, DiagramId[] SourceDiagrams, KeyValuePair<DiagramId, (int WidthPx, int HeightPx)>[] DiagramSizes) ExportState()
        => (_scrollPx, [.. _toggledDetailsIds], [.. _sourceDiagramIds], [.. _diagramSizes]);

    /// <summary>Restores scroll, details toggle, diagram source toggle, and diagram size state after switching tabs.</summary>
    public void RestoreState(
        float scrollPx,
        IReadOnlyCollection<DetailsSectionId> toggledDetails,
        IReadOnlyCollection<DiagramId> sourceDiagrams,
        IReadOnlyCollection<KeyValuePair<DiagramId, (int WidthPx, int HeightPx)>> diagramSizes)
    {
        _scrollPx = scrollPx;
        _toggledDetailsIds.Clear();
        foreach (DetailsSectionId id in toggledDetails)
        {
            _toggledDetailsIds.Add(id);
        }

        _sourceDiagramIds.Clear();
        foreach (DiagramId id in sourceDiagrams)
        {
            _sourceDiagramIds.Add(id);
        }

        _diagramSizes.Clear();
        foreach (KeyValuePair<DiagramId, (int WidthPx, int HeightPx)> entry in diagramSizes)
        {
            _diagramSizes[entry.Key] = entry.Value;
        }

        RebuildMetrics();
        ClampScroll();
    }

    /// <summary>Advances the code block copy-feedback timer.</summary>
    public bool Tick() => _codeBlocks.Tick();

    /// <summary>Rebuilds cached preview line metrics from the current document layout.</summary>
    public void RebuildMetrics()
        => _lineMetrics.Rebuild(
            _document.Layout,
            _layout,
            _appearance.UseScaledHeadings,
            _imageResolver,
            _document.ActiveFile?.FullPath,
            _workspaceRoot,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            IsDarkTheme(),
            _appearance.LoadRemoteImages,
            BuildCollapsedDetailsSet(),
            _diagramSizes,
            _sourceDiagramIds);

    /// <summary>
    /// Refreshes cached image resolutions and rebuilds preview line metrics after remote image updates while keeping the top visible reading anchor stable.
    /// </summary>
    public void RefreshRemoteImages(bool resetFailures = false)
    {
        if (resetFailures)
        {
            _imageResolver.ResetRemoteFailures();
        }

        int lineCount = _document.Layout.Lines.Count;
        bool preserveAnchor = _scrollPx > 0.5f && lineCount > 0;
        int anchorLine = 0;
        float anchorOffsetInLine = 0f;
        if (preserveAnchor)
        {
            anchorLine = _lineMetrics.FindLineAtY((int)MathF.Floor(_scrollPx));
            anchorOffsetInLine = _scrollPx - _lineMetrics.GetLineTopY(anchorLine);
        }

        RebuildMetrics();

        if (preserveAnchor && anchorLine >= 0 && anchorLine < lineCount)
        {
            _scrollPx = _lineMetrics.GetLineTopY(anchorLine) + anchorOffsetInLine;
        }

        ClampScroll();
    }

    /// <summary>Computes the maximum vertical scroll offset in physical pixels.</summary>
    public float GetMaxScrollPx()
    {
        int bodyH = Math.Max(1, _layout.PreviewRect.Height - _layout.DocumentHeaderHeightPx);
        return Math.Max(0f, _lineMetrics.TotalHeightPx + (_layout.PanePaddingY * 2) - bodyH);
    }

    /// <summary>Clamps vertical scroll offset to valid bounds.</summary>
    public void ClampScroll()
        => _scrollPx = Math.Clamp(_scrollPx, 0f, GetMaxScrollPx());

    /// <summary>Scrolls the preview pane vertically by <paramref name="deltaPx"/> physical pixels.</summary>
    public void ScrollBy(float deltaPx)
        => _scrollPx = Math.Clamp(_scrollPx + deltaPx, 0f, GetMaxScrollPx());

    /// <summary>Resets scroll offsets, code block viewports, details/diagram toggles, and selection.</summary>
    public void ResetScroll()
    {
        _scrollPx = 0f;
        _toggledDetailsIds.Clear();
        _sourceDiagramIds.Clear();
        _diagramSizes.Clear();
        _codeBlocks.Reset();
        _selection.Clear();
        _selection.SyncedSourceRange = null;
    }

    /// <inheritdoc />
    public bool IsDetailsExpanded(DetailsSectionId id)
    {
        IReadOnlyList<DetailsRegion> sections = _document.Layout.DetailsSections;
        bool initiallyOpen = false;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i].Id == id)
            {
                initiallyOpen = sections[i].IsInitiallyOpen;
                break;
            }
        }

        return _toggledDetailsIds.Contains(id) ? !initiallyOpen : initiallyOpen;
    }

    /// <summary>Toggles expansion state for the specified collapsible details section and rebuilds line metrics.</summary>
    public void ToggleDetails(DetailsSectionId id)
    {
        if (!_toggledDetailsIds.Remove(id))
        {
            _toggledDetailsIds.Add(id);
        }

        RebuildMetrics();
        ClampScroll();
    }

    /// <inheritdoc />
    public bool IsDiagramShowingSource(DiagramId id) => _sourceDiagramIds.Contains(id);

    /// <summary>Toggles between rendered diagram graphic and raw source text.</summary>
    public void ToggleDiagramSource(DiagramId id)
    {
        if (!_sourceDiagramIds.Remove(id))
        {
            _sourceDiagramIds.Add(id);
        }

        RebuildMetrics();
        ClampScroll();
    }

    /// <inheritdoc />
    public bool IsLineHiddenByCollapsedDetails(int visualLineIndex)
        => _lineMetrics.IsLineHidden(visualLineIndex);

    /// <inheritdoc />
    public void ReportDiagramSize(DiagramId id, int widthPx, int heightPx)
    {
        if (widthPx <= 0 || heightPx <= 0)
        {
            return;
        }

        if (_diagramSizes.TryGetValue(id, out (int WidthPx, int HeightPx) existing)
            && existing.WidthPx == widthPx
            && existing.HeightPx == heightPx)
        {
            return;
        }

        _diagramSizes[id] = (widthPx, heightPx);
        RebuildMetrics();
        ClampScroll();
    }

    /// <summary>Begins dragging the preview vertical scrollbar thumb.</summary>
    public bool StartScrollbarDrag(ScrollbarGeometry geometry, int y)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!geometry.IsVisible)
        {
            return false;
        }

        IsScrollbarDragging = true;
        _dragOffsetY = ScrollbarMath.ComputeVerticalDragOffsetY(geometry, y);
        return true;
    }

    /// <summary>Updates the preview vertical scroll offset while dragging the scrollbar thumb.</summary>
    public bool UpdateScrollbarDrag(int y)
    {
        if (!IsScrollbarDragging)
        {
            return false;
        }

        ScrollbarGeometry? geometry = ComputeScrollbarGeometry();
        if (geometry is null || !geometry.IsVisible)
        {
            return false;
        }

        _scrollPx = ScrollbarMath.ComputeVerticalScrollFromDragY(geometry, _dragOffsetY, y, GetMaxScrollPx());
        return true;
    }

    /// <summary>Ends any active scrollbar thumb drag.</summary>
    public void EndScrollbarDrag() => IsScrollbarDragging = false;

    /// <summary>Hit-tests a rendered preview line and column at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public TextPosition HitTest(int x, int y)
        => _selection.HitTest(
            x,
            y,
            _document.Layout,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers);

    /// <summary>Hit-tests collapsible details summary lines at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public DetailsSectionId? HitTestDetailsSummary(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible || !_layout.PreviewRect.Contains(x, y))
        {
            return null;
        }

        IReadOnlyList<DetailsRegion> sections = _document.Layout.DetailsSections;
        if (sections.Count == 0)
        {
            return null;
        }

        int bodyTop = _layout.PreviewRect.Y + _layout.DocumentHeaderHeightPx + _layout.PanePaddingY - (int)_scrollPx;
        for (int i = 0; i < sections.Count; i++)
        {
            DetailsRegion section = sections[i];
            if (_lineMetrics.IsLineHidden(section.SummaryLineIndex))
            {
                continue;
            }

            int lineTop = bodyTop + _lineMetrics.GetLineTopY(section.SummaryLineIndex);
            int lineH = _lineMetrics.GetLineHeight(section.SummaryLineIndex);
            if (y >= lineTop && y < lineTop + lineH)
            {
                return section.Id;
            }
        }

        return null;
    }

    /// <summary>Hit-tests diagram source toggle buttons at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public DiagramId? HitTestDiagramToggle(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        IReadOnlyList<DiagramRegion> diagrams = _document.Layout.Diagrams;
        for (int i = 0; i < diagrams.Count; i++)
        {
            DiagramRegion diagram = diagrams[i];
            if (_lineMetrics.IsLineHidden(diagram.VisualLineIndex))
            {
                continue;
            }

            if (ComputeDiagramBounds(diagram) is { } bounds && bounds.ToggleSourceButtonRect.Contains(x, y))
            {
                return diagram.Id;
            }
        }

        return null;
    }

    /// <summary>Hit-tests rendered diagram cards at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public DiagramRegion? HitTestDiagram(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        IReadOnlyList<DiagramRegion> diagrams = _document.Layout.Diagrams;
        for (int i = 0; i < diagrams.Count; i++)
        {
            DiagramRegion diagram = diagrams[i];
            if (_lineMetrics.IsLineHidden(diagram.VisualLineIndex))
            {
                continue;
            }

            if (ComputeDiagramBounds(diagram) is { } bounds && bounds.BoxRect.Contains(x, y))
            {
                return diagram;
            }
        }

        return null;
    }

    /// <summary>Hit-tests inline image spans at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public InlineImageVisualBounds? HitTestInlineImage(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        IReadOnlyList<InlineImageRegion> inlineImages = _document.Layout.InlineImages;
        for (int i = 0; i < inlineImages.Count; i++)
        {
            InlineImageRegion inlineImage = inlineImages[i];
            if (_lineMetrics.IsLineHidden(inlineImage.VisualLineIndex))
            {
                continue;
            }

            if (ComputeInlineImageBounds(inlineImage) is { IsHiddenByTheme: false } bounds && bounds.Rect.Contains(x, y))
            {
                return bounds;
            }
        }

        return null;
    }

    /// <summary>Hit-tests interactive GFM task list checkboxes at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public TaskCheckboxRegion? HitTestTaskCheckbox(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible || !_layout.PreviewRect.Contains(x, y))
        {
            return null;
        }

        IReadOnlyList<TaskCheckboxRegion> checkboxes = _document.Layout.TaskCheckboxes;
        if (checkboxes.Count == 0)
        {
            return null;
        }

        (int contentX, _) = _layout.GetPreviewContentBounds(_appearance.PreviewWidthPercent, _appearance.ViewMode);
        int textStartX = contentX + _layout.GetTextStartOffsetPx(GetSourceLineCount(), _appearance.ShowLineNumbers);
        int bodyTop = _layout.PreviewRect.Y + _layout.DocumentHeaderHeightPx + _layout.PanePaddingY - (int)_scrollPx;

        for (int i = 0; i < checkboxes.Count; i++)
        {
            TaskCheckboxRegion checkbox = checkboxes[i];
            if (_lineMetrics.IsLineHidden(checkbox.VisualLineIndex))
            {
                continue;
            }

            int lineCellW = Math.Max(1, _lineMetrics.GetLineCellWidth(checkbox.VisualLineIndex));
            int lineTop = bodyTop + _lineMetrics.GetLineTopY(checkbox.VisualLineIndex);
            int lineH = _lineMetrics.GetLineHeight(checkbox.VisualLineIndex);
            int leftX = textStartX + (checkbox.StartColumn * lineCellW) - 4;
            int rightX = textStartX + (checkbox.EndColumnExclusive * lineCellW) + 4;
            if (x >= leftX && x <= rightX && y >= lineTop && y < lineTop + lineH)
            {
                return checkbox;
            }
        }

        return null;
    }

    /// <summary>Hit-tests code block copy buttons at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public CodeBlockId? HitTestCodeBlockCopyButton(int x, int y)
        => _codeBlocks.HitTestCopyButton(
            _document.Layout,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            x,
            y);

    /// <summary>Hit-tests code block horizontal scrollbars at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public CodeBlockId? HitTestCodeBlockScrollbar(int x, int y)
        => _codeBlocks.HitTestScrollbar(
            _document.Layout,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            x,
            y);

    /// <summary>Attempts to start dragging the horizontal scrollbar for <paramref name="block"/>.</summary>
    public bool TryStartCodeBlockScrollbarDrag(CodeBlockRegion block, int x, int y)
        => _codeBlocks.TryStartScrollbarDrag(
            block,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            x,
            y);

    /// <summary>Updates horizontal scroll offset while dragging the active code block scrollbar thumb.</summary>
    public bool UpdateCodeBlockScrollbarDrag(CodeBlockRegion block, int x)
        => _codeBlocks.UpdateScrollbarDrag(
            block,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            x);

    /// <summary>Attempts to scroll a hovered code block horizontally from wheel input.</summary>
    public bool TryScrollCodeBlockByWheel(int x, int y, float deltaY, float deltaX, KeyModifiers modifiers)
        => _codeBlocks.TryScrollByWheel(
            _document.Layout,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            x,
            y,
            deltaY,
            deltaX,
            modifiers);

    /// <summary>Marks <paramref name="id"/> as recently copied for confirmation display.</summary>
    public void MarkCodeBlockCopied(CodeBlockId id) => _codeBlocks.MarkCopied(id);

    /// <inheritdoc />
    public ScrollbarGeometry? ComputeScrollbarGeometry()
    {
        if (!_layout.PreviewRect.IsVisible || !_document.HasOpenDocument)
        {
            return null;
        }

        PaneRect bodyRect = ScrollbarMath.CreateDocumentBodyRect(_layout.PreviewRect, _layout.DocumentHeaderHeightPx);
        if (bodyRect.Height < 32)
        {
            return null;
        }

        float contentHeight = _lineMetrics.TotalHeightPx + (_layout.PanePaddingY * 2);
        ScrollbarGeometry geometry = ScrollbarGeometry.ComputeVertical(
            bodyRect,
            _scrollPx,
            contentHeight,
            _layout.ScrollbarTrackWidthPx,
            _layout.ScrollbarRightInsetPx);
        return geometry.IsVisible ? geometry : null;
    }

    /// <inheritdoc />
    public ColumnRange? GetSelectionColumnsForLine(int visualLineIndex)
        => _selection.GetSelectionColumnsForLine(visualLineIndex, _document.Layout);

    /// <inheritdoc />
    public int GetCodeBlockHorizontalScrollPx(CodeBlockId id)
        => (int)MathF.Round(_codeBlocks.GetScrollX(id));

    /// <inheritdoc />
    public int GetCodeBlockMaxHorizontalScrollPx(CodeBlockId id)
    {
        CodeBlockRegion? block = _document.Layout.FindCodeBlock(id);
        return block is null ? 0 : (int)MathF.Round(_codeBlocks.GetMaxScrollX(block, _layout.CellWidthPx));
    }

    /// <inheritdoc />
    public bool IsCodeBlockCopiedFeedbackActive(CodeBlockId id)
        => _codeBlocks.CopiedBlockId == id;

    /// <inheritdoc />
    public CodeBlockVisualBounds? ComputeCodeBlockBounds(CodeBlockRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (!_layout.PreviewRect.IsVisible || _lineMetrics.IsLineHidden(region.Frame.HeaderLineIndex))
        {
            return null;
        }

        return _codeBlocks.ComputeVisualBounds(
            region,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers);
    }

    /// <inheritdoc />
    public PaneRect? ComputeCodeBlockCopyButtonRect(CodeBlockRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (!_layout.PreviewRect.IsVisible || _lineMetrics.IsLineHidden(region.Frame.HeaderLineIndex))
        {
            return null;
        }

        return _codeBlocks.ComputeCopyButtonRect(
            region,
            _layout,
            _lineMetrics,
            _scrollPx,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers);
    }

    /// <inheritdoc />
    public ImageVisualBounds? ComputeImageBounds(ImageRegion image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        return _imageResolver.ComputeVisualBounds(
            image,
            _layout,
            _lineMetrics,
            _scrollPx,
            _document.ActiveFile?.FullPath,
            _workspaceRoot,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            IsDarkTheme(),
            _appearance.LoadRemoteImages);
    }

    /// <inheritdoc />
    public InlineImageVisualBounds? ComputeInlineImageBounds(InlineImageRegion inlineImage)
    {
        ArgumentNullException.ThrowIfNull(inlineImage);
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        return _imageResolver.ComputeInlineImageBounds(
            inlineImage,
            _layout,
            _lineMetrics,
            _scrollPx,
            _document.ActiveFile?.FullPath,
            _workspaceRoot,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            IsDarkTheme(),
            _appearance.LoadRemoteImages);
    }

    /// <inheritdoc />
    public DiagramVisualBounds? ComputeDiagramBounds(DiagramRegion diagram)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        int cellW = Math.Max(1, _layout.CellWidthPx);
        int cellH = Math.Max(8, _layout.CellHeightPx);
        (int contentX, int contentWidthPx) = _layout.GetPreviewContentBounds(_appearance.PreviewWidthPercent, _appearance.ViewMode);
        int textStartOffsetPx = _layout.GetTextStartOffsetPx(GetSourceLineCount(), _appearance.ShowLineNumbers);
        int leftX = contentX + textStartOffsetPx + (diagram.BlockquoteColumns * cellW);
        int boxW = Math.Max(120, contentWidthPx - textStartOffsetPx - (diagram.BlockquoteColumns * cellW) - 24);
        int bodyTop = _layout.PreviewRect.Y + _layout.DocumentHeaderHeightPx + _layout.PanePaddingY - (int)_scrollPx;
        int lineY = bodyTop + _lineMetrics.GetLineTopY(diagram.VisualLineIndex);
        int reservedH = _lineMetrics.GetLineHeight(diagram.VisualLineIndex);
        int boxH = Math.Max(cellH + 8, reservedH - DiagramMarginPx);
        int boxY = lineY + Math.Max(0, (reservedH - boxH) / 2);

        bool showingSource = IsDiagramShowingSource(diagram.Id);
        int toggleW = Math.Max(68, (8 * _layout.GutterCellWidthPx) + 18);
        int toggleH = Math.Max(20, DiagramHeaderHeightPx - 8);
        PaneRect toggleRect = new(Math.Max(leftX + 8, leftX + boxW - toggleW - 8), boxY + ((DiagramHeaderHeightPx - toggleH) / 2), toggleW, toggleH);

        int availDiagW = Math.Max(24, boxW - 16);
        int availDiagH = Math.Max(24, boxH - DiagramHeaderHeightPx - 16);
        int diagW = availDiagW;
        int diagH = availDiagH;
        if (!showingSource && _diagramSizes.TryGetValue(diagram.Id, out (int WidthPx, int HeightPx) size) && size.WidthPx > 0 && size.HeightPx > 0)
        {
            float scale = Math.Min(1.0f, Math.Min(availDiagW / (float)size.WidthPx, availDiagH / (float)size.HeightPx));
            diagW = Math.Max(24, (int)MathF.Round(size.WidthPx * scale));
            diagH = Math.Max(24, (int)MathF.Round(size.HeightPx * scale));
        }

        int diagX = leftX + Math.Max(8, (boxW - diagW) / 2);
        int contentTopY = boxY + DiagramHeaderHeightPx + 4;
        int diagY = contentTopY + Math.Max(0, (availDiagH - diagH) / 2);

        return new DiagramVisualBounds
        {
            BoxRect = new PaneRect(leftX, boxY, boxW, boxH),
            DiagramRect = new PaneRect(diagX, diagY, diagW, diagH),
            ToggleSourceButtonRect = toggleRect,
            ShowingSource = showingSource,
            Kind = diagram.Kind,
            RawSource = diagram.RawSource,
            WidthPx = diagW,
            HeightPx = diagH,
        };
    }

    /// <inheritdoc />
    public PaneRect? ComputeImageLinkButtonRect(ImageRegion image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (string.IsNullOrWhiteSpace(image.LinkTarget) || !_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        ImageVisualBounds? bounds = ComputeImageBounds(image);
        if (bounds is null || bounds.ResolvedLocalPath is null || bounds.IntrinsicSize is not { IsValid: true })
        {
            return null;
        }

        PaneRect card = bounds.BoxRect;
        if (card.Width < 96 || card.Height < 36)
        {
            return null;
        }

        int smallCellW = Math.Max(1, _layout.GutterCellWidthPx);
        int cellH = Math.Max(10, _layout.CellHeightPx);
        int iconReservePx = Math.Max(18, cellH);
        int btnH = Math.Max(22, cellH + 6);
        int btnW = Math.Min(card.Width - 16, Math.Max(108, (9 * smallCellW) + iconReservePx + 24));
        if (btnW < 52)
        {
            return null;
        }

        int x = Math.Max(card.X + 8, card.Right - btnW - 8);
        int y = card.Y + 8;
        return new PaneRect(x, y, btnW, btnH);
    }

    /// <summary>Hit-tests the floating link action pill on linked preview image cards.</summary>
    public ImageRegion? HitTestImageLinkButton(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        IReadOnlyList<ImageRegion> images = _document.Layout.Images;
        for (int i = 0; i < images.Count; i++)
        {
            ImageRegion image = images[i];
            if (string.IsNullOrWhiteSpace(image.LinkTarget))
            {
                continue;
            }

            if (ComputeImageLinkButtonRect(image) is { IsVisible: true } pillRect && pillRect.Contains(x, y))
            {
                return image;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ImageStripVisualBounds? ComputeImageStripBounds(ImageStripRegion strip)
    {
        ArgumentNullException.ThrowIfNull(strip);
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        return _imageResolver.ComputeStripVisualBounds(
            strip,
            _layout,
            _lineMetrics,
            _scrollPx,
            _document.ActiveFile?.FullPath,
            _workspaceRoot,
            _appearance.PreviewWidthPercent,
            _appearance.ViewMode,
            GetSourceLineCount(),
            _appearance.ShowLineNumbers,
            _appearance.LoadRemoteImages,
            IsDarkTheme());
    }

    /// <summary>Hit-tests standalone images, inline images, and horizontal badge strips for a wrapping hyperlink or remote image URL.</summary>
    public string? HitTestImageLink(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        if (HitTestInlineImage(x, y) is { } inlineBounds)
        {
            if (!string.IsNullOrWhiteSpace(inlineBounds.LinkTarget))
            {
                return inlineBounds.LinkTarget;
            }

            if (inlineBounds.IsRemote)
            {
                return inlineBounds.Source;
            }
        }

        IReadOnlyList<ImageStripRegion> strips = _document.Layout.ImageStrips;
        for (int i = 0; i < strips.Count; i++)
        {
            ImageStripVisualBounds? stripBounds = ComputeImageStripBounds(strips[i]);
            if (stripBounds is null || !stripBounds.StripRect.Contains(x, y))
            {
                continue;
            }

            IReadOnlyList<ImageStripItemBounds> items = stripBounds.Items;
            for (int j = 0; j < items.Count; j++)
            {
                ImageStripItemBounds item = items[j];
                if (item.IsHiddenByTheme || !item.Rect.Contains(x, y))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(item.LinkTarget))
                {
                    return item.LinkTarget;
                }

                if (item.IsRemote)
                {
                    return item.Source;
                }
            }
        }

        IReadOnlyList<ImageRegion> images = _document.Layout.Images;
        for (int i = 0; i < images.Count; i++)
        {
            ImageRegion image = images[i];
            ImageVisualBounds? bounds = ComputeImageBounds(image);
            if (bounds is null || bounds.IsHiddenByTheme || !bounds.BoxRect.Contains(x, y))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(image.LinkTarget))
            {
                return image.LinkTarget;
            }

            if (bounds.IsRemote)
            {
                return image.Source;
            }
        }

        return null;
    }

    /// <summary>Hit-tests standalone local images with valid intrinsic dimensions at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public PreviewLocalImage? HitTestLocalImage(int x, int y)
    {
        if (!_layout.PreviewRect.IsVisible)
        {
            return null;
        }

        IReadOnlyList<ImageRegion> images = _document.Layout.Images;
        for (int i = 0; i < images.Count; i++)
        {
            ImageRegion image = images[i];
            ImageVisualBounds? bounds = ComputeImageBounds(image);
            if (bounds is null
                || bounds.IsHiddenByTheme
                || bounds.ResolvedLocalPath is not { } localPath
                || bounds.IntrinsicSize is not { IsValid: true } intrinsicSize
                || !bounds.BoxRect.Contains(x, y))
            {
                continue;
            }

            return new PreviewLocalImage(image, localPath, intrinsicSize);
        }

        return null;
    }

    /// <summary>Collects all resolved local standalone images in document order for Image Viewer prev/next navigation.</summary>
    public IReadOnlyList<PreviewLocalImage> CollectLocalImages()
    {
        IReadOnlyList<ImageRegion> images = _document.Layout.Images;
        if (images.Count == 0)
        {
            return [];
        }

        List<PreviewLocalImage> result = [];
        for (int i = 0; i < images.Count; i++)
        {
            ImageRegion image = images[i];
            ImageVisualBounds? bounds = _imageResolver.ComputeVisualBounds(
                image,
                _layout,
                _lineMetrics,
                _scrollPx,
                _document.ActiveFile?.FullPath,
                _workspaceRoot,
                _appearance.PreviewWidthPercent,
                _appearance.ViewMode,
                GetSourceLineCount(),
                _appearance.ShowLineNumbers,
                IsDarkTheme(),
                _appearance.LoadRemoteImages);

            if (!bounds.IsHiddenByTheme
                && bounds.ResolvedLocalPath is { } localPath
                && bounds.IntrinsicSize is { IsValid: true } intrinsicSize)
            {
                result.Add(new PreviewLocalImage(image, localPath, intrinsicSize));
            }
        }

        return result;
    }

    private HashSet<DetailsSectionId>? BuildCollapsedDetailsSet()
    {
        IReadOnlyList<DetailsRegion> sections = _document.Layout.DetailsSections;
        if (sections.Count == 0)
        {
            return null;
        }

        HashSet<DetailsSectionId>? collapsed = null;
        for (int i = 0; i < sections.Count; i++)
        {
            DetailsRegion section = sections[i];
            bool expanded = _toggledDetailsIds.Contains(section.Id) ? !section.IsInitiallyOpen : section.IsInitiallyOpen;
            if (!expanded)
            {
                collapsed ??= [];
                collapsed.Add(section.Id);
            }
        }

        return collapsed;
    }

    private bool IsDarkTheme()
    {
        EscMark.Markdown.Abstractions.Styling.RgbaColor bg = _appearance.Palette[EscMark.Markdown.Abstractions.Styling.ColorSlot.Background];
        return ((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) < 128_000;
    }

    private int GetSourceLineCount() => _document.Buffer?.LineCount ?? 1;
}
