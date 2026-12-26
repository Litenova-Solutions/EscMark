namespace EscMark.Html.Abstractions.Nodes;

/// <summary>
/// Represents a single parsed HTML element attribute with its entity-decoded value.
/// </summary>
/// <param name="Name">Attribute name in original casing.</param>
/// <param name="Value">Entity-decoded attribute value, or empty for boolean attributes.</param>
public readonly record struct HtmlAttribute(string Name, string Value);
