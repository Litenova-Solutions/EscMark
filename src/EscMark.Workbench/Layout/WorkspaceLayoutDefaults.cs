using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Layout;

/// <summary>
/// Layout spacing constants shared across workspace pane computation.
/// </summary>
internal static class WorkspaceLayoutDefaults
{
    /// <summary>Outer and inter-pane gap in <see cref="UiStyle.Islands"/> mode.</summary>
    public const int IslandGapPx = 8;

    /// <summary>Outer and inter-pane gap in <see cref="UiStyle.ClassicTui"/> mode.</summary>
    public const int ClassicGapPx = 4;

    /// <summary>Outer and inter-pane gap in <see cref="UiStyle.Shadcn"/> mode.</summary>
    public const int ShadcnGapPx = 10;

    /// <summary>Horizontal gap between the line-number gutter divider and editable or rendered text.</summary>
    public const int GutterTextGapPx = 12;

    /// <summary>Returns the outer and inter-pane spacing gap in physical pixels for <paramref name="style"/>.</summary>
    public static int GetOuterGapPx(UiStyle style) => style switch
    {
        UiStyle.Islands => IslandGapPx,
        UiStyle.ClassicTui => ClassicGapPx,
        UiStyle.Shadcn => ShadcnGapPx,
        _ => 0,
    };
}
