using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Document.Tabs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.StartPage;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Workspace.StartPage;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Unified pointer region covering pane scrollbars, dividers, file tree, raw editor, and preview pane.
/// </summary>
internal sealed class DocumentPointerRegion : IPointerRegion
{
    private readonly Workbench _workbench;

    public DocumentPointerRegion(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public bool TryPointerDown(InputEvent.PointerDown down, out IActiveDrag? startedDrag)
    {
        startedDrag = null;

        if (HitTestScrollbar(down.X, down.Y) is { } sbHit)
        {
            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            bool started = sbHit.Pane switch
            {
                PaneFocus.Preview => _workbench.Preview.StartScrollbarDrag(sbHit.Geometry, down.Y),
                PaneFocus.Editor => _workbench.Editor.StartScrollbarDrag(sbHit.Geometry, down.Y),
                PaneFocus.FileTree => _workbench.Workspace.StartScrollbarDrag(sbHit.Geometry, down.Y),
                _ => false,
            };

            if (started)
            {
                if (!sbHit.Geometry.ThumbRect.Contains(down.X, down.Y))
                {
                    switch (sbHit.Pane)
                    {
                        case PaneFocus.Preview: _workbench.Preview.UpdateScrollbarDrag(down.Y); break;
                        case PaneFocus.Editor: _workbench.Editor.UpdateScrollbarDrag(down.Y); break;
                        case PaneFocus.FileTree: _workbench.Workspace.UpdateScrollbarDrag(down.Y); break;
                    }
                }

                _workbench.IsRepaintRequired = true;
                startedDrag = ScrollbarDrag.Vertical(_workbench, sbHit.Pane);
                return true;
            }
        }

        if (_workbench.Layout.IsOverTreeDivider(down.X, down.Y))
        {
            if (down.ClickCount >= 2)
            {
                _workbench.Layout.SetTreeWidthRatio(WorkbenchMetrics.DefaultTreeWidthRatio);
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus("Sidebar width reset");
                return true;
            }

            _workbench.Chrome.SetCursorShape(PointerCursor.ResizeHorizontal);
            startedDrag = new PaneResizeDrag(_workbench, isTreeDivider: true);
            return true;
        }

        if (_workbench.Layout.IsOverSplitDivider(down.X, down.Y, _workbench.Appearance.ViewMode))
        {
            if (down.ClickCount >= 2)
            {
                _workbench.ResetSplitRatio();
                return true;
            }

            _workbench.Chrome.SetCursorShape(_workbench.Appearance.ViewMode == ViewMode.SplitHorizontal
                ? PointerCursor.ResizeHorizontal
                : PointerCursor.ResizeVertical);
            startedDrag = new PaneResizeDrag(_workbench, isTreeDivider: false);
            return true;
        }

        if (_workbench.Layout.FileTreeRect.Contains(down.X, down.Y))
        {
            HandleTreeDown(down);
            return true;
        }

        if (_workbench.Document.HasOpenDocument && TryHandleTabStripDown(down.X, down.Y))
        {
            return true;
        }

        if (!_workbench.Document.HasOpenDocument)
        {
            StartPageLayout startPage = _workbench.Workspace.StartPage;
            if (StartPageLayoutComposer.HitTestAction(startPage, down.X, down.Y) is { } action)
            {
                _workbench.ActivateStartPageAction(action);
                return true;
            }

            if (StartPageLayoutComposer.HitTestEntry(startPage, down.X, down.Y) is { } entry)
            {
                if (entry.IsFolder)
                {
                    _workbench.OpenWorkspaceFolder(entry.Path);
                }
                else
                {
                    _workbench.OpenExternalFile(entry.Path);
                }

                return true;
            }
        }

        if (_workbench.Layout.EditorRect.Contains(down.X, down.Y) && _workbench.Document.Buffer is not null)
        {
            startedDrag = HandleEditorDown(down);
            return true;
        }

        if (_workbench.Layout.PreviewRect.Contains(down.X, down.Y))
        {
            startedDrag = HandlePreviewDown(down);
            return true;
        }

        return false;
    }

    public bool TrySecondaryPointerDown(InputEvent.SecondaryPointerDown down)
    {
        if (_workbench.Layout.PreviewRect.Contains(down.X, down.Y)
            && down.Y >= _workbench.Layout.PreviewRect.Y + _workbench.Layout.DocumentHeaderHeightPx
            && _workbench.Preview.HitTestLocalImage(down.X, down.Y) is { } localImage)
        {
            _workbench.SetFocus(PaneFocus.Preview);
            _workbench.OpenImageViewer(localImage);
            return true;
        }

        return false;
    }

    public bool TryMiddlePointerDown(InputEvent.MiddlePointerDown down)
    {
        if (_workbench.Document.HasOpenDocument)
        {
            IReadOnlyList<DocumentTabInfo> tabs = _workbench.Document.Tabs;
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].Bounds.Contains(down.X, down.Y))
                {
                    _workbench.RequestCloseTab(tabs[i].Index);
                    return true;
                }
            }
        }

        if (!_workbench.Layout.PreviewRect.Contains(down.X, down.Y)
            || down.Y < _workbench.Layout.PreviewRect.Y + _workbench.Layout.DocumentHeaderHeightPx)
        {
            return false;
        }

        string? link = HitTestPreviewLink(down.X, down.Y);
        if (string.IsNullOrWhiteSpace(link))
        {
            return false;
        }

        _workbench.SetFocus(PaneFocus.Preview);
        _workbench.ActivateLink(link, openInNewWindow: true);
        return true;
    }

    public bool TryResolveHover(int x, int y, out HoverState hover, out PointerCursor cursor)
    {
        cursor = PointerCursor.Arrow;
        string? link = null;
        ImageId? hoveredImageId = null;
        ImageId? imageLinkButtonId = null;
        CodeBlockId? copyId = null;
        CodeBlockId? sbBlockId = null;
        EditorTableId? tableId = null;
        EditorTableId? tableFmtId = null;
        EditorTableId? tableSbId = null;
        PaneFocus? scrollbar = null;
        int? treeRow = null;
        int? outlineIndex = null;
        SidebarTab? sidebarTab = null;
        int? tabIndex = null;
        int? tabCloseIndex = null;
        bool newTabBtn = false;
        StartPageAction? startAction = null;
        int? startFileIdx = null;
        int? startFolderIdx = null;
        DetailsSectionId? detailsId = null;
        DiagramId? diagramToggleId = null;
        int? taskCheckboxIdx = null;

        if (HitTestScrollbar(x, y) is { } hoveredSb)
        {
            scrollbar = hoveredSb.Pane;
        }
        else if (_workbench.Layout.IsOverTreeDivider(x, y))
        {
            cursor = PointerCursor.ResizeHorizontal;
        }
        else if (_workbench.Layout.IsOverSplitDivider(x, y, _workbench.Appearance.ViewMode))
        {
            cursor = _workbench.Appearance.ViewMode == ViewMode.SplitHorizontal
                ? PointerCursor.ResizeHorizontal
                : PointerCursor.ResizeVertical;
        }
        else if (_workbench.Layout.FileTreeRect.Contains(x, y))
        {
            if (_workbench.Workspace.FilesTabBounds.Contains(x, y))
            {
                sidebarTab = SidebarTab.Files;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Workspace.OutlineTabBounds.Contains(x, y))
            {
                sidebarTab = SidebarTab.Outline;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Workspace.ActiveSidebarTab == SidebarTab.Outline)
            {
                int relY = y - _workbench.Layout.FileTreeRect.Y - _workbench.Layout.PaneHeaderHeightPx - 4 + _workbench.Workspace.OutlineScrollOffsetPx;
                int row = relY / Math.Max(1, _workbench.Layout.CellHeightPx);
                if (row >= 0 && row < _workbench.Document.Layout.Headings.Count)
                {
                    outlineIndex = row;
                    cursor = PointerCursor.Hand;
                }
            }
            else
            {
                int relY = y - _workbench.Layout.FileTreeRect.Y - _workbench.Layout.TreeContentTopOffsetPx + (int)_workbench.Workspace.ScrollPx;
                int row = relY / Math.Max(1, _workbench.Layout.CellHeightPx);
                if (row >= 0 && row < _workbench.Workspace.VisibleNodes.Count)
                {
                    treeRow = row;
                    cursor = PointerCursor.Hand;
                }
                else
                {
                    cursor = PointerCursor.Arrow;
                }
            }
        }
        else if (_workbench.Document.HasOpenDocument && TryResolveTabStripHover(x, y, out tabIndex, out tabCloseIndex, out newTabBtn))
        {
            cursor = PointerCursor.Hand;
        }
        else if (!_workbench.Document.HasOpenDocument && TryResolveStartPageHover(x, y, out startAction, out startFileIdx, out startFolderIdx))
        {
            cursor = PointerCursor.Hand;
        }
        else if (_workbench.Layout.PreviewRect.Contains(x, y) && _workbench.Document.HasOpenDocument)
        {
            if (y < _workbench.Layout.PreviewRect.Y + _workbench.Layout.DocumentHeaderHeightPx)
            {
                cursor = PointerCursor.Arrow;
            }
            else if (_workbench.Preview.HitTestDetailsSummary(x, y) is { } dId)
            {
                detailsId = dId;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestDiagramToggle(x, y) is { } diagId)
            {
                diagramToggleId = diagId;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestTaskCheckbox(x, y) is { } cbHit)
            {
                taskCheckboxIdx = cbHit.VisualLineIndex;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestCodeBlockCopyButton(x, y) is { } cId)
            {
                copyId = cId;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestCodeBlockScrollbar(x, y) is { } bId)
            {
                sbBlockId = bId;
                cursor = PointerCursor.Arrow;
            }
            else if (_workbench.Preview.HitTestImageLinkButton(x, y) is { } imgLinkHit)
            {
                hoveredImageId = imgLinkHit.Id;
                imageLinkButtonId = imgLinkHit.Id;
                link = imgLinkHit.LinkTarget;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestLocalImage(x, y) is { } localImg)
            {
                hoveredImageId = localImg.Region.Id;
                link = !string.IsNullOrWhiteSpace(localImg.Region.LinkTarget) ? localImg.Region.LinkTarget : null;
                cursor = PointerCursor.Hand;
            }
            else if (_workbench.Preview.HitTestInlineImage(x, y) is { LinkTarget: { Length: > 0 } inlineLink })
            {
                link = inlineLink;
                cursor = PointerCursor.Hand;
            }
            else
            {
                link = HitTestPreviewLink(x, y);
                cursor = link is not null ? PointerCursor.Hand : PointerCursor.TextBeam;
            }
        }
        else if (_workbench.Layout.EditorRect.Contains(x, y))
        {
            if (y < _workbench.Layout.EditorRect.Y + _workbench.Layout.DocumentHeaderHeightPx)
            {
                cursor = PointerCursor.Arrow;
            }
            else
            {
                _workbench.Editor.EnsureWrapUpdated();
                _workbench.Editor.UpdateTableHover(x, y);
                tableId = _workbench.Editor.HoveredTableId;
                tableFmtId = _workbench.Editor.IsTableFormatButtonHovered ? tableId : null;
                if (tableFmtId is not null)
                {
                    cursor = PointerCursor.Hand;
                }
                else if (_workbench.Editor.HitTestTableScrollbar(x, y) is { } hitTableSb)
                {
                    tableSbId = hitTableSb;
                    cursor = PointerCursor.Arrow;
                }
                else
                {
                    cursor = PointerCursor.TextBeam;
                }
            }
        }

        hover = new HoverState
        {
            Scrollbar = scrollbar,
            FileTreeRowIndex = treeRow,
            OutlineIndex = outlineIndex,
            SidebarTab = sidebarTab,
            TabIndex = tabIndex,
            TabCloseIndex = tabCloseIndex,
            NewTabButton = newTabBtn,
            StartPageAction = startAction,
            StartPageRecentFileIndex = startFileIdx,
            StartPageRecentFolderIndex = startFolderIdx,
            DetailsSummaryId = detailsId,
            DiagramToggleId = diagramToggleId,
            TaskCheckboxIndex = taskCheckboxIdx,
            LinkUrl = link,
            HoveredImageId = hoveredImageId,
            ImageLinkButtonId = imageLinkButtonId,
            CodeBlockCopyId = copyId,
            CodeBlockScrollbarId = sbBlockId,
            EditorTableId = tableId,
            EditorTableFormatButtonId = tableFmtId,
            EditorTableScrollbarId = tableSbId,
        };
        return true;
    }

    public void HandleWheel(InputEvent.MouseWheel wheel)
    {
        float deltaPx = -wheel.DeltaLines * _workbench.Layout.CellHeightPx * 3.0f;

        if (_workbench.Layout.FileTreeRect.Contains(wheel.X, wheel.Y))
        {
            if (_workbench.Workspace.ActiveSidebarTab == SidebarTab.Outline)
            {
                _workbench.Workspace.ScrollOutlineBy(deltaPx);
            }
            else
            {
                _workbench.Workspace.ScrollBy(deltaPx);
            }
        }
        else if (_workbench.Layout.EditorRect.Contains(wheel.X, wheel.Y))
        {
            if (_workbench.Editor.TryScrollTableByWheel(
                    wheel.X,
                    wheel.Y,
                    wheel.DeltaLines,
                    wheel.DeltaHorizontalLines,
                    wheel.Modifiers))
            {
                _workbench.IsRepaintRequired = true;
                return;
            }

            _workbench.Editor.ScrollBy(deltaPx);
            if (_workbench.Appearance.SyncScroll)
            {
                _workbench.ScrollSync.SyncPreviewToEditor();
            }
        }
        else if (_workbench.Layout.PreviewRect.Contains(wheel.X, wheel.Y))
        {
            if (_workbench.Preview.TryScrollCodeBlockByWheel(
                    wheel.X,
                    wheel.Y,
                    wheel.DeltaLines,
                    wheel.DeltaHorizontalLines,
                    wheel.Modifiers))
            {
                _workbench.IsRepaintRequired = true;
                return;
            }

            _workbench.Preview.ScrollBy(deltaPx);
            _workbench.SyncOutlineActiveHeading();
            if (_workbench.Appearance.SyncScroll)
            {
                _workbench.ScrollSync.SyncEditorToPreview();
            }
        }

        _workbench.IsRepaintRequired = true;
    }

    private bool TryHandleTabStripDown(int x, int y)
    {
        if (_workbench.Document.NewTabButtonBounds.Contains(x, y))
        {
            _workbench.NewUntitledDocument();
            return true;
        }

        IReadOnlyList<DocumentTabInfo> tabs = _workbench.Document.Tabs;
        for (int i = 0; i < tabs.Count; i++)
        {
            DocumentTabInfo tab = tabs[i];
            if (tab.CloseButtonBounds.Contains(x, y))
            {
                _workbench.RequestCloseTab(tab.Index);
                return true;
            }

            if (tab.Bounds.Contains(x, y))
            {
                _workbench.SelectTab(tab.Index);
                return true;
            }
        }

        return false;
    }

    private bool TryResolveTabStripHover(int x, int y, out int? tabIndex, out int? tabCloseIndex, out bool newTabBtn)
    {
        tabIndex = null;
        tabCloseIndex = null;
        newTabBtn = false;

        if (_workbench.Document.NewTabButtonBounds.Contains(x, y))
        {
            newTabBtn = true;
            return true;
        }

        IReadOnlyList<DocumentTabInfo> tabs = _workbench.Document.Tabs;
        for (int i = 0; i < tabs.Count; i++)
        {
            DocumentTabInfo tab = tabs[i];
            if (tab.CloseButtonBounds.Contains(x, y))
            {
                tabIndex = tab.Index;
                tabCloseIndex = tab.Index;
                return true;
            }

            if (tab.Bounds.Contains(x, y))
            {
                tabIndex = tab.Index;
                return true;
            }
        }

        return false;
    }

    private bool TryResolveStartPageHover(int x, int y, out StartPageAction? action, out int? fileIdx, out int? folderIdx)
    {
        action = null;
        fileIdx = null;
        folderIdx = null;

        StartPageLayout startPage = _workbench.Workspace.StartPage;
        if (StartPageLayoutComposer.HitTestAction(startPage, x, y) is { } hitAction)
        {
            action = hitAction;
            return true;
        }

        for (int i = 0; i < startPage.RecentFiles.Count; i++)
        {
            if (startPage.RecentFiles[i].Bounds.Contains(x, y))
            {
                fileIdx = i;
                return true;
            }
        }

        for (int i = 0; i < startPage.RecentFolders.Count; i++)
        {
            if (startPage.RecentFolders[i].Bounds.Contains(x, y))
            {
                folderIdx = i;
                return true;
            }
        }

        return false;
    }

    private void HandleTreeDown(InputEvent.PointerDown down)
    {
        _workbench.SetFocus(PaneFocus.FileTree);

        if (_workbench.Workspace.FilesTabBounds.Contains(down.X, down.Y))
        {
            _workbench.Workspace.SetSidebarTab(SidebarTab.Files);
            _workbench.IsRepaintRequired = true;
            return;
        }

        if (_workbench.Workspace.OutlineTabBounds.Contains(down.X, down.Y))
        {
            _workbench.Workspace.SetSidebarTab(SidebarTab.Outline);
            _workbench.SyncOutlineActiveHeading();
            _workbench.IsRepaintRequired = true;
            return;
        }

        if (_workbench.Workspace.ActiveSidebarTab == SidebarTab.Outline)
        {
            int outlineRelY = down.Y - _workbench.Layout.FileTreeRect.Y - _workbench.Layout.PaneHeaderHeightPx - 4 + _workbench.Workspace.OutlineScrollOffsetPx;
            int outlineRow = outlineRelY / Math.Max(1, _workbench.Layout.CellHeightPx);
            if (outlineRow >= 0 && outlineRow < _workbench.Document.Layout.Headings.Count)
            {
                _workbench.JumpToOutlineHeading(outlineRow);
            }

            return;
        }

        int relY = down.Y - _workbench.Layout.FileTreeRect.Y - _workbench.Layout.TreeContentTopOffsetPx + (int)_workbench.Workspace.ScrollPx;
        int row = relY / Math.Max(1, _workbench.Layout.CellHeightPx);
        if (row >= 0 && row < _workbench.Workspace.VisibleNodes.Count)
        {
            _workbench.Workspace.SelectIndex(row);
            FileTreeNode node = _workbench.Workspace.VisibleNodes[row];
            if (node.Kind == FileEntryKind.Directory)
            {
                _workbench.Workspace.ToggleDirectory(node.Id);
            }
            else
            {
                _workbench.RequestOpenFile(node.Id, revealInTree: false);
            }
        }

        _workbench.IsRepaintRequired = true;
    }

    private IActiveDrag? HandleEditorDown(InputEvent.PointerDown down)
    {
        var buffer = _workbench.Document.Buffer!;
        _workbench.SetFocus(PaneFocus.Editor);
        _workbench.SetMode(SessionMode.EditInsert);
        _workbench.Preview.Selection.Clear();
        _workbench.SyncPreviewSelectionToEditor();

        if (down.Y < _workbench.Layout.EditorRect.Y + _workbench.Layout.DocumentHeaderHeightPx)
        {
            _workbench.IsRepaintRequired = true;
            return null;
        }

        _workbench.Editor.EnsureWrapUpdated();
        IReadOnlyList<EditorTableRegion> tables = _workbench.Editor.Tables;
        EditorTableId? fmtId = _workbench.Editor.TableFormat.HitTestFormatButton(
            tables,
            _workbench.Document.EditorWrap,
            _workbench.Layout,
            _workbench.Editor.ScrollPx,
            _workbench.SourceLineCount,
            _workbench.Appearance.ShowLineNumbers,
            down.X,
            down.Y);
        if (fmtId is not null)
        {
            for (int i = 0; i < tables.Count; i++)
            {
                if (tables[i].Id == fmtId)
                {
                    _workbench.FormatSingleEditorTable(tables[i]);
                    return null;
                }
            }
        }

        if (_workbench.Editor.HitTestTableScrollbar(down.X, down.Y) is { } sbTableId
            && _workbench.Editor.FindTable(sbTableId) is { } sbTable
            && _workbench.Editor.TryStartTableScrollbarDrag(sbTable, down.X, down.Y))
        {
            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            _workbench.IsRepaintRequired = true;
            return ScrollbarDrag.EditorTable(_workbench, sbTable.Id);
        }

        TextPosition pos = HitTestEditor(down.X, down.Y);
        IActiveDrag? drag = null;
        if (down.ClickCount >= 3)
        {
            buffer.SelectLineAt(pos.Line);
        }
        else if (down.ClickCount == 2)
        {
            buffer.SelectWordAt(pos);
        }
        else if (down.Modifiers.HasFlag(KeyModifiers.Alt))
        {
            buffer.MoveTo(pos);
            buffer.Selection = new TextSelection(pos, pos, IsBox: true);
            drag = SelectionDrag.EditorBox(_workbench, down.X, down.Y, HitTestEditor);
        }
        else
        {
            buffer.MoveTo(pos, down.Modifiers.HasFlag(KeyModifiers.Shift) ? SelectionMode.Linear : SelectionMode.None);
            drag = SelectionDrag.EditorLinear(_workbench, down.X, down.Y, HitTestEditor);
        }

        _workbench.SyncEditorFocusToPreview();
        _workbench.Chrome.SetCursorShape(PointerCursor.TextBeam);
        _workbench.RefreshChrome();
        _workbench.IsRepaintRequired = true;
        return drag;
    }

    private IActiveDrag? HandlePreviewDown(InputEvent.PointerDown down)
    {
        _workbench.SetFocus(PaneFocus.Preview);
        if (_workbench.Document.Buffer is { } buffer)
        {
            buffer.Selection = null;
        }

        if (down.Y < _workbench.Layout.PreviewRect.Y + _workbench.Layout.DocumentHeaderHeightPx)
        {
            _workbench.IsRepaintRequired = true;
            return null;
        }

        if (_workbench.Preview.HitTestDetailsSummary(down.X, down.Y) is { } detailsId)
        {
            _workbench.ToggleDetailsSection(detailsId);
            return null;
        }

        if (_workbench.Preview.HitTestDiagramToggle(down.X, down.Y) is { } diagId)
        {
            _workbench.ToggleDiagramSource(diagId);
            return null;
        }

        if (_workbench.Preview.HitTestTaskCheckbox(down.X, down.Y) is { } checkbox)
        {
            _workbench.ToggleTaskCheckbox(checkbox);
            return null;
        }

        if (_workbench.Preview.HitTestCodeBlockCopyButton(down.X, down.Y) is { } copyId
            && _workbench.Document.Layout.FindCodeBlock(copyId) is { } copyBlock)
        {
            _workbench.EmitEffect(new HostEffect.CopyToClipboard { Text = copyBlock.RawCode });
            _workbench.Preview.MarkCodeBlockCopied(copyBlock.Id);
            _workbench.SetStatus("Copied code block");
            return null;
        }

        if (_workbench.Preview.HitTestCodeBlockScrollbar(down.X, down.Y) is { } sbId
            && _workbench.Document.Layout.FindCodeBlock(sbId) is { } sbBlock
            && _workbench.Preview.TryStartCodeBlockScrollbarDrag(sbBlock, down.X, down.Y))
        {
            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            _workbench.IsRepaintRequired = true;
            return ScrollbarDrag.CodeBlock(_workbench, sbBlock.Id);
        }

        if (_workbench.Preview.HitTestImageLinkButton(down.X, down.Y) is { } imgLinkHit
            && !string.IsNullOrWhiteSpace(imgLinkHit.LinkTarget))
        {
            _workbench.Preview.Selection.Clear();
            _workbench.SyncPreviewSelectionToEditor();
            _workbench.ActivateLink(imgLinkHit.LinkTarget, openInNewWindow: down.Modifiers.HasFlag(KeyModifiers.Control));
            return null;
        }

        if (_workbench.Preview.HitTestLocalImage(down.X, down.Y) is { } localImg)
        {
            _workbench.Preview.Selection.Clear();
            _workbench.SyncPreviewSelectionToEditor();
            if (down.Modifiers.HasFlag(KeyModifiers.Control) && !string.IsNullOrWhiteSpace(localImg.Region.LinkTarget))
            {
                _workbench.ActivateLink(localImg.Region.LinkTarget, openInNewWindow: true);
                return null;
            }

            _workbench.OpenImageViewer(localImg);
            return null;
        }

        if (_workbench.Preview.HitTestInlineImage(down.X, down.Y) is { LinkTarget: { Length: > 0 } inlineLink })
        {
            _workbench.Preview.Selection.Clear();
            _workbench.SyncPreviewSelectionToEditor();
            _workbench.ActivateLink(inlineLink, openInNewWindow: down.Modifiers.HasFlag(KeyModifiers.Control));
            return null;
        }

        TextPosition pos = _workbench.Preview.HitTest(down.X, down.Y);
        IActiveDrag? drag = null;
        bool openLinkInNewWindow = down.Modifiers.HasFlag(KeyModifiers.Control);
        if (down.ClickCount >= 3)
        {
            _workbench.Preview.Selection.SelectLineAt(pos, _workbench.Document.Layout);
            _workbench.SyncPreviewSelectionToEditor(revealInEditor: true);
        }
        else if (down.ClickCount == 2)
        {
            _workbench.Preview.Selection.SelectWordAt(pos, _workbench.Document.Layout);
            _workbench.SyncPreviewSelectionToEditor(revealInEditor: true);
        }
        else if (down.Modifiers.HasFlag(KeyModifiers.Shift) && _workbench.Preview.Selection.Selection is { } existing)
        {
            _workbench.Preview.Selection.Selection = existing with { Active = pos };
            _workbench.SyncPreviewSelectionToEditor(revealInEditor: true);
            drag = SelectionDrag.Preview(_workbench, down.X, down.Y, HitTestPreview, HitTestPreviewLink, openLinkInNewWindow);
        }
        else
        {
            _workbench.Preview.Selection.Selection = new TextSelection(pos, pos);
            _workbench.SyncPreviewSelectionToEditor();
            drag = SelectionDrag.Preview(_workbench, down.X, down.Y, HitTestPreview, HitTestPreviewLink, openLinkInNewWindow);
        }

        _workbench.Chrome.SetCursorShape(PointerCursor.TextBeam);
        _workbench.IsRepaintRequired = true;
        return drag;
    }

    private (PaneFocus Pane, ScrollbarGeometry Geometry)? HitTestScrollbar(int x, int y)
    {
        if (_workbench.Preview.ComputeScrollbarGeometry() is { } previewSb && previewSb.TrackRect.Contains(x, y))
        {
            return (PaneFocus.Preview, previewSb);
        }

        if (_workbench.Editor.ComputeScrollbarGeometry() is { } editorSb && editorSb.TrackRect.Contains(x, y))
        {
            return (PaneFocus.Editor, editorSb);
        }

        if (_workbench.Workspace.ComputeScrollbarGeometry() is { } treeSb && treeSb.TrackRect.Contains(x, y))
        {
            return (PaneFocus.FileTree, treeSb);
        }

        return null;
    }

    private TextPosition HitTestPreview(int px, int py) => _workbench.Preview.HitTest(px, py);

    private TextPosition HitTestEditor(int px, int py)
    {
        if (_workbench.Document.Buffer is not { } buffer)
        {
            return TextPosition.Zero;
        }

        _workbench.Editor.EnsureWrapUpdated();
        int textOffset = _workbench.Layout.EditorTextStartOffsetPx;
        int headerH = _workbench.Layout.DocumentHeaderHeightPx;
        int visRow = (int)MathF.Floor((py - _workbench.Layout.EditorRect.Y - headerH - _workbench.Layout.PanePaddingY + _workbench.Editor.ScrollPx) / Math.Max(1, _workbench.Layout.CellHeightPx));
        float relX = px - _workbench.Layout.EditorRect.X - textOffset;
        IReadOnlyList<WrappedEditorRow> wrapRows = _workbench.Editor.WrapRows;
        if (visRow >= 0 && visRow < wrapRows.Count
            && wrapRows[visRow].TableId is { } tableId
            && _workbench.Appearance.ScrollEditorTables)
        {
            relX += _workbench.Editor.GetTableHorizontalScrollPx(tableId);
        }
        else if (!_workbench.Appearance.EditorWordWrap)
        {
            relX += _workbench.Editor.HorizontalScrollCols * Math.Max(1, _workbench.Layout.CellWidthPx);
        }

        int visCol = (int)MathF.Round(relX / Math.Max(1, _workbench.Layout.CellWidthPx));
        return buffer.ClampPosition(_workbench.Document.EditorWrap.ToLogical(visRow, visCol));
    }

    private string? HitTestPreviewLink(int px, int py)
    {
        if (_workbench.Preview.HitTestImageLink(px, py) is { } imageLink)
        {
            return imageLink;
        }

        DocumentLayout wrapped = _workbench.Document.Layout;
        if (wrapped.Lines.Count == 0)
        {
            return null;
        }

        int textStartX = _workbench.Layout.PreviewContentOriginX + _workbench.Layout.PreviewTextStartOffsetPx;
        int headerH = _workbench.Layout.DocumentHeaderHeightPx;
        int contentY = (int)MathF.Floor(py - _workbench.Layout.PreviewRect.Y - headerH - _workbench.Layout.PanePaddingY + _workbench.Preview.ScrollPx);
        if (contentY < 0 || contentY >= _workbench.Preview.Metrics.TotalHeightPx)
        {
            return null;
        }

        int lineIdx = _workbench.Preview.Metrics.FindLineAtY(contentY);
        if (lineIdx < 0 || lineIdx >= wrapped.Lines.Count)
        {
            return null;
        }

        int cellW = Math.Max(1, _workbench.Preview.Metrics.GetLineCellWidth(lineIdx));
        int col = (int)MathF.Floor((px - textStartX) / (float)cellW);
        if (col < 0)
        {
            return null;
        }

        int cursor = 0;
        ReadOnlySpan<StyledSpan> spans = wrapped.Lines[lineIdx].Spans.Span;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            int next = cursor + span.Length;
            if (col >= cursor && col < next)
            {
                return span.LinkTarget;
            }

            cursor = next;
        }

        return null;
    }
}
