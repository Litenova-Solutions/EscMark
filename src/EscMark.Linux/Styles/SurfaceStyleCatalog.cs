using System.Collections.Frozen;
using EscMark.Linux.Abstractions;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Linux.Styles;

/// <summary>
/// Resolves a <see cref="UiStyle"/> value to its corresponding <see cref="ISurfaceStyle"/> strategy.
/// </summary>
internal static class SurfaceStyleCatalog
{
    private static readonly FrozenDictionary<UiStyle, ISurfaceStyle> Styles = new Dictionary<UiStyle, ISurfaceStyle>
    {
        [UiStyle.Flat] = FlatSurfaceStyle.Instance,
        [UiStyle.ClassicTui] = ClassicTuiSurfaceStyle.Instance,
        [UiStyle.Islands] = IslandsSurfaceStyle.Instance,
        [UiStyle.Shadcn] = ShadcnSurfaceStyle.Instance,
    }.ToFrozenDictionary();

    /// <summary>Returns the <see cref="ISurfaceStyle"/> strategy matching <paramref name="style"/>.</summary>
    /// <param name="style">Requested UI style.</param>
    public static ISurfaceStyle Get(UiStyle style)
        => Styles.TryGetValue(style, out ISurfaceStyle? strategy)
            ? strategy
            : FlatSurfaceStyle.Instance;
}
