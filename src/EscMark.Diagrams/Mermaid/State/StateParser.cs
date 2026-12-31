using System.Text.RegularExpressions;
using EscMark.Diagrams.Layout;

namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateParser
{
    private static readonly Regex TransitionRegex = new(@"^(\[\*\]|\S+)\s*-->\s*(\[\*\]|\S+)(?:\s*:\s*(.+))?$", RegexOptions.Compiled);
    private static readonly Regex AliasRegex = new(@"^state\s+""([^""]+)""\s+as\s+(\S+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CompositeRegex = new(@"^state\s+(?:""([^""]+)""\s+as\s+)?(\S+)\s*\{$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DescriptionRegex = new(@"^(\S+)\s*:\s*(.+)$", RegexOptions.Compiled);
    private static readonly Regex DirectionRegex = new(@"^direction\s+(TD|TB|BT|LR|RL)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly MermaidTextHelper _text;

    public StateParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public StateDocument Parse(IReadOnlyList<string> lines)
    {
        var doc = new StateDocument();
        var compositeStack = new Stack<(string Id, string Title, int Depth, List<string> ChildIds)>();
        var startCount = 0;
        var endCount = 0;

        for (var i = 1; i < lines.Count; i++)
        {
            var line = lines[i];

            var dirMatch = DirectionRegex.Match(line);
            if (dirMatch.Success)
            {
                doc.Direction = dirMatch.Groups[1].Value.ToUpperInvariant() switch
                {
                    "BT" => LayoutDirection.BottomUp,
                    "LR" => LayoutDirection.LeftRight,
                    "RL" => LayoutDirection.RightLeft,
                    _ => LayoutDirection.TopDown
                };
                continue;
            }

            if (string.Equals(line, "}", StringComparison.Ordinal))
            {
                if (compositeStack.Count > 0)
                {
                    doc.Composites.Add(compositeStack.Pop());
                }

                continue;
            }

            var compMatch = CompositeRegex.Match(line);
            if (compMatch.Success)
            {
                var id = compMatch.Groups[2].Value.Trim();
                var title = compMatch.Groups[1].Success ? _text.UnquoteLabel(compMatch.Groups[1].Value) : id;
                compositeStack.Push((id, title, compositeStack.Count, []));
                continue;
            }

            var aliasMatch = AliasRegex.Match(line);
            if (aliasMatch.Success)
            {
                var label = _text.UnquoteLabel(aliasMatch.Groups[1].Value);
                var id = aliasMatch.Groups[2].Value.Trim();
                var state = EnsureState(doc, id, compositeStack);
                state.Label = label;
                continue;
            }

            var transMatch = TransitionRegex.Match(line);
            if (transMatch.Success)
            {
                var fromRaw = transMatch.Groups[1].Value.Trim();
                var toRaw = transMatch.Groups[2].Value.Trim();
                var label = transMatch.Groups[3].Success ? _text.UnquoteLabel(transMatch.Groups[3].Value) : null;

                var fromState = string.Equals(fromRaw, "[*]", StringComparison.Ordinal)
                    ? CreatePseudoState(doc, isStart: true, ref startCount, ref endCount, compositeStack)
                    : EnsureState(doc, fromRaw, compositeStack);

                var toState = string.Equals(toRaw, "[*]", StringComparison.Ordinal)
                    ? CreatePseudoState(doc, isStart: false, ref startCount, ref endCount, compositeStack)
                    : EnsureState(doc, toRaw, compositeStack);

                doc.Transitions.Add(new StateTransition
                {
                    FromId = fromState.Id,
                    ToId = toState.Id,
                    Label = label
                });
                continue;
            }

            var descMatch = DescriptionRegex.Match(line);
            if (descMatch.Success && !line.StartsWith("note ", StringComparison.OrdinalIgnoreCase))
            {
                var id = descMatch.Groups[1].Value.Trim();
                var desc = _text.UnquoteLabel(descMatch.Groups[2].Value);
                var state = EnsureState(doc, id, compositeStack);
                state.Description = string.IsNullOrEmpty(state.Description)
                    ? desc
                    : $"{state.Description}\n{desc}";
            }
        }

        while (compositeStack.Count > 0)
        {
            doc.Composites.Add(compositeStack.Pop());
        }

        return doc;
    }

    private static StateNode CreatePseudoState(
        StateDocument doc,
        bool isStart,
        ref int startCount,
        ref int endCount,
        Stack<(string Id, string Title, int Depth, List<string> ChildIds)> compositeStack)
    {
        string id;
        if (isStart)
        {
            startCount++;
            id = startCount == 1 && compositeStack.Count == 0 ? "__start__" : $"__start_{startCount}_{compositeStack.Count}__";
        }
        else
        {
            endCount++;
            id = endCount == 1 && compositeStack.Count == 0 ? "__end__" : $"__end_{endCount}_{compositeStack.Count}__";
        }

        var node = new StateNode
        {
            Id = id,
            Label = string.Empty,
            IsStart = isStart,
            IsEnd = !isStart,
            ParentCompositeId = compositeStack.Count > 0 ? compositeStack.Peek().Id : null
        };
        doc.StateMap[id] = node;
        doc.States.Add(node);
        foreach (var comp in compositeStack)
        {
            comp.ChildIds.Add(id);
        }

        return node;
    }

    private static StateNode EnsureState(
        StateDocument doc,
        string id,
        Stack<(string Id, string Title, int Depth, List<string> ChildIds)> compositeStack)
    {
        if (!doc.StateMap.TryGetValue(id, out var state))
        {
            state = new StateNode
            {
                Id = id,
                Label = id,
                ParentCompositeId = compositeStack.Count > 0 ? compositeStack.Peek().Id : null
            };
            doc.StateMap[id] = state;
            doc.States.Add(state);
            foreach (var comp in compositeStack)
            {
                if (!comp.ChildIds.Contains(id))
                {
                    comp.ChildIds.Add(id);
                }
            }
        }

        return state;
    }
}
