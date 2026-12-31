namespace EscMark.Workbench.Abstractions.Input;

/// <summary>
/// Supported output formats for exporting the active Markdown document.
/// </summary>
public enum ExportFormat : byte
{
    /// <summary>Standalone styled HTML document.</summary>
    Html = 0,

    /// <summary>Printable PDF document.</summary>
    Pdf = 1,
}
