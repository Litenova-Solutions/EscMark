using EscMark.Diagrams.Layout;

namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateDocument
{
    public LayoutDirection Direction { get; set; } = LayoutDirection.TopDown;
    public List<StateNode> States { get; } = [];
    public Dictionary<string, StateNode> StateMap { get; } = new(StringComparer.Ordinal);
    public List<StateTransition> Transitions { get; } = [];
    public List<StateNote> Notes { get; } = [];
    public List<(string Id, string Title, int Depth, List<string> ChildIds)> Composites { get; } = [];
}
