using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Shared modal backdrop, frame, header, input box, and styled dialog button helpers built on <see cref="Abstractions.ISurfaceStyle"/>.
/// </summary>
internal sealed class ModalChromePainter
{
    /// <summary>Draws the translucent backdrop behind a modal overlay.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void DrawBackdrop(PaintContext ctx)
    {
        int vpW = ctx.Layout.ViewportWidthPx;
        int vpH = ctx.Layout.ViewportHeightPx;
        ctx.Batch.AddRect(0, 0, vpW, vpH, new RgbaColor(0, 0, 0, 135));
    }

    /// <summary>Draws the modal backdrop, floating surface frame, and header strip.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="box">Modal bounding rectangle.</param>
    /// <param name="title">Header title text.</param>
    public void BeginModal(PaintContext ctx, PaneRect box, string title)
    {
        ctx.Batch.Reset();
        DrawBackdrop(ctx);
        ctx.Style.DrawModalFrame(ctx, box);
        DrawHeader(ctx, box, title);
    }

    /// <summary>Draws the modal title text and horizontal divider rule.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="box">Modal bounding rectangle.</param>
    /// <param name="title">Header title text.</param>
    public void DrawHeader(PaintContext ctx, PaneRect box, string title)
    {
        int cellH = ctx.CellHeightPx;
        ctx.Batch.DrawTextRun(title, box.X + 20, box.Y + 14, new TextStyle(ctx.Style.AccentSlots.ModalTitle, Flags: TextStyleFlags.Bold), ctx.Palette);
        ctx.Batch.AddRect(box.X + 1, box.Y + cellH + 22, Math.Max(1, box.Width - 2), 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <summary>Draws a horizontal footer separator line above dialog action buttons.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="box">Modal bounding rectangle.</param>
    /// <param name="footerLineY">Y coordinate of the divider rule.</param>
    public void DrawFooterDivider(PaintContext ctx, PaneRect box, int footerLineY)
    {
        ctx.Batch.AddRect(box.X + 1, footerLineY, Math.Max(1, box.Width - 2), 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <summary>Draws a styled text input surface inside a modal dialog.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Input field bounding rectangle.</param>
    public void DrawInputBox(PaintContext ctx, PaneRect rect)
    {
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Surface]);
            ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Border]);
        }
        else
        {
            ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Surface]);
            ctx.Batch.AddRect(rect.X, rect.Y, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
            ctx.Batch.AddRect(rect.X, rect.Bottom - 1, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
            ctx.Batch.AddRect(rect.X, rect.Y, 1, rect.Height, ctx.Palette[ColorSlot.Border]);
            ctx.Batch.AddRect(rect.Right - 1, rect.Y, 1, rect.Height, ctx.Palette[ColorSlot.Border]);
        }
    }

    /// <summary>Draws a styled modal dialog action button.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="buttonRect">Button bounding rectangle.</param>
    /// <param name="label">Centered button label.</param>
    /// <param name="kind">Semantic button styling kind.</param>
    /// <param name="isFocused">Whether the button has keyboard focus.</param>
    /// <param name="isHovered">Whether the pointer hovers the button.</param>
    public void DrawButton(
        PaintContext ctx,
        PaneRect buttonRect,
        string label,
        DialogButtonKind kind,
        bool isFocused,
        bool isHovered)
    {
        bool isPrimary = kind == DialogButtonKind.Primary;
        bool isDestructive = kind == DialogButtonKind.Destructive;
        ctx.Style.DrawButtonChrome(ctx, buttonRect, isHovered, isFocused, isPrimary, isDestructive);

        ColorSlot fgSlot = isPrimary
            ? ColorSlot.Background
            : isDestructive && (isHovered || isFocused)
                ? ColorSlot.AccentRed
                : isHovered || isFocused
                    ? ColorSlot.ForegroundBright
                    : ColorSlot.ForegroundPrimary;
        TextStyleFlags flags = isPrimary || isFocused ? TextStyleFlags.Bold : TextStyleFlags.None;
        float textX = buttonRect.X + ((buttonRect.Width - (label.Length * ctx.CellWidthPx)) * 0.5f);
        float textY = buttonRect.Y + ((buttonRect.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawTextRun(label, textX, textY, new TextStyle(fgSlot, Flags: flags), ctx.Palette);
    }

    /// <summary>Computes the default centered modal bounding rectangle for list and prompt overlays.</summary>
    /// <param name="vpW">Viewport width in physical pixels.</param>
    /// <param name="vpH">Viewport height in physical pixels.</param>
    public static PaneRect ComputeDefaultModalRect(int vpW, int vpH)
    {
        int boxW = Math.Clamp((int)(vpW * 0.62f), 420, Math.Min(820, vpW - 40));
        int boxH = Math.Clamp((int)(vpH * 0.60f), 260, Math.Min(560, vpH - 40));
        return new PaneRect((vpW - boxW) / 2, (vpH - boxH) / 2, boxW, boxH);
    }
}
