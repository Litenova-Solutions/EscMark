using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Chrome;

/// <summary>
/// Paints the bottom interactive status bar, pane dividers, mode prompts, segmented view switcher, and center status text.
/// </summary>
internal sealed class StatusBarPainter
{
    /// <summary>Paints pane dividers and the bottom interactive status bar.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        IWorkspaceLayoutView layout = ctx.Layout;
        IChromeView chrome = ctx.Chrome;
        ChromeLayoutSnapshot snapshot = chrome.Snapshot;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        RgbaColor borderColor = ctx.Style.GetFrameBorderColor(ctx.Palette);

        ctx.Style.DrawDivider(ctx, layout.TreeSplitterRect);
        ctx.Style.DrawDivider(ctx, layout.SplitDividerRect);

        PaneRect bar = layout.StatusBarRect;
        ctx.Style.DrawStatusBarBackground(ctx, bar);
        float barTextY = bar.Y + ((bar.Height - cellH) * 0.5f);

        if (PaintPromptMode(ctx, bar, barTextY))
        {
            return;
        }

        if (snapshot.ViewSegmentGroupRect.IsVisible)
        {
            ctx.Style.DrawSegmentedControlFrame(ctx, snapshot.ViewSegmentGroupRect);
        }

        if (snapshot.UtilitySeparatorX > 0)
        {
            ctx.Batch.AddRect(
                snapshot.UtilitySeparatorX,
                bar.Y + 7,
                1,
                Math.Max(1, bar.Height - 14),
                borderColor.WithAlpha(185));
        }

        IReadOnlyList<ChromeButton> buttons = snapshot.StatusButtons;
        int lastViewSegmentIndex = FindLastViewSegmentIndex(buttons);
        for (int i = 0; i < buttons.Count; i++)
        {
            PaintStatusButton(ctx, buttons[i], isLastViewSegment: i == lastViewSegmentIndex);
        }

