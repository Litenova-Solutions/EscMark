namespace EscMark.Linux.Graphics;

/// <summary>
/// Pre-baked corner rounding radius presets stored in the glyph atlas.
/// </summary>
internal enum CornerRadiusKind : byte
{
    /// <summary>Smaller 5px radius used for pills, buttons, controls, and code block borders.</summary>
    Pill = 0,

    /// <summary>Larger 8px radius used for floating pane islands and modal/popup panels.</summary>
    Island = 1,
}
