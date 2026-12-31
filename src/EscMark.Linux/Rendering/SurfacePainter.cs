using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Chrome;
using EscMark.Linux.Dialogs;
using EscMark.Linux.Finding;
using EscMark.Linux.Graphics;
using EscMark.Linux.Panes;
using EscMark.Linux.Styles;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Linux.Rendering;

/// <summary>
/// Root frame compositor delegating pane, chrome, find bar, dialog, popup, and tooltip painting to constructor-injected collaborators.
/// </summary>
internal sealed class SurfacePainter : ISurfacePainter
{
    private readonly GpuFrameBatch _batch;
    private readonly TopMenuBarPainter _topMenuBarPainter;
    private readonly StatusBarPainter _statusBarPainter;
    private readonly PopupMenuPainter _popupMenuPainter;
    private readonly HoverTooltipPainter _tooltipPainter;
    private readonly FindBarPainter _findBarPainter;
    private readonly OverlayHostPainter _overlayHostPainter;
    private readonly FileTreePainter _fileTreePainter;
    private readonly PreviewPanePainter _previewPainter;
    private readonly EditorPanePainter _editorPainter;
    private readonly TabStripPainter _tabStripPainter;
    private int _cachedVisibleNodeCount = -1;
    private int _cachedMarkdownFileCount = -1;
    private string _cachedFileCountText = "0 files";
    private string? _cachedRootDir;
    private string _cachedWorkspaceTitle = "Workspace";

    /// <summary>Creates a surface painter with explicit rendering collaborators.</summary>
    public SurfacePainter(
        GpuFrameBatch batch,
        TopMenuBarPainter topMenuBarPainter,
        StatusBarPainter statusBarPainter,
        PopupMenuPainter popupMenuPainter,
        HoverTooltipPainter tooltipPainter,
        FindBarPainter findBarPainter,
        OverlayHostPainter overlayHostPainter,
        FileTreePainter fileTreePainter,
        PreviewPanePainter previewPainter,
        EditorPanePainter editorPainter,
        TabStripPainter tabStripPainter)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(topMenuBarPainter);
        ArgumentNullException.ThrowIfNull(statusBarPainter);
        ArgumentNullException.ThrowIfNull(popupMenuPainter);
        ArgumentNullException.ThrowIfNull(tooltipPainter);
        ArgumentNullException.ThrowIfNull(findBarPainter);
        ArgumentNullException.ThrowIfNull(overlayHostPainter);
        ArgumentNullException.ThrowIfNull(fileTreePainter);
        ArgumentNullException.ThrowIfNull(previewPainter);
        ArgumentNullException.ThrowIfNull(editorPainter);
        ArgumentNullException.ThrowIfNull(tabStripPainter);

