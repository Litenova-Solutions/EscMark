using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Typography;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Explicit per-frame rendering context carrying the narrow read-only workbench views passed to styles, pane painters, and modal painters.
/// </summary>
internal sealed class PaintContext
{
    /// <summary>Active backend render target.</summary>
    public required IRenderTarget RenderTarget { get; init; }

    /// <summary>Glyph, rounded corner mask, and icon atlas.</summary>
    public required GlyphAtlas Atlas { get; init; }

    /// <summary>Shared GPU frame batcher bound for this frame.</summary>
    public required IGpuFrameBatch Batch { get; init; }

    /// <summary>Open workbench aggregate root supplying the narrow read-only views.</summary>
    public required IWorkbench Workbench { get; init; }

    /// <summary>Active visual surface style strategy.</summary>
    public required ISurfaceStyle Style { get; init; }

    /// <summary>Read-only view of active theme, style, view mode, and preferences.</summary>
    public IAppearanceView Appearance => Workbench.Appearance;

    /// <summary>Read-only view of viewport metrics and pane bounding rectangles.</summary>
    public IWorkspaceLayoutView Layout => Workbench.Layout;

    /// <summary>Read-only view of top/bottom chrome layout, menus, hover targets, and status text.</summary>
    public IChromeView Chrome => Workbench.Chrome;

    /// <summary>Read-only view of the currently open document and its rendered layout.</summary>
    public IOpenDocumentView Document => Workbench.Document;

    /// <summary>Read-only view of the raw Markdown editor pane.</summary>
    public IEditorPaneView Editor => Workbench.Editor;

    /// <summary>Read-only view of the rendered Markdown preview pane.</summary>
    public IPreviewPaneView Preview => Workbench.Preview;

    /// <summary>Read-only view of the workspace directory tree and selection.</summary>
    public IWorkspaceView Workspace => Workbench.Workspace;

    /// <summary>Read-only view of the floating Find Bar and search results.</summary>
    public IFindBarView FindBar => Workbench.FindBar;

    /// <summary>Read-only view of the active modal dialog overlay.</summary>
    public IDialogView Dialogs => Workbench.Dialogs;

    /// <summary>Active semantic color palette.</summary>
    public ColorPalette Palette => Appearance.Palette;

    /// <summary>Loaded FreeType font set and heading metrics.</summary>
    public FontSet Fonts => Atlas.Fonts;

    /// <summary>Monospace body cell width in physical pixels.</summary>
    public int CellWidthPx => Atlas.Fonts.CellWidthPx;

    /// <summary>Monospace body cell height in physical pixels.</summary>
    public int CellHeightPx => Atlas.Fonts.CellHeightPx;

    /// <summary>Submits all queued geometry in <see cref="Batch"/> to the bound renderer.</summary>
    public void Flush() => Batch.Flush();
}
