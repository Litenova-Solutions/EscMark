namespace EscMark.Linux.Typography;

/// <summary>
/// Precomputed glyph metrics for a single scaled heading face (levels 1 through 3).
/// </summary>
/// <param name="CellWidthPx">Horizontal character advance width in physical pixels.</param>
/// <param name="AscenderPx">Baseline offset from the top of the cell in physical pixels.</param>
/// <param name="LineHeightPx">Recommended line height in physical pixels.</param>
/// <param name="Scale">Scale factor applied relative to the base body pixel size.</param>
internal readonly record struct HeadingMetrics(int CellWidthPx, int AscenderPx, int LineHeightPx, float Scale);
