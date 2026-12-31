using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.StartPage;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Workspace.StartPage;

/// <summary>
/// Computes centered action button and recent file/folder list geometry for the Start Page.
/// </summary>
internal sealed class StartPageLayoutComposer
{
    private const int MaxDisplayedRecents = 8;

    /// <summary>Computes the <see cref="StartPageLayout"/> positioned inside the active preview pane bounds.</summary>
    public StartPageLayout Compose(
        WorkspaceLayout layout,
        bool hasWorkspace,
        IReadOnlyList<string> recentFiles,
        IReadOnlyList<string> recentFolders,
        int selectedEntryIndex = -1)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(recentFiles);
        ArgumentNullException.ThrowIfNull(recentFolders);

        PaneRect host = layout.PreviewRect.IsVisible ? layout.PreviewRect : layout.EditorRect;
        if (!host.IsVisible)
        {
            return StartPageLayout.Empty;
        }

        int cellH = Math.Max(14, layout.CellHeightPx);
        int cellW = Math.Max(8, layout.CellWidthPx);
        int padX = Math.Max(24, cellW * 4);
        int contentW = Math.Clamp(host.Width - (padX * 2), 260, 760);
        int contentX = host.X + ((host.Width - contentW) / 2);

        int headerReserve = Math.Max(88, cellH * 5);
        int startY = host.Y + Math.Max(32, Math.Min(headerReserve, (host.Height - 280) / 3));

        int btnH = Math.Max(34, cellH + 14);
        int btnGap = Math.Max(10, cellW);
        int btnW = Math.Max(140, (contentW - (btnGap * 2)) / 3);
        int btnY = startY + headerReserve;

        StartPageButton[] actions =
        [
            new StartPageButton
            {
                Action = StartPageAction.OpenFile,
                Label = "Open File...",
                Shortcut = "Ctrl+O",
                Bounds = new PaneRect(contentX, btnY, btnW, btnH),
            },
            new StartPageButton
            {
                Action = StartPageAction.OpenFolder,
                Label = "Open Folder...",
                Shortcut = "Ctrl+Shift+O",
                Bounds = new PaneRect(contentX + btnW + btnGap, btnY, btnW, btnH),
            },
            new StartPageButton
            {
                Action = StartPageAction.NewUntitled,
                Label = "New Document",
                Shortcut = "Ctrl+N",
                Bounds = new PaneRect(contentX + ((btnW + btnGap) * 2), btnY, contentW - ((btnW + btnGap) * 2), btnH),
            },
        ];

        int rowH = Math.Max(28, cellH + 10);
        int listTopY = btnY + btnH + Math.Max(32, cellH * 2);
        int colGap = Math.Max(20, cellW * 2);
        bool twoColumns = contentW >= 540;
        int colW = twoColumns ? (contentW - colGap) / 2 : contentW;

        List<StartPageEntry> fileEntries = BuildEntries(
            recentFiles,
            isFolder: false,
            contentX,
            listTopY,
            colW,
            rowH);

        int folderColX = twoColumns ? contentX + colW + colGap : contentX;
        int folderColY = twoColumns ? listTopY : listTopY + (Math.Max(1, fileEntries.Count) * rowH) + Math.Max(28, cellH * 2);
        List<StartPageEntry> folderEntries = BuildEntries(
            recentFolders,
            isFolder: true,
            folderColX,
            folderColY,
            colW,
            rowH);

        return new StartPageLayout
        {
            HasWorkspace = hasWorkspace,
            Actions = actions,
            RecentFiles = fileEntries,
            RecentFolders = folderEntries,
            SelectedEntryIndex = selectedEntryIndex,
        };
    }

    /// <summary>Hit-tests primary Start Page action buttons at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static StartPageAction? HitTestAction(StartPageLayout layout, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < layout.Actions.Count; i++)
        {
            if (layout.Actions[i].Bounds.Contains(x, y))
            {
                return layout.Actions[i].Action;
            }
        }

        return null;
    }

    /// <summary>Hit-tests recent file and folder entries at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static StartPageEntry? HitTestEntry(StartPageLayout layout, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < layout.RecentFiles.Count; i++)
        {
            if (layout.RecentFiles[i].Bounds.Contains(x, y))
            {
                return layout.RecentFiles[i];
            }
        }

        for (int i = 0; i < layout.RecentFolders.Count; i++)
        {
            if (layout.RecentFolders[i].Bounds.Contains(x, y))
            {
                return layout.RecentFolders[i];
            }
        }

        return null;
    }

    private static List<StartPageEntry> BuildEntries(
        IReadOnlyList<string> paths,
        bool isFolder,
        int x,
        int startY,
        int width,
        int rowHeight)
    {
        int count = Math.Min(paths.Count, MaxDisplayedRecents);
        List<StartPageEntry> entries = new(count);
        for (int i = 0; i < count; i++)
        {
            string fullPath = paths[i];
            string displayName = Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(displayName))
            {
                displayName = fullPath;
            }

            string parent = Path.GetDirectoryName(fullPath) ?? string.Empty;
            entries.Add(new StartPageEntry
            {
                Path = fullPath,
                DisplayName = displayName,
                ParentDirectory = parent,
                IsFolder = isFolder,
                Bounds = new PaneRect(x, startY + (i * rowHeight), width, rowHeight),
            });
        }

        return entries;
    }
}