        PaintCenterStatus(ctx, bar, barTextY, cellW);
    }

    private static bool PaintPromptMode(PaintContext ctx, PaneRect bar, float barTextY)
    {
        IChromeView chrome = ctx.Chrome;
        if (chrome.Mode == SessionMode.Command)
        {
            ctx.Batch.DrawTextRun($":{chrome.CommandText}|", bar.X + 10, barTextY, new TextStyle(ColorSlot.ForegroundBright), ctx.Palette);
            return true;
        }

        if (chrome.Mode == SessionMode.Search)
        {
            SearchResultSet previewResults = ctx.FindBar.PreviewMatches;
            string countHint = chrome.Focus != PaneFocus.FileTree && ctx.FindBar.IsActive
                ? $"  [{previewResults.Matches.Count} matches]"
                : string.Empty;
            ctx.Batch.DrawTextRun($"/{chrome.SearchPromptText}|{countHint}", bar.X + 10, barTextY, new TextStyle(ColorSlot.AccentYellow), ctx.Palette);
            return true;
        }

        return false;
    }

    private static void PaintCenterStatus(PaintContext ctx, PaneRect bar, float barTextY, int cellW)
    {
        IChromeView chrome = ctx.Chrome;
        ChromeLayoutSnapshot snapshot = chrome.Snapshot;
        int centerStartX = snapshot.StatusCenterStartX;
        if (chrome.Mode == SessionMode.EditNormal)
        {
            const string vimTag = "VIM NORMAL";
            int tagW = (vimTag.Length * cellW) + 12;
            int tagH = Math.Max(18, bar.Height - 8);
            int tagY = bar.Y + ((bar.Height - tagH) / 2);
            ctx.Style.DrawButtonChrome(ctx, new PaneRect(centerStartX, tagY, tagW, tagH), isHovered: false, isActive: true, isPrimary: false);
            ctx.Batch.DrawTextRun(vimTag, centerStartX + 6, barTextY, new TextStyle(ColorSlot.AccentOrange, Flags: TextStyleFlags.Bold), ctx.Palette);
            centerStartX += tagW + 10;
        }

        int centerAvailPx = snapshot.StatusCenterEndX - centerStartX;
        if (centerAvailPx <= cellW * 4)
        {
            return;
        }

        string centerText = BuildCenterStatus(ctx);
        ColorSlot centerSlot = chrome.Hover.Button is not null || !string.IsNullOrEmpty(chrome.Hover.LinkUrl)
            ? ColorSlot.AccentBlue
            : ColorSlot.ForegroundSecondary;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(centerText, centerAvailPx, cellW),
            centerStartX,
            barTextY,
            new TextStyle(centerSlot),
            ctx.Palette);
    }

    private static void PaintStatusButton(PaintContext ctx, ChromeButton button, bool isLastViewSegment)
    {
        PaneRect r = button.Bounds;
        bool isHovered = Equals(ctx.Chrome.Hover.Button, button);
        bool isViewSegment = button.Command is ViewCommand.SetViewMode;

        RgbaColor fg = ResolveButtonForeground(ctx, button, isHovered, isViewSegment, out bool isPrimaryAccent);
        DrawButtonBackground(ctx, r, button, isHovered, isViewSegment, isPrimaryAccent, isLastViewSegment);
        DrawButtonContent(ctx, r, button, fg, isHovered);
    }

    private static RgbaColor ResolveButtonForeground(
        PaintContext ctx,
        ChromeButton button,
        bool isHovered,
        bool isViewSegment,
        out bool isPrimaryAccent)
    {
        isPrimaryAccent = false;
        if (button.IsAccent && button.Command is ViewCommand.ToggleEditMode)
        {
            isPrimaryAccent = true;
            return ctx.Palette[ColorSlot.Background];
        }

        if (button.IsAccent && button.Command is DocumentCommand.Save)
        {
            return ctx.Palette[ColorSlot.Background];
        }

        if (button.IsActive)
        {
            return isHovered
                ? ctx.Palette[ColorSlot.SelectionForeground]
                : ctx.Palette[ColorSlot.AccentBlue];
        }

        return isHovered
            ? ctx.Palette[ColorSlot.ForegroundBright]
            : isViewSegment
                ? ctx.Palette[ColorSlot.ForegroundSecondary]
                : ctx.Palette[ColorSlot.ForegroundSecondary];
    }

    private static void DrawButtonBackground(
        PaintContext ctx,
        PaneRect r,
        ChromeButton button,
        bool isHovered,
        bool isViewSegment,
        bool isPrimaryAccent,
        bool isLastViewSegment)
    {
        if (button.IsAccent && button.Command is DocumentCommand.Save)
        {
            RgbaColor bg = isHovered
                ? ctx.Palette[ColorSlot.AccentGreen].Blend(ctx.Palette[ColorSlot.ForegroundBright], 0.15f)
                : ctx.Palette[ColorSlot.AccentGreen];
            FillBox(ctx, r, bg, rounded: !isViewSegment);
            return;
        }

        if (isPrimaryAccent)
        {
            ColorSlot pillBg = ctx.Chrome.Mode switch
            {
                SessionMode.EditInsert => ColorSlot.AccentGreen,
                SessionMode.EditNormal => ColorSlot.AccentBlue,
                _ => ColorSlot.AccentCyan,
            };
            RgbaColor bg = isHovered
                ? ctx.Palette[pillBg].Blend(ctx.Palette[ColorSlot.ForegroundBright], 0.15f)
                : ctx.Palette[pillBg];
            FillBox(ctx, r, bg, rounded: true);
            return;
        }

        if (isViewSegment)
        {
            if (button.IsActive)
            {
                RgbaColor segBg = isHovered ? ctx.Palette[ColorSlot.SelectionBackground] : ctx.Palette[ColorSlot.Surface];
                ctx.Batch.AddRect(r, segBg);
                ctx.Batch.AddRect(r.X + 1, r.Bottom - 2, Math.Max(1, r.Width - 2), 2, ctx.Palette[ColorSlot.AccentBlue]);
            }
            else if (isHovered)
            {
                ctx.Batch.AddRect(r, ctx.Palette[ColorSlot.Surface]);
            }

            if (!isLastViewSegment)
            {
                ctx.Batch.AddRect(r.Right, r.Y + 3, 1, Math.Max(1, r.Height - 6), ctx.Palette[ColorSlot.Border].WithAlpha(180));
            }

            return;
        }

        ctx.Style.DrawButtonChrome(ctx, r, isHovered, button.IsActive, isPrimary: false);
    }

    private static void DrawButtonContent(PaintContext ctx, PaneRect r, ChromeButton button, RgbaColor fg, bool isHovered)
    {
        float curX = r.X + 8;
        if (button.Icon is { } icon)
        {
            GlyphEntry glyph = ctx.Atlas.GetIcon(icon);
            float iconX = button.Label.Length == 0
                ? MathF.Round(r.X + ((r.Width - glyph.Width) * 0.5f))
                : MathF.Round(r.X + 7);
            float iconY = MathF.Round(r.Y + ((r.Height - glyph.Height) * 0.5f));
            ctx.Batch.AddGlyph(iconX, iconY, glyph, fg);
            curX = iconX + glyph.Width + 6;
        }

        if (button.Label.Length > 0)
        {
            float textY = r.Y + ((r.Height - ctx.CellHeightPx) * 0.5f);
            ColorSlot fgSlot = button.IsAccent
                ? ColorSlot.Background
                : button.IsActive && !isHovered
                    ? ColorSlot.AccentBlue
                    : isHovered && button.IsActive
                        ? ColorSlot.SelectionForeground
                        : isHovered
                            ? ColorSlot.ForegroundBright
                            : ColorSlot.ForegroundSecondary;
            TextStyleFlags flags = button.IsAccent || button.IsActive ? TextStyleFlags.Bold : TextStyleFlags.None;
            ctx.Batch.DrawTextRun(button.Label, curX, textY, new TextStyle(fgSlot, Flags: flags), ctx.Palette);
        }
    }

    private static void FillBox(PaintContext ctx, PaneRect r, RgbaColor bg, bool rounded)
    {
        if (rounded && ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(r.X, r.Y, r.Width, r.Height, CornerRadiusKind.Pill, bg);
        }
        else
        {
            ctx.Batch.AddRect(r, bg);
        }
    }

    private static int FindLastViewSegmentIndex(IReadOnlyList<ChromeButton> buttons)
    {
        int last = -1;
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i].Command is ViewCommand.SetViewMode)
            {
                last = i;
            }
        }

        return last;
    }

    private static string BuildCenterStatus(PaintContext ctx)
    {
        HoverState hover = ctx.Chrome.Hover;
        if (hover.HoveredImageId is not null)
        {
            if (!string.IsNullOrEmpty(hover.LinkUrl))
            {
                bool isExternalOrAnchor = IsExternalOrAnchorLink(hover.LinkUrl);
                if (hover.ImageLinkButtonId is not null)
                {
                    return isExternalOrAnchor
                        ? $"Open {hover.LinkUrl}"
                        : $"Open {hover.LinkUrl}  |  Ctrl+Click: new window";
                }

                return $"Click: View image  |  Ctrl+Click: Open {hover.LinkUrl}";
            }

            return "Click: View image";
        }

        if (!string.IsNullOrEmpty(hover.LinkUrl))
        {
            return IsExternalOrAnchorLink(hover.LinkUrl)
                ? $"Open {hover.LinkUrl}"
                : $"Open {hover.LinkUrl}  |  Ctrl+Click: new window";
        }

        if (!string.IsNullOrEmpty(ctx.Chrome.StatusMessage))
        {
            return ctx.Chrome.StatusMessage;
        }

        return string.Empty;
    }

    private static bool IsExternalOrAnchorLink(string url)
        => url.StartsWith('#')
            || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
