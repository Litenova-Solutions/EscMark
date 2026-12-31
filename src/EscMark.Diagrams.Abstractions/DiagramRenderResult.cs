namespace EscMark.Diagrams.Abstractions;

/// <summary>
/// Closed union representing the outcome of rendering a diagram or display math expression.
/// </summary>
public abstract class DiagramRenderResult
{
    private DiagramRenderResult()
    {
    }

    /// <summary>
    /// Indicates that the input rendered successfully to a standalone SVG document.
    /// </summary>
    public sealed class Rendered : DiagramRenderResult
    {
        /// <summary>
        /// Gets the complete, well-formed SVG XML markup.
        /// </summary>
        public required string Svg { get; init; }

        /// <summary>
        /// Gets the intrinsic viewport width in pixels.
        /// </summary>
        public required int WidthPx { get; init; }

        /// <summary>
        /// Gets the intrinsic viewport height in pixels.
        /// </summary>
        public required int HeightPx { get; init; }

        /// <summary>
        /// Gets the normalized diagram type identifier (for example, <c>flowchart</c>, <c>sequence</c>, or <c>math</c>).
        /// </summary>
        public required string DiagramType { get; init; }
    }

    /// <summary>
    /// Indicates that the diagram type is recognized as syntax but not supported by this renderer.
    /// </summary>
    public sealed class Unsupported : DiagramRenderResult
    {
        /// <summary>
        /// Gets the unsupported diagram type header.
        /// </summary>
        public required string DiagramType { get; init; }

        /// <summary>
        /// Gets the human-readable reason why the diagram type was not rendered.
        /// </summary>
        public required string Reason { get; init; }
    }

    /// <summary>
    /// Indicates that the input could not be parsed as valid diagram or math syntax.
    /// </summary>
    public sealed class SyntaxError : DiagramRenderResult
    {
        /// <summary>
        /// Gets the diagnostic message describing the parse failure.
        /// </summary>
        public required string Message { get; init; }
    }
}
