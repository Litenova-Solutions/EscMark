namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Receives non-fatal warnings and errors from workbench services instead of swallowing exceptions silently.
/// </summary>
public interface IDiagnosticSink
{
    /// <summary>Records a non-fatal warning from <paramref name="source"/>.</summary>
    /// <param name="source">Logical component name reporting the warning.</param>
    /// <param name="message">Human-readable description of the condition.</param>
    /// <param name="exception">Optional exception associated with the warning.</param>
    void ReportWarning(string source, string message, Exception? exception = null);

    /// <summary>Records an error from <paramref name="source"/>.</summary>
    /// <param name="source">Logical component name reporting the error.</param>
    /// <param name="message">Human-readable description of the failure.</param>
    /// <param name="exception">Optional exception associated with the error.</param>
    void ReportError(string source, string message, Exception? exception = null);
}
