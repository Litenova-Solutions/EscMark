namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// A single match span inside a rendered preview line or raw editor line.
/// </summary>
/// <param name="Line">Zero-based line index.</param>
/// <param name="StartColumn">Zero-based starting character column.</param>
/// <param name="Length">Match length in characters.</param>
public readonly record struct SearchMatch(int Line, int StartColumn, int Length);
