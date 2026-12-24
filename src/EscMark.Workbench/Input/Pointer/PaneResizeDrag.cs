using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>Drag strategy for resizing the file tree divider or editor/preview split divider.</summary>
internal sealed class PaneResizeDrag : IActiveDrag
{
    private readonly Workbench _workbench;
    private readonly bool _isTreeDivider;

    public PaneResizeDrag(Workbench workbench, bool isTreeDivider)
    {
        _workbench = workbench;
        _isTreeDivider = isTreeDivider;
    }

    public void OnMove(int x, int y)
    {
        int outerGap = _workbench.Appearance.Style switch
        {
            UiStyle.Islands => WorkspaceLayoutDefaults.IslandGapPx,
            UiStyle.ClassicTui => WorkspaceLayoutDefaults.ClassicGapPx,
            _ => 0,
        };
        if (_isTreeDivider)
        {
            int innerWidth = Math.Max(1, _workbench.Layout.ViewportWidthPx - (outerGap * 2));
            _workbench.Layout.SetTreeWidthRatio((x - outerGap) / (float)innerWidth);
        }
        else if (_workbench.Appearance.ViewMode == ViewMode.SplitHorizontal)
        {
            int contentStart = _workbench.Appearance.ShowFileTree ? _workbench.Layout.TreeSplitterRect.Right : outerGap;
            int contentWidth = Math.Max(1, _workbench.Layout.ViewportWidthPx - outerGap - contentStart);
            _workbench.Layout.SetSplitRatio((x - contentStart) / (float)contentWidth);
        }
        else if (_workbench.Appearance.ViewMode == ViewMode.SplitVertical)
        {
            int contentTop = _workbench.Layout.TopBarRect.Bottom + outerGap;
            int contentHeight = Math.Max(1, _workbench.Layout.StatusBarRect.Y - outerGap - contentTop);
            _workbench.Layout.SetSplitRatio((y - contentTop) / (float)contentHeight);
        }

        _workbench.RewrapAndRebuildLayout();
        _workbench.IsRepaintRequired = true;
    }

    public void OnUp(int x, int y) => _workbench.EmitPersistSettings();
}
