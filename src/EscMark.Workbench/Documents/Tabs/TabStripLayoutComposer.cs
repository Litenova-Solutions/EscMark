using EscMark.Workbench.Abstractions.Views.Document.Tabs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Documents.Tabs;

/// <summary>
/// Computes physical-pixel tab strip item rectangles, close button rectangles, and new-tab button placement.
/// </summary>
internal sealed class TabStripLayoutComposer
{
    private const int TabStripPaddingX = 6;
    private const int TabGapPx = 2;
    private const int TabPaddingY = 3;
    private const int MinTabWidthPx = 88;
    private const int MaxTabWidthPx = 220;

    /// <summary>Computes tab metadata and clickable rectangles inside <paramref name="headerHostRect"/>.</summary>
    public (IReadOnlyList<DocumentTabInfo> Tabs, PaneRect NewTabButtonBounds) Compose(
        IReadOnlyList<DocumentTabSession> sessions,
        int activeTabIndex,
        PaneRect headerHostRect,
        int cellW,
        int cellH)
    {
        ArgumentNullException.ThrowIfNull(sessions);

        if (sessions.Count == 0 || !headerHostRect.IsVisible)
        {
            return ([], PaneRect.Empty);
        }

        int safeCellW = Math.Max(6, cellW);
        int safeCellH = Math.Max(12, cellH);
        int tabH = Math.Max(20, headerHostRect.Height - (TabPaddingY * 2));
        int tabY = headerHostRect.Y + TabPaddingY;
        int newBtnSize = Math.Clamp(tabH, 20, Math.Max(24, safeCellH + 4));
        int closeSize = Math.Clamp(tabH - 6, 14, 20);

        int availableForTabs = Math.Max(
            MinTabWidthPx,
            headerHostRect.Width - (TabStripPaddingX * 2) - newBtnSize - 6);

        int[] widths = new int[sessions.Count];
        int totalWidth = 0;
        for (int i = 0; i < sessions.Count; i++)
        {
            string title = sessions[i].Title;
            int desired = Math.Clamp(
                (title.Length * safeCellW) + (safeCellW * 3) + closeSize + 14,
                MinTabWidthPx,
                MaxTabWidthPx);
            widths[i] = desired;
            totalWidth += desired;
            if (i > 0)
            {
                totalWidth += TabGapPx;
            }
        }

        if (totalWidth > availableForTabs)
        {
            int gapTotal = Math.Max(0, (sessions.Count - 1) * TabGapPx);
            int shrunkW = Math.Max(48, (availableForTabs - gapTotal) / sessions.Count);
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = Math.Min(widths[i], shrunkW);
            }
        }

        var infos = new DocumentTabInfo[sessions.Count];
        int x = headerHostRect.X + TabStripPaddingX;
        for (int i = 0; i < sessions.Count; i++)
        {
            DocumentTabSession session = sessions[i];
            int w = widths[i];
            PaneRect bounds = new(x, tabY, w, tabH);
            int closeX = Math.Max(bounds.X + 4, bounds.Right - closeSize - 6);
            int closeY = bounds.Y + ((bounds.Height - closeSize) / 2);
            PaneRect closeBounds = new(closeX, closeY, closeSize, closeSize);

            infos[i] = new DocumentTabInfo
            {
                Index = i,
                Title = session.Title,
                DisplayPath = session.DisplayFilePath,
                IsDirty = session.IsDirty,
                IsActive = i == activeTabIndex,
                IsUntitled = session.IsUntitled,
                Bounds = bounds,
                CloseButtonBounds = closeBounds,
            };

            x += w + TabGapPx;
        }

        int newBtnX = Math.Min(
            x + 4,
            Math.Max(headerHostRect.X + TabStripPaddingX, headerHostRect.Right - newBtnSize - TabStripPaddingX));
        PaneRect newTabBtn = new(newBtnX, tabY, newBtnSize, tabH);

        return (infos, newTabBtn);
    }
}
