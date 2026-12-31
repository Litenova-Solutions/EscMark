using System.Text.RegularExpressions;

namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceParser
{
    private static readonly Regex ParticipantRegex = new(@"^(participant|actor)\s+(\S+)(?:\s+as\s+(.+))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MessageRegex = new(@"^(\S+?)\s*(-->>|->>|-->|->|--x|-x|--\)|-\))\s*([+-])?\s*(\S+?)\s*:\s*(.*)$", RegexOptions.Compiled);
    private static readonly Regex NoteRegex = new(@"^Note\s+(left of|right of|over)\s+([^:]+):\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FragmentStartRegex = new(@"^(loop|alt|opt|par|critical|break)\b(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FragmentDividerRegex = new(@"^(else|and)\b(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly MermaidTextHelper _text;

    public SequenceParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public SequenceDocument Parse(IReadOnlyList<string> lines)
    {
        var doc = new SequenceDocument();
        var fragmentStack = new Stack<SequenceFragment>();
        var activeStarts = new Dictionary<string, Stack<int>>(StringComparer.Ordinal);
        var row = 0;

        for (var i = 1; i < lines.Count; i++)
        {
            var line = lines[i];

            var partMatch = ParticipantRegex.Match(line);
            if (partMatch.Success)
            {
                var isActor = string.Equals(partMatch.Groups[1].Value, "actor", StringComparison.OrdinalIgnoreCase);
                var id = partMatch.Groups[2].Value.Trim();
                var label = partMatch.Groups[3].Success ? _text.UnquoteLabel(partMatch.Groups[3].Value) : id;
                var participant = EnsureParticipant(doc, id);
                participant.Label = label;
                participant.IsActor = isActor;
                continue;
            }

            if (line.StartsWith("activate ", StringComparison.OrdinalIgnoreCase))
            {
                var id = line["activate ".Length..].Trim();
                EnsureParticipant(doc, id);
                PushActivation(activeStarts, id, row);
                continue;
            }

            if (line.StartsWith("deactivate ", StringComparison.OrdinalIgnoreCase))
            {
                var id = line["deactivate ".Length..].Trim();
                PopActivation(doc, activeStarts, id, row);
                continue;
            }

            if (string.Equals(line, "end", StringComparison.OrdinalIgnoreCase))
            {
                if (fragmentStack.Count > 0)
                {
                    var finished = fragmentStack.Pop();
                    finished.EndRow = System.Math.Max(finished.StartRow, row - 1);
                    doc.Fragments.Add(finished);
                }

                continue;
            }

            var divMatch = FragmentDividerRegex.Match(line);
            if (divMatch.Success && fragmentStack.Count > 0)
            {
                fragmentStack.Peek().Dividers.Add((row, divMatch.Groups[1].Value.ToLowerInvariant(), divMatch.Groups[2].Value.Trim()));
                continue;
            }

            var fragMatch = FragmentStartRegex.Match(line);
            if (fragMatch.Success)
            {
                var frag = new SequenceFragment
                {
                    Keyword = fragMatch.Groups[1].Value.ToLowerInvariant(),
                    Label = fragMatch.Groups[2].Value.Trim(),
                    StartRow = row,
                    EndRow = row,
                    Depth = fragmentStack.Count
                };
                fragmentStack.Push(frag);
                continue;
            }

            var noteMatch = NoteRegex.Match(line);
            if (noteMatch.Success)
            {
                var placement = noteMatch.Groups[1].Value.ToLowerInvariant() switch
                {
                    "left of" => "left",
                    "right of" => "right",
                    _ => "over"
                };
                var targets = noteMatch.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (targets.Length > 0)
                {
                    var first = EnsureParticipant(doc, targets[0]).Id;
                    var second = targets.Length > 1 ? EnsureParticipant(doc, targets[1]).Id : first;
                    foreach (var frag in fragmentStack)
                    {
                        frag.ParticipantIds.Add(first);
                        frag.ParticipantIds.Add(second);
                    }

                    doc.Notes.Add(new SequenceNote
                    {
                        Placement = placement,
                        FirstParticipantId = first,
                        SecondParticipantId = second,
                        Lines = _text.SplitLabelLines(noteMatch.Groups[3].Value),
                        RowIndex = row
                    });
                    row++;
                }

                continue;
            }

            var msgMatch = MessageRegex.Match(line);
            if (msgMatch.Success)
            {
                var fromId = EnsureParticipant(doc, msgMatch.Groups[1].Value.Trim()).Id;
                var op = msgMatch.Groups[2].Value;
                var mod = msgMatch.Groups[3].Value;
                var toId = EnsureParticipant(doc, msgMatch.Groups[4].Value.Trim()).Id;
                var label = _text.UnquoteLabel(msgMatch.Groups[5].Value);

                var kind = op switch
                {
                    "-->>" => SequenceMessageKind.DottedArrow,
                    "->>" => SequenceMessageKind.SolidArrow,
                    "-->" => SequenceMessageKind.DottedLine,
                    "->" => SequenceMessageKind.SolidLine,
                    "--x" => SequenceMessageKind.DottedCross,
                    "-x" => SequenceMessageKind.SolidCross,
                    "--)" => SequenceMessageKind.DottedOpenArrow,
                    "-)" => SequenceMessageKind.SolidOpenArrow,
                    _ => SequenceMessageKind.SolidArrow
                };

                var activates = string.Equals(mod, "+", StringComparison.Ordinal);
                var deactivates = string.Equals(mod, "-", StringComparison.Ordinal);

                foreach (var frag in fragmentStack)
                {
                    frag.ParticipantIds.Add(fromId);
                    frag.ParticipantIds.Add(toId);
                }

                doc.Messages.Add(new SequenceMessage
                {
                    FromId = fromId,
                    ToId = toId,
                    Kind = kind,
                    Label = label,
                    RowIndex = row,
                    ActivatesTarget = activates,
                    DeactivatesSource = deactivates
                });

                if (activates)
                {
                    PushActivation(activeStarts, toId, row);
                }

                if (deactivates)
                {
                    PopActivation(doc, activeStarts, fromId, row);
                }

                row++;
            }
        }

        while (fragmentStack.Count > 0)
        {
            var unfinished = fragmentStack.Pop();
            unfinished.EndRow = System.Math.Max(unfinished.StartRow, row - 1);
            doc.Fragments.Add(unfinished);
        }

        foreach (var (pid, stack) in activeStarts)
        {
            while (stack.Count > 0)
            {
                doc.Activations.Add((pid, stack.Pop(), System.Math.Max(0, row - 1)));
            }
        }

        doc.TotalRows = row;
        return doc;
    }

    private static SequenceParticipant EnsureParticipant(SequenceDocument doc, string id)
    {
        if (!doc.ParticipantMap.TryGetValue(id, out var participant))
        {
            participant = new SequenceParticipant
            {
                Id = id,
                Label = id,
                Index = doc.Participants.Count
            };
            doc.ParticipantMap[id] = participant;
            doc.Participants.Add(participant);
        }

        return participant;
    }

    private static void PushActivation(Dictionary<string, Stack<int>> activeStarts, string id, int row)
    {
        if (!activeStarts.TryGetValue(id, out var stack))
        {
            stack = new Stack<int>();
            activeStarts[id] = stack;
        }

        stack.Push(row);
    }

    private static void PopActivation(SequenceDocument doc, Dictionary<string, Stack<int>> activeStarts, string id, int row)
    {
        if (activeStarts.TryGetValue(id, out var stack) && stack.Count > 0)
        {
            doc.Activations.Add((id, stack.Pop(), row));
        }
    }
}
