namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Single source of truth for workbench numeric bounds, default ratios, timing constants, and clamping helpers.
/// </summary>
public static class WorkbenchMetrics
{
    /// <summary>Minimum allowed base font size in points.</summary>
    public const int MinFontSizePoints = 8;

    /// <summary>Maximum allowed base font size in points.</summary>
    public const int MaxFontSizePoints = 36;

    /// <summary>Default base font size in points.</summary>
    public const int DefaultFontSizePoints = 12;

    /// <summary>Default logical window width in pixels.</summary>
    public const int DefaultWindowWidth = 1360;

    /// <summary>Default logical window height in pixels.</summary>
    public const int DefaultWindowHeight = 860;

    /// <summary>Minimum allowed file tree pane width ratio.</summary>
    public const float MinTreeWidthRatio = 0.07f;

    /// <summary>Maximum allowed file tree pane width ratio.</summary>
    public const float MaxTreeWidthRatio = 0.48f;

    /// <summary>Default file tree pane width ratio.</summary>
    public const float DefaultTreeWidthRatio = 0.20f;

    /// <summary>Minimum allowed editor/preview split ratio.</summary>
    public const float MinSplitRatio = 0.20f;

    /// <summary>Maximum allowed editor/preview split ratio.</summary>
    public const float MaxSplitRatio = 0.80f;

    /// <summary>Default editor/preview split ratio.</summary>
    public const float DefaultSplitRatio = 0.50f;

    /// <summary>Minimum scrollbar thumb length in logical pixels.</summary>
    public const int MinScrollbarThumbPx = 28;

    /// <summary>Default maximum markdown file size in bytes (5 MiB).</summary>
    public const long DefaultMaxFileSizeBytes = 5L * 1024 * 1024;

    /// <summary>Duration in milliseconds that copy/format confirmation checkmarks remain visible.</summary>
    public const int CopyFeedbackDurationMs = 1600;

    /// <summary>Supported Preview reading column width percentages in ascending order.</summary>
    public static IReadOnlyList<int> PreviewWidthPresets { get; } = [50, 65, 80, 100];

    /// <summary>Computes the square icon size in pixels derived from the active cell height.</summary>
    /// <param name="cellHeightPx">Monospace cell height in pixels.</param>
    public static int ComputeIconSizePx(int cellHeightPx) => Math.Clamp(cellHeightPx - 4, 14, 22);

    /// <summary>Clamps a font size in points to the supported range.</summary>
    /// <param name="points">Requested font size in points.</param>
    public static int ClampFontSizePoints(int points) => Math.Clamp(points, MinFontSizePoints, MaxFontSizePoints);

    /// <summary>Clamps a file tree width ratio to the supported range.</summary>
    /// <param name="ratio">Requested tree width ratio.</param>
    public static float ClampTreeWidthRatio(float ratio) => Math.Clamp(ratio, MinTreeWidthRatio, MaxTreeWidthRatio);

    /// <summary>Clamps an editor/preview split ratio to the supported range.</summary>
    /// <param name="ratio">Requested split ratio.</param>
    public static float ClampSplitRatio(float ratio) => Math.Clamp(ratio, MinSplitRatio, MaxSplitRatio);
}
