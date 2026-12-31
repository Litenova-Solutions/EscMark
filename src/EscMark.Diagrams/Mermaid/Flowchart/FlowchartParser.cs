using System.Text.RegularExpressions;
using EscMark.Diagrams.Layout;

namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartParser
{
    private static readonly Regex DirectionRegex = new(@"^(?:flowchart|graph)\s+(TD|TB|BT|LR|RL)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SubgraphRegex = new(@"^subgraph\s+([^\s\[]+)(?:\s*\[(.+)\])?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ClassDefRegex = new(@"^classDef\s+(\S+)\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ClassAssignRegex = new(@"^class\s+([^\s]+)\s+(\S+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex StyleRegex = new(@"^style\s+(\S+)\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly MermaidTextHelper _text;

    public FlowchartParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public FlowchartDocument Parse(IReadOnlyList<string> lines)
    {
        var direction = LayoutDirection.TopDown;
        var dirMatch = DirectionRegex.Match(lines[0]);
        if (dirMatch.Success)
        {
            direction = dirMatch.Groups[1].Value.ToUpperInvariant() switch
            {
                "BT" => LayoutDirection.BottomUp,
                "LR" => LayoutDirection.LeftRight,
                "RL" => LayoutDirection.RightLeft,
                _ => LayoutDirection.TopDown
            };
        }

        var doc = new FlowchartDocument { Direction = direction };
        var subgraphStack = new Stack<FlowchartSubgraph>();
        var subgraphCounter = 0;

        for (var i = 1; i < lines.Count; i++)
        {
            var statements = SplitStatements(lines[i]);
            foreach (var stmt in statements)
            {
                ParseStatement(stmt, doc, subgraphStack, ref subgraphCounter);
            }
        }

        return doc;
    }

    private void ParseStatement(
        string line,
        FlowchartDocument doc,
        Stack<FlowchartSubgraph> subgraphStack,
        ref int subgraphCounter)
    {
        if (line.Length == 0 || line.StartsWith("direction ", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (string.Equals(line, "end", StringComparison.OrdinalIgnoreCase))
        {
            if (subgraphStack.Count > 0)
            {
                subgraphStack.Pop();
            }

            return;
        }

        var classDefMatch = ClassDefRegex.Match(line);
        if (classDefMatch.Success)
        {
            doc.ClassDefs[classDefMatch.Groups[1].Value] = FlowchartStyleDef.Parse(classDefMatch.Groups[2].Value);
            return;
        }

        var classAssignMatch = ClassAssignRegex.Match(line);
        if (classAssignMatch.Success)
        {
            var targets = classAssignMatch.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var className = classAssignMatch.Groups[2].Value;
            foreach (var target in targets)
            {
                var node = EnsureNode(doc, target, subgraphStack);
                node.ClassName = className;
            }

            return;
        }

        var styleMatch = StyleRegex.Match(line);
        if (styleMatch.Success)
        {
            var node = EnsureNode(doc, styleMatch.Groups[1].Value, subgraphStack);
            node.InlineStyle = FlowchartStyleDef.Parse(styleMatch.Groups[2].Value);
            return;
        }

        if (line.StartsWith("subgraph ", StringComparison.OrdinalIgnoreCase))
        {
            var sgMatch = SubgraphRegex.Match(line);
            string sgId;
            string sgTitle;
            if (sgMatch.Success)
            {
                sgId = sgMatch.Groups[1].Value.Trim();
                sgTitle = sgMatch.Groups[2].Success
                    ? _text.UnquoteLabel(sgMatch.Groups[2].Value)
                    : _text.UnquoteLabel(sgId);
            }
            else
            {
                var rest = line["subgraph ".Length..].Trim();
                subgraphCounter++;
                sgId = $"sg_{subgraphCounter}";
                sgTitle = _text.UnquoteLabel(rest);
            }

            var sg = new FlowchartSubgraph
            {
                Id = sgId,
                Title = sgTitle,
                ParentId = subgraphStack.Count > 0 ? subgraphStack.Peek().Id : null,
                Depth = subgraphStack.Count
            };
            doc.Subgraphs.Add(sg);
            subgraphStack.Push(sg);
            return;
        }

        if (line.StartsWith("linkStyle ", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("click ", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ParseEdgeOrNodeChain(line, doc, subgraphStack);
    }

    private void ParseEdgeOrNodeChain(string line, FlowchartDocument doc, Stack<FlowchartSubgraph> subgraphStack)
    {
        var segments = new List<(string NodePart, FlowchartEdgeKind? EdgeAfter, string? LabelAfter)>();
        var cursor = 0;

        while (cursor < line.Length)
        {
            var edgeHit = FindNextEdgeOperator(line, cursor);
            if (edgeHit.Index < 0)
            {
                var trailing = line[cursor..].Trim();
                if (trailing.Length > 0)
                {
                    segments.Add((trailing, null, null));
                }

                break;
            }

            var nodePart = line[cursor..edgeHit.Index].Trim();
            if (nodePart.Length > 0)
            {
                segments.Add((nodePart, edgeHit.Kind, edgeHit.Label));
            }

            cursor = edgeHit.NextIndex;
        }

        if (segments.Count == 0)
        {
            return;
        }

        var groupIds = new List<List<string>>(segments.Count);
        foreach (var segment in segments)
        {
            var ids = new List<string>();
            var nodeTokens = SplitByAmpersand(segment.NodePart);
            foreach (var token in nodeTokens)
            {
                var parsed = ParseNodeToken(token, doc, subgraphStack);
                if (parsed is not null)
                {
                    ids.Add(parsed.Id);
                }
            }

            groupIds.Add(ids);
        }

        for (var i = 0; i < segments.Count - 1; i++)
        {
            var edgeKind = segments[i].EdgeAfter;
            if (!edgeKind.HasValue)
            {
                continue;
            }

            var labelAfter = segments[i].LabelAfter;
            var labelLines = !string.IsNullOrWhiteSpace(labelAfter)
                ? _text.SplitLabelLines(labelAfter)
                : null;

            foreach (var fromId in groupIds[i])
            {
                foreach (var toId in groupIds[i + 1])
                {
                    doc.Edges.Add(new FlowchartEdge
                    {
                        FromId = fromId,
                        ToId = toId,
                        Kind = edgeKind.Value,
                        LabelLines = labelLines
                    });
                }
            }
        }
    }

    private FlowchartNode? ParseNodeToken(string raw, FlowchartDocument doc, Stack<FlowchartSubgraph> subgraphStack)
    {
        var token = raw.Trim();
        if (token.Length == 0)
        {
            return null;
        }

        string? classSuffix = null;
        var tripleColon = token.IndexOf(":::", StringComparison.Ordinal);
        if (tripleColon > 0 && !IsInsideBrackets(token, tripleColon))
        {
            classSuffix = token[(tripleColon + 3)..].Trim();
            token = token[..tripleColon].Trim();
        }

        var (id, shape, label) = ExtractNodeIdAndShape(token);
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        var node = EnsureNode(doc, id, subgraphStack);
        if (label is not null)
        {
            node.Lines = _text.SplitLabelLines(label);
            node.Shape = shape;
        }

        if (!string.IsNullOrEmpty(classSuffix))
        {
            node.ClassName = classSuffix;
        }

        return node;
    }

    private static FlowchartNode EnsureNode(FlowchartDocument doc, string id, Stack<FlowchartSubgraph> subgraphStack)
    {
        if (!doc.NodeMap.TryGetValue(id, out var node))
        {
            node = new FlowchartNode
            {
                Id = id,
                Lines = [id],
                SubgraphId = subgraphStack.Count > 0 ? subgraphStack.Peek().Id : null
            };
            doc.NodeMap[id] = node;
            doc.Nodes.Add(node);
            if (subgraphStack.Count > 0)
            {
                foreach (var sg in subgraphStack)
                {
                    if (!sg.NodeIds.Contains(id))
                    {
                        sg.NodeIds.Add(id);
                    }
                }
            }
        }
        else if (node.SubgraphId is null && subgraphStack.Count > 0)
        {
            node.SubgraphId = subgraphStack.Peek().Id;
            foreach (var sg in subgraphStack)
            {
                if (!sg.NodeIds.Contains(id))
                {
                    sg.NodeIds.Add(id);
                }
            }
        }

        return node;
    }

    private static (string Id, FlowchartShape Shape, string? Label) ExtractNodeIdAndShape(string token)
    {
        var openIdx = token.IndexOfAny(['[', '(', '{']);
        if (openIdx <= 0)
        {
            return (token.Trim(), FlowchartShape.Rectangle, null);
        }

        var id = token[..openIdx].Trim();
        var rest = token[openIdx..].Trim();

        if (rest.StartsWith("([", StringComparison.Ordinal) && rest.EndsWith("])", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Stadium, rest[2..^2]);
        }

        if (rest.StartsWith("[[", StringComparison.Ordinal) && rest.EndsWith("]]", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Subroutine, rest[2..^2]);
        }

        if (rest.StartsWith("[(", StringComparison.Ordinal) && rest.EndsWith(")]", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Cylinder, rest[2..^2]);
        }

        if (rest.StartsWith("((", StringComparison.Ordinal) && rest.EndsWith("))", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Circle, rest[2..^2]);
        }

        if (rest.StartsWith("{{", StringComparison.Ordinal) && rest.EndsWith("}}", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Hexagon, rest[2..^2]);
        }

        if (rest.StartsWith("[/", StringComparison.Ordinal) && rest.EndsWith("/]", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.Parallelogram, rest[2..^2]);
        }

        if (rest.StartsWith("[\\", StringComparison.Ordinal) && rest.EndsWith("\\]", StringComparison.Ordinal) && rest.Length >= 4)
        {
            return (id, FlowchartShape.ParallelogramAlt, rest[2..^2]);
        }

        if (rest.StartsWith('[') && rest.EndsWith(']') && rest.Length >= 2)
        {
            return (id, FlowchartShape.Rectangle, rest[1..^1]);
        }

        if (rest.StartsWith('(') && rest.EndsWith(')') && rest.Length >= 2)
        {
            return (id, FlowchartShape.Rounded, rest[1..^1]);
        }

        if (rest.StartsWith('{') && rest.EndsWith('}') && rest.Length >= 2)
        {
            return (id, FlowchartShape.Diamond, rest[1..^1]);
        }

        return (id, FlowchartShape.Rectangle, null);
    }

    private static (int Index, int NextIndex, FlowchartEdgeKind Kind, string? Label) FindNextEdgeOperator(string line, int start)
    {
        var bracketDepth = 0;
        var inQuote = false;

        for (var i = start; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"' && (i == 0 || line[i - 1] != '\\'))
            {
                inQuote = !inQuote;
                continue;
            }

            if (inQuote)
            {
                continue;
            }

            if (ch is '[' or '(' or '{')
            {
                bracketDepth++;
                continue;
            }

            if (ch is ']' or ')' or '}')
            {
                if (bracketDepth > 0)
                {
                    bracketDepth--;
                }

                continue;
            }

            if (bracketDepth > 0)
            {
                continue;
            }

            // Check labeled inline edge: -- label --> or -. label .-> or == label ==>
            if (i + 3 < line.Length && ch == '-' && line[i + 1] == '-' && line[i + 2] == ' ')
            {
                var closeIdx = line.IndexOf("-->", i + 3, StringComparison.Ordinal);
                if (closeIdx > i + 3)
                {
                    return (i, closeIdx + 3, FlowchartEdgeKind.SolidArrow, line[(i + 3)..closeIdx].Trim());
                }

                var closeLine = line.IndexOf("---", i + 3, StringComparison.Ordinal);
                if (closeLine > i + 3)
                {
                    return (i, closeLine + 3, FlowchartEdgeKind.SolidLine, line[(i + 3)..closeLine].Trim());
                }
            }

            if (TryMatchOperatorAt(line, i, out var opLen, out var kind))
            {
                var nextIdx = i + opLen;
                string? label = null;

                // Optional pipe label: -->|label|
                var pipeSearch = nextIdx;
                while (pipeSearch < line.Length && line[pipeSearch] == ' ')
                {
                    pipeSearch++;
                }

                if (pipeSearch < line.Length && line[pipeSearch] == '|')
                {
                    var closePipe = line.IndexOf('|', pipeSearch + 1);
                    if (closePipe > pipeSearch)
                    {
                        label = line[(pipeSearch + 1)..closePipe].Trim();
                        nextIdx = closePipe + 1;
                    }
                }

                return (i, nextIdx, kind, label);
            }
        }

        return (-1, -1, FlowchartEdgeKind.SolidArrow, null);
    }

    private static bool TryMatchOperatorAt(string line, int i, out int length, out FlowchartEdgeKind kind)
    {
        var remaining = line.AsSpan(i);

        if (remaining.StartsWith("<-->".AsSpan()))
        {
            length = 4;
            kind = FlowchartEdgeKind.BidirectionalArrow;
            return true;
        }

        if (remaining.StartsWith("-.->".AsSpan()))
        {
            length = 4;
            kind = FlowchartEdgeKind.DottedArrow;
            return true;
        }

        if (remaining.StartsWith("==>".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.ThickArrow;
            return true;
        }

        if (remaining.StartsWith("===".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.ThickLine;
            return true;
        }

        if (remaining.StartsWith("-->".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.SolidArrow;
            return true;
        }

        if (remaining.StartsWith("---".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.SolidLine;
            return true;
        }

        if (remaining.StartsWith("--o".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.CircleArrow;
            return true;
        }

        if (remaining.StartsWith("--x".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.CrossArrow;
            return true;
        }

        if (remaining.StartsWith("-.-".AsSpan()))
        {
            length = 3;
            kind = FlowchartEdgeKind.DottedLine;
            return true;
        }

        length = 0;
        kind = FlowchartEdgeKind.SolidArrow;
        return false;
    }

    private static List<string> SplitStatements(string line)
    {
        var result = new List<string>();
        var inQuote = false;
        var start = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"' && (i == 0 || line[i - 1] != '\\'))
            {
                inQuote = !inQuote;
            }
            else if (line[i] == ';' && !inQuote)
            {
                var part = line[start..i].Trim();
                if (part.Length > 0)
                {
                    result.Add(part);
                }

                start = i + 1;
            }
        }

        var tail = line[start..].Trim();
        if (tail.Length > 0)
        {
            result.Add(tail);
        }

        return result;
    }

    private static List<string> SplitByAmpersand(string text)
    {
        var result = new List<string>();
        var depth = 0;
        var inQuote = false;
        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '"' && (i == 0 || text[i - 1] != '\\'))
            {
                inQuote = !inQuote;
                continue;
            }

            if (inQuote)
            {
                continue;
            }

            if (ch is '[' or '(' or '{')
            {
                depth++;
            }
            else if (ch is ']' or ')' or '}' && depth > 0)
            {
                depth--;
            }
            else if (ch == '&' && depth == 0)
            {
                var part = text[start..i].Trim();
                if (part.Length > 0)
                {
                    result.Add(part);
                }

                start = i + 1;
            }
        }

        var tail = text[start..].Trim();
        if (tail.Length > 0)
        {
            result.Add(tail);
        }

        return result;
    }

    private static bool IsInsideBrackets(string text, int index)
    {
        var depth = 0;
        var inQuote = false;
        for (var i = 0; i < index; i++)
        {
            var ch = text[i];
            if (ch == '"' && (i == 0 || text[i - 1] != '\\'))
            {
                inQuote = !inQuote;
                continue;
            }

            if (inQuote)
            {
                continue;
            }

            if (ch is '[' or '(' or '{')
            {
                depth++;
            }
            else if (ch is ']' or ')' or '}' && depth > 0)
            {
                depth--;
            }
        }

        return depth > 0;
    }
}
