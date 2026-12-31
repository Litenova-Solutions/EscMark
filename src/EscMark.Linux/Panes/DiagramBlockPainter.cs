using EscMark.Diagrams.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Linux.Imaging;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints rendered Mermaid diagrams and LaTeX display math blocks inside the preview pane with a bounded SVG cache and source toggle pill.
/// </summary>
internal sealed class DiagramBlockPainter
{
    private const int MaxRenderCacheEntries = 128;

    private readonly IDiagramRenderer _diagramRenderer;
    private readonly ImageTextureCache _textureCache;
    private readonly Dictionary<string, DiagramRenderResult> _renderCache = new(StringComparer.Ordinal);
    private readonly Queue<string> _renderCacheOrder = new();

    /// <summary>Creates a diagram block painter.</summary>
    /// <param name="diagramRenderer">Renderer converting Mermaid and display math source into standalone SVG documents.</param>
    /// <param name="textureCache">Asynchronous texture cache rasterizing inline SVG markup.</param>
    public DiagramBlockPainter(IDiagramRenderer diagramRenderer, ImageTextureCache textureCache)
    {
        ArgumentNullException.ThrowIfNull(diagramRenderer);
        ArgumentNullException.ThrowIfNull(textureCache);
        _diagramRenderer = diagramRenderer;
        _textureCache = textureCache;
    }

