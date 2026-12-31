using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.StartPage;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Consolidated pointer hover targets across chrome strips, pane scrollbars, inline regions, and modal dialogs.
/// </summary>
public sealed class HoverState : IEquatable<HoverState>
{
    /// <summary>Shared empty hover state with no active targets.</summary>
    public static HoverState Empty { get; } = new();

    /// <summary>Hovered top-level menu header identifier.</summary>
    public MenuId? MenuId { get; init; }

    /// <summary>Hovered dropdown menu item index.</summary>
    public int? DropdownItemIndex { get; init; }

    /// <summary>Hovered cascading submenu item index.</summary>
    public int? SubmenuItemIndex { get; init; }

    /// <summary>Hovered Preview width popup item index.</summary>
    public int? PreviewWidthItemIndex { get; init; }

    /// <summary>Hovered Appearance (theme and style) popup item index.</summary>
    public int? AppearancePopupItemIndex { get; init; }

    /// <summary>Hovered visible row index in the file tree sidebar.</summary>
    public int? FileTreeRowIndex { get; init; }

    /// <summary>Hovered bottom status bar button.</summary>
    public ChromeButton? Button { get; init; }

    /// <summary>Hovered integrated titlebar window control button.</summary>
    public ChromeButton? WindowButton { get; init; }

    /// <summary>Hovered pane vertical scrollbar.</summary>
    public PaneFocus? Scrollbar { get; init; }

    /// <summary>Hovered hyperlink URL in the preview pane.</summary>
    public string? LinkUrl { get; init; }

    /// <summary>Hovered standalone image card in the preview pane.</summary>
    public ImageId? HoveredImageId { get; init; }

    /// <summary>Hovered floating link action button on a linked preview image card.</summary>
    public ImageId? ImageLinkButtonId { get; init; }

    /// <summary>Hovered copy button on a rendered code block.</summary>
    public CodeBlockId? CodeBlockCopyId { get; init; }

    /// <summary>Hovered horizontal scrollbar on a rendered code block.</summary>
    public CodeBlockId? CodeBlockScrollbarId { get; init; }

    /// <summary>Hovered Markdown table region in the raw editor.</summary>
    public EditorTableId? EditorTableId { get; init; }

    /// <summary>Hovered inline format button for an editor table.</summary>
    public EditorTableId? EditorTableFormatButtonId { get; init; }

    /// <summary>Hovered horizontal scrollbar on a scrollable editor table block.</summary>
    public EditorTableId? EditorTableScrollbarId { get; init; }

    /// <summary>Hovered button inside the unsaved changes dialog.</summary>
    public UnsavedChangesChoice? UnsavedChoice { get; init; }

    /// <summary>Hovered control inside the floating Find Bar.</summary>
    public FindBarControl? FindBarControl { get; init; }

    /// <summary>Hovered button inside the About EscMark dialog.</summary>
    public AboutDialogButton? AboutButton { get; init; }

    /// <summary>Hovered toolbar button inside the preview Image Viewer modal.</summary>
    public ImageViewerButton? ImageViewerButton { get; init; }

    /// <summary>Hovered primary action button on the Start Page.</summary>
    public StartPageAction? StartPageAction { get; init; }

    /// <summary>Hovered recent file entry index on the Start Page.</summary>
    public int? StartPageRecentFileIndex { get; init; }

    /// <summary>Hovered recent folder entry index on the Start Page.</summary>
    public int? StartPageRecentFolderIndex { get; init; }

    /// <summary>Hovered document tab index in the tab strip.</summary>
    public int? TabIndex { get; init; }

    /// <summary>Hovered document tab close button index in the tab strip.</summary>
    public int? TabCloseIndex { get; init; }

    /// <summary>Whether the new-tab button in the tab strip is hovered.</summary>
    public bool NewTabButton { get; init; }

    /// <summary>Hovered heading row index in the sidebar outline panel.</summary>
    public int? OutlineIndex { get; init; }

    /// <summary>Hovered sidebar tab header.</summary>
    public SidebarTab? SidebarTab { get; init; }

