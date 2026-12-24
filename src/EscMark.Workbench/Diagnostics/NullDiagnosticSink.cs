using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Diagnostics;

/// <summary>
/// No-op <see cref="IDiagnosticSink"/> used when a caller does not supply a diagnostic listener.
/// </summary>
internal sealed class NullDiagnosticSink : IDiagnosticSink
{
    /// <summary>Shared singleton no-op diagnostic sink.</summary>
    public static NullDiagnosticSink Instance { get; } = new();

    /// <inheritdoc/>
    public void ReportWarning(string source, string message, Exception? exception = null)
    {
    }

    /// <inheritdoc/>
    public void ReportError(string source, string message, Exception? exception = null)
    {
    }
}
