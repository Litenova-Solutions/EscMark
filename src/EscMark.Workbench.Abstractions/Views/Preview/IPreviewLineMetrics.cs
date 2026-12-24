namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Read-only cached vertical line heights, cumulative Y offsets, and hit-testing for scaled Preview lines.
/// </summary>
public interface IPreviewLineMetrics
{
    /// <summary>Total height in physical pixels of all wrapped Preview lines (excluding padding).</summary>
    int TotalHeightPx { get; }

    /// <summary>Vertical pixel offset from the top of Preview content to <paramref name="lineIndex"/>.</summary>
    /// <param name="lineIndex">Zero-based visual line index.</param>
    int GetLineTopY(int lineIndex);

    /// <summary>Height in physical pixels of Preview visual line <paramref name="lineIndex"/>.</summary>
    /// <param name="lineIndex">Zero-based visual line index.</param>
    int GetLineHeight(int lineIndex);

    /// <summary>Character cell width in physical pixels for Preview visual line <paramref name="lineIndex"/>.</summary>
    /// <param name="lineIndex">Zero-based visual line index.</param>
    int GetLineCellWidth(int lineIndex);

    /// <summary>Finds the Preview visual line index containing content coordinate <paramref name="contentY"/>.</summary>
    /// <param name="contentY">Vertical offset within Preview content in physical pixels.</param>
    int FindLineAtY(int contentY);
}