    /// <summary>Hovered collapsible details summary identifier in the preview pane.</summary>
    public DetailsSectionId? DetailsSummaryId { get; init; }

    /// <summary>Hovered source toggle button identifier on a rendered diagram block.</summary>
    public DiagramId? DiagramToggleId { get; init; }

    /// <summary>Hovered task list checkbox index in the preview pane.</summary>
    public int? TaskCheckboxIndex { get; init; }

    /// <summary>Returns <see langword="true"/> when all hover target properties match <paramref name="other"/>.</summary>
    /// <param name="other">Other hover state to compare.</param>
    public bool IsEquivalentTo(HoverState? other) => Equals(other);

    /// <inheritdoc />
    public bool Equals(HoverState? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return MenuId == other.MenuId
            && DropdownItemIndex == other.DropdownItemIndex
            && SubmenuItemIndex == other.SubmenuItemIndex
            && PreviewWidthItemIndex == other.PreviewWidthItemIndex
            && AppearancePopupItemIndex == other.AppearancePopupItemIndex
            && FileTreeRowIndex == other.FileTreeRowIndex
            && Equals(Button, other.Button)
            && Equals(WindowButton, other.WindowButton)
            && Scrollbar == other.Scrollbar
            && string.Equals(LinkUrl, other.LinkUrl, StringComparison.Ordinal)
            && HoveredImageId == other.HoveredImageId
            && ImageLinkButtonId == other.ImageLinkButtonId
            && CodeBlockCopyId == other.CodeBlockCopyId
            && CodeBlockScrollbarId == other.CodeBlockScrollbarId
            && EditorTableId == other.EditorTableId
            && EditorTableFormatButtonId == other.EditorTableFormatButtonId
            && EditorTableScrollbarId == other.EditorTableScrollbarId
            && UnsavedChoice == other.UnsavedChoice
            && FindBarControl == other.FindBarControl
            && AboutButton == other.AboutButton
            && ImageViewerButton == other.ImageViewerButton
            && StartPageAction == other.StartPageAction
            && StartPageRecentFileIndex == other.StartPageRecentFileIndex
            && StartPageRecentFolderIndex == other.StartPageRecentFolderIndex
            && TabIndex == other.TabIndex
            && TabCloseIndex == other.TabCloseIndex
            && NewTabButton == other.NewTabButton
            && OutlineIndex == other.OutlineIndex
            && SidebarTab == other.SidebarTab
            && DetailsSummaryId == other.DetailsSummaryId
            && DiagramToggleId == other.DiagramToggleId
            && TaskCheckboxIndex == other.TaskCheckboxIndex;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is HoverState other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(MenuId);
        hash.Add(DropdownItemIndex);
        hash.Add(SubmenuItemIndex);
        hash.Add(PreviewWidthItemIndex);
        hash.Add(AppearancePopupItemIndex);
        hash.Add(FileTreeRowIndex);
        hash.Add(Button);
        hash.Add(WindowButton);
        hash.Add(Scrollbar);
        hash.Add(LinkUrl, StringComparer.Ordinal);
        hash.Add(HoveredImageId);
        hash.Add(ImageLinkButtonId);
        hash.Add(CodeBlockCopyId);
        hash.Add(CodeBlockScrollbarId);
        hash.Add(EditorTableId);
        hash.Add(EditorTableFormatButtonId);
        hash.Add(EditorTableScrollbarId);
        hash.Add(UnsavedChoice);
        hash.Add(FindBarControl);
        hash.Add(AboutButton);
        hash.Add(ImageViewerButton);
        hash.Add(StartPageAction);
        hash.Add(StartPageRecentFileIndex);
        hash.Add(StartPageRecentFolderIndex);
        hash.Add(TabIndex);
        hash.Add(TabCloseIndex);
        hash.Add(NewTabButton);
        hash.Add(OutlineIndex);
        hash.Add(SidebarTab);
        hash.Add(DetailsSummaryId);
        hash.Add(DiagramToggleId);
        hash.Add(TaskCheckboxIndex);
        return hash.ToHashCode();
    }
}