    /// <summary>Paints all visible diagram and display math blocks within <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Scrollable preview body rectangle.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect)
    {
        IReadOnlyList<DiagramRegion> diagrams = ctx.Document.Layout.Diagrams;
        if (diagrams.Count == 0)
        {
            return;
        }

        IPreviewPaneView preview = ctx.Preview;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int clipInset = Math.Max(1, ctx.Style.GetInnerClipInsetPx(cellW));
        var bodyClip = new PaneRect(bodyRect.X + clipInset, bodyRect.Y, Math.Max(1, bodyRect.Width - (clipInset * 2)), Math.Max(1, bodyRect.Height));
        int stroke = ctx.Style.GetBorderThicknessPx(cellW);
        RgbaColor borderColor = ctx.Style.GetFrameBorderColor(ctx.Palette);

        bool isDarkTheme = IsDarkPalette(ctx.Palette);
        int paletteHash = ComputePaletteHash(ctx.Palette);
        DiagramThemeColors themeColors = BuildThemeColors(ctx.Palette, isDarkTheme);

        int padY = ctx.Layout.PanePaddingY;
        int firstVisibleLine = Math.Max(0, preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY - cellH) - 1);
        int lastVisibleLine = preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY + bodyRect.Height + cellH) + 1;

        int lo = 0;
        int hi = diagrams.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (diagrams[mid].VisualLineIndex < firstVisibleLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        for (int i = lo; i < diagrams.Count; i++)
        {
            DiagramRegion diagram = diagrams[i];
            if (diagram.VisualLineIndex > lastVisibleLine)
            {
                break;
            }

            if (preview.IsLineHiddenByCollapsedDetails(diagram.VisualLineIndex))
            {
                continue;
            }

            if (preview.ComputeDiagramBounds(diagram) is not { } bounds)
            {
                continue;
            }

            PaneRect boxRect = bounds.BoxRect;
            if (boxRect.Bottom < bodyRect.Y - cellH)
            {
                continue;
            }

            if (boxRect.Y > bodyRect.Bottom + cellH)
            {
                break;
            }

            DiagramRenderResult renderResult = GetOrRenderDiagram(diagram, isDarkTheme, paletteHash, themeColors);
            bool hasRendered = renderResult is DiagramRenderResult.Rendered;
            bool isToggleHovered = ctx.Chrome.Hover.DiagramToggleId == diagram.Id;

            using (ClipScope.Enter(ctx, bodyClip))
            {
                if (renderResult is DiagramRenderResult.Rendered rendered && !bounds.ShowingSource)
                {
                    preview.ReportDiagramSize(diagram.Id, rendered.WidthPx, rendered.HeightPx);
                    PaintRenderedDiagram(ctx, diagram, bounds, rendered, isDarkTheme, paletteHash, borderColor, stroke, isToggleHovered);
                }
                else
                {
                    string? reason = renderResult switch
                    {
                        DiagramRenderResult.Unsupported unsupported => unsupported.Reason,
                        DiagramRenderResult.SyntaxError syntaxError => syntaxError.Message,
                        _ => null,
                    };
                    PaintSourceFallback(ctx, diagram, bounds, borderColor, stroke, reason, hasRendered, isToggleHovered);
                }
            }
        }
    }

    private DiagramRenderResult GetOrRenderDiagram(
        DiagramRegion diagram,
        bool isDarkTheme,
        int paletteHash,
        DiagramThemeColors themeColors)
    {
        DiagramKind kind = diagram.Kind == DiagramBlockKind.MathDisplay
            ? DiagramKind.MathDisplay
            : DiagramKind.Mermaid;
        string cacheKey = $"{kind}\0{(isDarkTheme ? 'D' : 'L')}\0{paletteHash}\0{diagram.RawSource}";
        if (_renderCache.TryGetValue(cacheKey, out DiagramRenderResult? cached))
        {
            return cached;
        }

        DiagramRenderResult rendered = _diagramRenderer.Render(kind, diagram.RawSource, themeColors);
        if (_renderCache.Count >= MaxRenderCacheEntries)
        {
            while (_renderCacheOrder.Count > 0 && _renderCache.Count >= MaxRenderCacheEntries)
            {
                string evicted = _renderCacheOrder.Dequeue();
                _renderCache.Remove(evicted);
            }
        }

        _renderCache[cacheKey] = rendered;
        _renderCacheOrder.Enqueue(cacheKey);
        return rendered;
    }

    private void PaintRenderedDiagram(
        PaintContext ctx,
        DiagramRegion diagram,
        DiagramVisualBounds bounds,
        DiagramRenderResult.Rendered rendered,
        bool isDarkTheme,
        int paletteHash,
        RgbaColor borderColor,
        int stroke,
        bool isToggleHovered)
    {
        PaneRect boxRect = bounds.BoxRect;
        PaneRect diagramRect = bounds.DiagramRect;

        ctx.Batch.Reset();
        RgbaColor fill = ctx.Palette[ColorSlot.Surface].WithAlpha(55);
        DrawCardFill(ctx, boxRect, fill);
        ctx.Flush();

        if (diagramRect.IsVisible)
        {
            string svgCacheKey = $"diagram\0{diagram.Kind}\0{(isDarkTheme ? 'D' : 'L')}\0{paletteHash}\0{diagramRect.Width}x{diagramRect.Height}\0{diagram.RawSource}";
            ImageTextureLookup lookup = _textureCache.GetOrRequestInlineSvgTexture(
                ctx.RenderTarget,
                svgCacheKey,
                rendered.Svg,
                diagramRect.Width,
                diagramRect.Height,
                isDarkTheme);
            if (lookup.Status == ImageTextureStatus.Ready && lookup.Texture != nint.Zero)
            {
                ctx.RenderTarget.DrawImage(lookup.Texture, lookup.Dimensions.WidthPx, lookup.Dimensions.HeightPx, diagramRect);
            }
            else
            {
                ctx.Batch.Reset();
                string statusText = lookup.Status == ImageTextureStatus.Loading ? "Rendering diagram..." : "Diagram unavailable";
                int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
                float textX = diagramRect.X + Math.Max(6f, (diagramRect.Width - (statusText.Length * smallCellW)) * 0.5f);
                float textY = diagramRect.Y + ((diagramRect.Height - ctx.CellHeightPx) * 0.5f);
                ctx.Batch.DrawSmallText(statusText, textX, textY, ctx.Palette[ColorSlot.ForegroundMuted]);
                ctx.Flush();
            }
        }

        ctx.Batch.Reset();
        DrawCardBorder(ctx, boxRect, borderColor, stroke);
        if (bounds.ToggleSourceButtonRect.IsVisible)
        {
            PaintTogglePill(ctx, bounds.ToggleSourceButtonRect, "Source", isToggleHovered);
        }

        ctx.Flush();
    }

    private static void PaintSourceFallback(
        PaintContext ctx,
        DiagramRegion diagram,
        DiagramVisualBounds bounds,
        RgbaColor borderColor,
        int stroke,
        string? reason,
        bool showDiagramToggle,
        bool isToggleHovered)
    {
        PaneRect boxRect = bounds.BoxRect;
        ctx.Batch.Reset();
        RgbaColor fill = ctx.Palette[ColorSlot.Surface].WithAlpha(95);
        DrawCardFillAndBorder(ctx, boxRect, fill, borderColor, stroke);

        int padX = Math.Max(8, ctx.CellWidthPx);
        int headerY = boxRect.Y + 4;
        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        int toggleReserve = showDiagramToggle && bounds.ToggleSourceButtonRect.IsVisible
            ? bounds.ToggleSourceButtonRect.Width + 12
            : 0;
        int maxHeaderPx = Math.Max(smallCellW * 6, boxRect.Width - (padX * 2) - toggleReserve);
        string headerLabel = string.IsNullOrWhiteSpace(reason)
            ? diagram.LanguageLabel
            : $"{diagram.LanguageLabel} ({reason})";
        ReadOnlySpan<char> truncatedHeader = TextTruncator.TruncateToWidth(headerLabel, maxHeaderPx, smallCellW);
        ctx.Batch.DrawSmallText(truncatedHeader, boxRect.X + padX, headerY, ctx.Palette[ColorSlot.ForegroundSecondary]);

        int contentTop = headerY + ctx.CellHeightPx + 4;
        int lineH = ctx.CellHeightPx;
        int maxWidth = Math.Max(1, boxRect.Right - padX - (boxRect.X + padX));
        ReadOnlySpan<StyledTextRow> rows = diagram.FallbackLines.Span;
        float y = contentTop;
        for (int r = 0; r < rows.Length; r++)
        {
            if (y + lineH > boxRect.Bottom - 2)
            {
                break;
            }

            float x = boxRect.X + padX;
            ReadOnlySpan<StyledSpan> spans = rows[r].Spans.Span;
            for (int s = 0; s < spans.Length; s++)
            {
                if (x >= boxRect.X + padX + maxWidth)
                {
                    break;
                }

                StyledSpan span = spans[s];
                x = ctx.Batch.DrawTextRun(span.TextSpan, x, y, span.Style, ctx.Palette);
            }

            y += lineH;
        }

        if (showDiagramToggle && bounds.ToggleSourceButtonRect.IsVisible)
        {
            PaintTogglePill(ctx, bounds.ToggleSourceButtonRect, "Diagram", isToggleHovered);
        }

        ctx.Flush();
    }

    private static void PaintTogglePill(PaintContext ctx, PaneRect rect, string label, bool isHovered)
    {
        RgbaColor backdrop = ctx.Palette[ColorSlot.Background].WithAlpha(220);
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, backdrop);
        }
        else
        {
            ctx.Batch.AddRect(rect, backdrop);
        }

        ctx.Style.DrawButtonChrome(ctx, rect, isHovered, isActive: false, isPrimary: false);

        RgbaColor fg = isHovered
            ? ctx.Palette[ColorSlot.ForegroundBright]
            : ctx.Palette[ColorSlot.ForegroundSecondary];
        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        int textWidth = label.Length * smallCellW;
        float textX = rect.X + Math.Max(4f, (rect.Width - textWidth) * 0.5f);
        float textY = rect.Y + ((rect.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawSmallText(label, textX, textY, fg);
    }

    private static void DrawCardFill(PaintContext ctx, PaneRect boxRect, RgbaColor fill)
    {
        if (ctx.Style.HasCardFrames)
        {
            ctx.Batch.AddRoundedRect(boxRect.X, boxRect.Y, boxRect.Width, boxRect.Height, CornerRadiusKind.Island, fill);
        }
        else
        {
            ctx.Batch.AddRect(boxRect, fill);
        }
    }

    private static void DrawCardBorder(PaintContext ctx, PaneRect boxRect, RgbaColor borderColor, int stroke)
    {
        if (ctx.Style.HasCardFrames)
        {
            ctx.Batch.AddRoundedBorder(boxRect.X, boxRect.Y, boxRect.Width, boxRect.Height, CornerRadiusKind.Island, borderColor);
        }
        else
        {
            ctx.Batch.AddRect(boxRect.X, boxRect.Y, boxRect.Width, stroke, borderColor);
            ctx.Batch.AddRect(boxRect.X, boxRect.Bottom - stroke, boxRect.Width, stroke, borderColor);
            ctx.Batch.AddRect(boxRect.X, boxRect.Y, stroke, boxRect.Height, borderColor);
            ctx.Batch.AddRect(boxRect.Right - stroke, boxRect.Y, stroke, boxRect.Height, borderColor);
        }
    }

    private static void DrawCardFillAndBorder(PaintContext ctx, PaneRect boxRect, RgbaColor fill, RgbaColor borderColor, int stroke)
    {
        DrawCardFill(ctx, boxRect, fill);
        DrawCardBorder(ctx, boxRect, borderColor, stroke);
    }

    private static bool IsDarkPalette(ColorPalette palette)
    {
        RgbaColor bg = palette[ColorSlot.Background];
        return ((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) < 128_000;
    }

    private static int ComputePaletteHash(ColorPalette palette)
    {
        HashCode hash = default;
        hash.Add(palette[ColorSlot.Background]);
        hash.Add(palette[ColorSlot.Surface]);
        hash.Add(palette[ColorSlot.Border]);
        hash.Add(palette[ColorSlot.ForegroundPrimary]);
        hash.Add(palette[ColorSlot.ForegroundSecondary]);
        hash.Add(palette[ColorSlot.AccentBlue]);
        hash.Add(palette[ColorSlot.AccentPurple]);
        hash.Add(palette[ColorSlot.AccentGreen]);
        hash.Add(palette[ColorSlot.AccentOrange]);
        hash.Add(palette[ColorSlot.AccentRed]);
        return hash.ToHashCode();
    }

    private static DiagramThemeColors BuildThemeColors(ColorPalette palette, bool isDark)
        => new()
        {
            Background = new DiagramColor(0, 0, 0, 0),
            Surface = ToDiagramColor(palette[ColorSlot.Surface]),
            Border = ToDiagramColor(palette[ColorSlot.Border]),
            TextPrimary = ToDiagramColor(palette[ColorSlot.ForegroundPrimary]),
            TextSecondary = ToDiagramColor(palette[ColorSlot.ForegroundSecondary]),
            AccentPrimary = ToDiagramColor(palette[ColorSlot.AccentBlue]),
            AccentSecondary = ToDiagramColor(palette[ColorSlot.AccentPurple]),
            AccentSuccess = ToDiagramColor(palette[ColorSlot.AccentGreen]),
            AccentWarning = ToDiagramColor(palette[ColorSlot.AccentOrange]),
            AccentDanger = ToDiagramColor(palette[ColorSlot.AccentRed]),
            IsDark = isDark,
        };

    private static DiagramColor ToDiagramColor(RgbaColor color)
        => new(color.Red, color.Green, color.Blue, color.Alpha);
}
