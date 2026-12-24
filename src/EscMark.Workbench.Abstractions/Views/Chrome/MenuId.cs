namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Typed zero-based identifier for a top-level menu group in the menu bar.
/// </summary>
/// <param name="Value">Zero-based menu group index.</param>
public readonly record struct MenuId(int Value);
