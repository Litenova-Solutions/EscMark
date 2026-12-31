using EscMark.Linux.Abstractions.Styling;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Strategy encapsulating all visual geometry and chrome drawing differences between Flat, ClassicTui, Islands, and Shadcn UI styles.
/// </summary>
internal interface ISurfaceStyle
{
    /// <summary>UI style identity implemented by this strategy.</summary>
    UiStyle Style { get; }

    /// <summary>Semantic chrome color slots used by shared painters.</summary>
    SurfaceAccentSlots AccentSlots { get; }

    /// <summary>Whether box-drawing characters use heavier classic terminal strokes.</summary>
    bool HeavyBoxDrawing { get; }

    /// <summary>Whether panes render as floating rounded card frames.</summary>
    bool HasCardFrames { get; }

    /// <summary>Whether buttons, badges, and controls use rounded corners.</summary>
    bool HasRoundedButtons { get; }

    /// <summary>Horizontal drop shadow offset for floating popups in physical pixels.</summary>
    int PopupShadowOffsetX { get; }

    /// <summary>Vertical drop shadow offset for floating popups in physical pixels.</summary>
    int PopupShadowOffsetY { get; }

    /// <summary>Opacity alpha channel for floating popup drop shadows.</summary>
    byte PopupShadowAlpha { get; }

    /// <summary>Returns the primary border stroke thickness in physical pixels.</summary>
    /// <param name="cellWidthPx">Monospace cell width in physical pixels.</param>
    int GetBorderThicknessPx(int cellWidthPx);

    /// <summary>Returns the inner clip inset in physical pixels required to keep content clear of rounded corners or thick borders.</summary>
    /// <param name="cellWidthPx">Monospace cell width in physical pixels.</param>
    int GetInnerClipInsetPx(int cellWidthPx);

    /// <summary>Returns the outer window backdrop clear color.</summary>
    /// <param name="palette">Active semantic color palette.</param>
    RgbaColor GetBackdropColor(ColorPalette palette);

    /// <summary>Returns the outer borderless window frame color.</summary>
    /// <param name="palette">Active semantic color palette.</param>
    RgbaColor GetFrameBorderColor(ColorPalette palette);

    /// <summary>Draws any background card behind a pane before its content paints.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Pane rectangle.</param>
    void DrawPaneBackdrop(PaintContext ctx, PaneRect rect);

    /// <summary>Draws the outer border or classic embedded-title frame around a pane.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Pane rectangle.</param>
    /// <param name="isFocused">Whether the pane currently holds focus.</param>
    /// <param name="title">Optional embedded frame title for classic terminal style.</param>
    /// <param name="rightTag">Optional right-aligned tag for classic terminal style.</param>
    /// <param name="headerHeightPx">Header strip height in physical pixels.</param>
    void DrawPaneFrame(PaintContext ctx, PaneRect rect, bool isFocused, string title = "", string rightTag = "", int headerHeightPx = 0);

    /// <summary>Draws a document or tool pane header strip inside <paramref name="rect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Pane bounding rectangle.</param>
    /// <param name="headerHeightPx">Header height in physical pixels.</param>
    /// <param name="title">Display title.</param>
    /// <param name="rightTag">Right-aligned mode or kind tag.</param>
    /// <param name="isFocused">Whether the pane is focused.</param>
    void DrawPaneHeader(PaintContext ctx, PaneRect rect, int headerHeightPx, string title, string rightTag, bool isFocused);

    /// <summary>Draws the background and border chrome for a button.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Button rectangle.</param>
    /// <param name="isHovered">Whether the pointer hovers the button.</param>
    /// <param name="isActive">Whether the button represents an active toggle state.</param>
    /// <param name="isPrimary">Whether the button uses primary accent styling.</param>
    /// <param name="isDestructive">Whether the button uses destructive warning styling.</param>
    void DrawButtonChrome(PaintContext ctx, PaneRect rect, bool isHovered, bool isActive, bool isPrimary, bool isDestructive = false);

    /// <summary>Draws the outer container frame around a segmented control group.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Segmented control bounding rectangle.</param>
    void DrawSegmentedControlFrame(PaintContext ctx, PaneRect rect);

    /// <summary>Draws an individual item inside a segmented control group.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Segment bounding rectangle.</param>
    /// <param name="isActive">Whether this segment is currently selected.</param>
    /// <param name="isHovered">Whether the pointer hovers this segment.</param>
    /// <param name="isLastSegment">Whether this is the final segment in the group.</param>
    void DrawSegmentedControlItem(PaintContext ctx, PaneRect rect, bool isActive, bool isHovered, bool isLastSegment);

    /// <summary>Draws a floating popup menu or tooltip frame with optional drop shadow.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Popup bounding rectangle.</param>
    /// <param name="drawShadow">Whether to render a drop shadow behind the panel.</param>
    void DrawPopupFrame(PaintContext ctx, PaneRect rect, bool drawShadow = true);

    /// <summary>Draws a modal dialog surface and border with optional border color override.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Modal bounding rectangle.</param>
    /// <param name="borderOverride">Optional explicit border color override.</param>
    void DrawModalFrame(PaintContext ctx, PaneRect rect, RgbaColor? borderOverride = null);

    /// <summary>Draws the bottom status bar background and top divider rule.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Status bar bounds.</param>
    void DrawStatusBarBackground(PaintContext ctx, PaneRect rect);

    /// <summary>Draws the top menu bar background and bottom divider rule.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Menu bar bounds.</param>
    void DrawTopMenuBarBackground(PaintContext ctx, PaneRect rect);

    /// <summary>Draws a divider bar between panes when the style shows flat dividers.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Divider bounds.</param>
    void DrawDivider(PaintContext ctx, PaneRect rect);

    /// <summary>Draws a vertical pane scrollbar track and thumb.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="geometry">Computed scrollbar geometry.</param>
    /// <param name="isHovered">Whether the pointer hovers the scrollbar.</param>
    /// <param name="isDragging">Whether the user is dragging the scrollbar thumb.</param>
    void DrawScrollbar(PaintContext ctx, ScrollbarGeometry geometry, bool isHovered, bool isDragging);
}
