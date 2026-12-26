using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Tests.Fixtures;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class IncrementalHighlightTests
{
    private readonly IMarkdownDocumentFactory _factory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());

    [Fact]
    public void WithLineEditMatchesFullHighlightSpanForSpanAndPreservesSnapshotImmutability()
    {
        string source = File.ReadAllText(RepoPaths.KitchenSinkPath);
        IMarkdownDocument baseDoc = _factory.Create(source);
        DocumentHighlight baseHl = baseDoc.Highlight();
        string[] baseLines = baseDoc.SourceLines.ToArray();

        // Snapshot line 0 spans before edits to assert prior snapshot immutability.
        StyledSpan[] originalLine0 = baseHl.Lines[0].Spans.ToArray();

        int csLine = Array.FindIndex(baseLines, static l => l.Contains("computeScrollbarThumb", StringComparison.Ordinal));
        int fenceLine = Array.FindIndex(baseLines, static l => l.StartsWith("```", StringComparison.Ordinal));
        int tableLine = Array.FindIndex(baseLines, static l => l.StartsWith("| ", StringComparison.Ordinal));
        Assert.True(csLine > 0 && fenceLine > 0 && tableLine > 0);

        (string Label, int LineIndex, string Replacement)[] singleLineEdits =
        [
            ("heading line 0", 0, "# Edited Heading **bold**"),
            ("inside csharp fence", csLine, "    int localVar = 123; // comment"),
            ("multiline comment opener inside fence", csLine, "    /* start multiline comment"),
            ("break fence opener", fenceLine, "not a fence anymore"),
            ("insert fence opener on prose line", 4, "```typescript"),
            ("edit table row", tableLine, "| Updated | Cell | Value |"),
            ("add pipe delimiter", 4, "| a | b |"),
            ("edit last line", baseLines.Length - 1, "Tail edit `inline` *em*"),
            ("clear line", 6, string.Empty),
        ];

        foreach ((string label, int idx, string replacement) in singleLineEdits)
        {
            string[] editedLines = (string[])baseLines.Clone();
            editedLines[idx] = replacement;
            string editedText = string.Join('\n', editedLines);

            DocumentHighlight incHl = baseDoc.WithLineEdit(editedLines, idx, 1, 1, mayAffectTables: true).Highlight();
            DocumentHighlight freshHl = _factory.Create(editedText).Highlight();
            AssertHighlightsEqual(label, freshHl, incHl);
        }

        // Verify line insertion (Enter) and line deletion (oldLineCount != newLineCount).
        List<string> insertedLines = [.. baseLines];
        insertedLines.Insert(csLine, "    string inserted = \"hello\";");
        AssertHighlightsEqual(
            "insert line in fence",
            _factory.Create(string.Join('\n', insertedLines)).Highlight(),
            baseDoc.WithLineEdit(insertedLines, csLine, 0, 1, mayAffectTables: true).Highlight());

        List<string> deletedLines = [.. baseLines];
        deletedLines.RemoveAt(fenceLine);
        AssertHighlightsEqual(
            "delete fence opener line",
            _factory.Create(string.Join('\n', deletedLines)).Highlight(),
            baseDoc.WithLineEdit(deletedLines, fenceLine, 1, 0, mayAffectTables: true).Highlight());

        // Original document snapshot must remain completely untouched after all derived WithLineEdit calls.
        StyledSpan[] afterLine0 = baseDoc.Highlight().Lines[0].Spans.ToArray();
        Assert.Equal(originalLine0.Length, afterLine0.Length);
        for (int s = 0; s < originalLine0.Length; s++)
        {
            Assert.Equal(originalLine0[s].Style, afterLine0[s].Style);
            Assert.Equal(originalLine0[s].Text, afterLine0[s].Text);
        }
    }

    private static void AssertHighlightsEqual(string label, DocumentHighlight expected, DocumentHighlight actual)
    {
        Assert.Equal(expected.Lines.Count, actual.Lines.Count);
        for (int line = 0; line < expected.Lines.Count; line++)
        {
            ReadOnlySpan<StyledSpan> expSpans = expected.Lines[line].Spans.Span;
            ReadOnlySpan<StyledSpan> actSpans = actual.Lines[line].Spans.Span;
            Assert.True(
                expSpans.Length == actSpans.Length,
                $"[{label}] L{line} span count mismatch: expected {expSpans.Length}, actual {actSpans.Length}.");
            for (int s = 0; s < expSpans.Length; s++)
            {
                Assert.True(
                    expSpans[s].Style == actSpans[s].Style && expSpans[s].Content.Span.SequenceEqual(actSpans[s].Content.Span),
                    $"[{label}] L{line} span {s} mismatch: expected '{expSpans[s].Text}' ({expSpans[s].Style.Foreground}), actual '{actSpans[s].Text}' ({actSpans[s].Style.Foreground}).");
            }
        }
    }
}
