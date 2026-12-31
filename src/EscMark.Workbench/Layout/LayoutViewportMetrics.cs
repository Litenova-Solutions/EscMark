namespace EscMark.Workbench.Layout;

/// <summary>
/// Viewport dimensions and font cell metrics passed into <see cref="WorkspaceLayout"/>.
/// </summary>
internal sealed class LayoutViewportMetrics
{
    /// <summary>Viewport width in physical pixels.</summary>
    public required int WidthPx { get; init; }

    /// <summary>Viewport height in physical pixels.</summary>
    public required int HeightPx { get; init; }

    /// <summary>Display DPI scale factor reported by the host surface.</summary>
    public float DpiScale { get; init; } = 1.0f;

    /// <summary>Base monospace character cell width in physical pixels.</summary>
    public required int CellWidthPx { get; init; }

    /// <summary>Base monospace character cell height in physical pixels.</summary>
    public required int CellHeightPx { get; init; }

    /// <summary>Line-number gutter digit cell width in physical pixels.</summary>
    public required int GutterCellWidthPx { get; init; }

    /// <summary>Optional measured cell width for H1 headings.</summary>
    public int Heading1CellWidthPx { get; init; }

    /// <summary>Optional measured cell width for H2 headings.</summary>
    public int Heading2CellWidthPx { get; init; }

    /// <summary>Optional measured cell width for H3 headings.</summary>
    public int Heading3CellWidthPx { get; init; }
}