        _batch = batch;
        _topMenuBarPainter = topMenuBarPainter;
        _statusBarPainter = statusBarPainter;
        _popupMenuPainter = popupMenuPainter;
        _tooltipPainter = tooltipPainter;
        _findBarPainter = findBarPainter;
        _overlayHostPainter = overlayHostPainter;
        _fileTreePainter = fileTreePainter;
        _previewPainter = previewPainter;
        _editorPainter = editorPainter;
        _tabStripPainter = tabStripPainter;
    }

    /// <inheritdoc />
    public void Paint(IRenderTarget target, GlyphAtlas atlas, IWorkbench workbench)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(atlas);
        ArgumentNullException.ThrowIfNull(workbench);

        ISurfaceStyle style = SurfaceStyleCatalog.Get(workbench.Appearance.Style);
        _batch.BeginFrame(target, atlas);
        _batch.HeavyBoxDrawing = style.HeavyBoxDrawing;

        var ctx = new PaintContext
        {
            RenderTarget = target,
            Atlas = atlas,
            Batch = _batch,
            Workbench = workbench,
            Style = style,
        };

        RgbaColor backdrop = style.GetBackdropColor(ctx.Palette);
        target.Clear(backdrop);

        IWorkspaceLayoutView layout = workbench.Layout;
        IChromeView chrome = workbench.Chrome;
        int visiblePanes = (layout.FileTreeRect.IsVisible ? 1 : 0)
            + (layout.EditorRect.IsVisible ? 1 : 0)
            + (layout.PreviewRect.IsVisible ? 1 : 0);
        string docTitle = TextTruncator.FormatDocumentTitle(workbench.Document);
        int docHeaderH = layout.DocumentHeaderHeightPx;
        string rootDir = workbench.Workspace.RootDirectory;
        if (!string.Equals(_cachedRootDir, rootDir, StringComparison.Ordinal))
        {
            _cachedRootDir = rootDir;
            string title = Path.GetFileName(rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            _cachedWorkspaceTitle = string.IsNullOrEmpty(title) ? "Workspace" : title;
            _cachedVisibleNodeCount = -1;
        }

        string workspaceTitle = workbench.Workspace.HasWorkspace ? _cachedWorkspaceTitle : "No Folder";
        IReadOnlyList<FileTreeNode> visibleNodes = workbench.Workspace.VisibleNodes;
        if (visibleNodes.Count != _cachedVisibleNodeCount)
        {
            int fileCount = 0;
            for (int i = 0; i < visibleNodes.Count; i++)
            {
                if (visibleNodes[i].Kind == FileEntryKind.MarkdownFile)
                {
                    fileCount++;
                }
            }

            _cachedVisibleNodeCount = visibleNodes.Count;
            if (fileCount != _cachedMarkdownFileCount)
            {
                _cachedMarkdownFileCount = fileCount;
                _cachedFileCountText = fileCount == 1 ? "1 file" : $"{fileCount} files";
            }
        }

        string fileCountText = workbench.Workspace.HasWorkspace ? _cachedFileCountText : string.Empty;

        PaintPane(ctx, _fileTreePainter, layout.FileTreeRect, workspaceTitle, fileCountText, layout.PaneHeaderHeightPx, visiblePanes > 1 && chrome.Focus == PaneFocus.FileTree);
        PaintPane(ctx, _editorPainter, layout.EditorRect, docTitle, "Markdown", docHeaderH, visiblePanes > 1 && chrome.Focus == PaneFocus.Editor);
        PaintPane(
            ctx,
            _previewPainter,
            layout.PreviewRect,
            workbench.Document.HasOpenDocument ? docTitle : AppMetadata.Current.Name,
            workbench.Document.HasOpenDocument ? "Preview" : string.Empty,
            Math.Max(layout.PaneHeaderHeightPx, docHeaderH),
            visiblePanes > 1 && chrome.Focus == PaneFocus.Preview);

        _tabStripPainter.Paint(ctx);

        _batch.Reset();
        _topMenuBarPainter.Paint(ctx);
        _statusBarPainter.Paint(ctx);
        ctx.Flush();

        PaintOverlays(ctx, workbench);

        if (!workbench.Appearance.UseNativeWindowFrame)
        {
            _batch.Reset();
            RgbaColor frameColor = style.GetFrameBorderColor(ctx.Palette);
            int w = layout.ViewportWidthPx;
            int h = layout.ViewportHeightPx;
            _batch.AddRect(0, 0, w, 1, frameColor);
            _batch.AddRect(0, h - 1, w, 1, frameColor);
            _batch.AddRect(0, 0, 1, h, frameColor);
            _batch.AddRect(w - 1, 0, 1, h, frameColor);
            ctx.Flush();
        }
    }

    private void PaintOverlays(PaintContext ctx, IWorkbench workbench)
    {
        if (workbench.FindBar.IsOpen)
        {
            _findBarPainter.Paint(ctx);
        }

        if (workbench.Dialogs.Overlay is not ActiveOverlay.None)
        {
            _overlayHostPainter.Paint(ctx);
        }

        IChromeView chrome = workbench.Chrome;
        ChromeLayoutSnapshot snapshot = chrome.Snapshot;
        if (chrome.OpenMenuId is not null)
        {
            _popupMenuPainter.PaintOpenDropdown(ctx);
        }
        else if (chrome.IsPreviewWidthPopupOpen && snapshot.PreviewWidthPopupRect.IsVisible)
        {
            _popupMenuPainter.PaintPanel(
                ctx,
                snapshot.PreviewWidthPopupRect,
                snapshot.PreviewWidthItems,
                chrome.Hover.PreviewWidthItemIndex,
                activeSubParent: null);
        }
        else if (chrome.IsAppearancePopupOpen && snapshot.AppearancePopupRect.IsVisible)
        {
            _popupMenuPainter.PaintPanel(
                ctx,
                snapshot.AppearancePopupRect,
                snapshot.AppearancePopupItems,
                chrome.Hover.AppearancePopupItemIndex,
                activeSubParent: null);
        }
        else if (workbench.Dialogs.Overlay is ActiveOverlay.None or ActiveOverlay.ImageViewer)
        {
            _tooltipPainter.Paint(ctx);
        }
    }

    private static void PaintPane(
        PaintContext ctx,
        IPanePainter painter,
        PaneRect rect,
        string title,
        string rightTag,
        int headerHeightPx,
        bool isFocused)
    {
        if (!rect.IsVisible)
        {
            return;
        }

        ctx.Batch.Reset();
        ctx.Style.DrawPaneBackdrop(ctx, rect);
        ctx.Flush();

        painter.Paint(ctx, rect);

        ctx.Batch.Reset();
        ctx.Style.DrawPaneFrame(ctx, rect, isFocused, title, rightTag, headerHeightPx);
        ctx.Flush();
    }
}
