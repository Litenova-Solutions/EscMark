using EscMark.Markdown.Abstractions.Layout;
using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class TableCellSelectionTests
{
    [Fact]
    public void DragAcrossWrappedTableCellLinesStaysScopedToActiveCell()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.Preview,
            showFileTree: false,
            widthPx: 1100,
            heightPx: 1600);

        DocumentLayout layout = session.Workbench.Document.Layout;
        int line1 = FindWrappedNotesRowLine(layout);
        string text1 = layout.Lines[line1].ExtractPlainText();

        int colStart = text1.IndexOf("Proportional", StringComparison.Ordinal);
        int borderBefore = text1.LastIndexOf('│', colStart);
        int borderAfter = text1.IndexOf('│', colStart);
        int endCol2 = Math.Min(borderAfter - 2, borderBefore + 18);

        (int x1, int y1) = session.GetPreviewPixelPoint(line1, colStart);
        (int x2, int y2) = session.GetPreviewPixelPoint(line1 + 1, endCol2);

        // Forward drag across line 1 -> line 2 inside the Notes cell.
        session.Drag(x1, y1, x2, y2);

        ColumnRange? sel1 = session.Workbench.Preview.GetSelectionColumnsForLine(line1);
        ColumnRange? sel2 = session.Workbench.Preview.GetSelectionColumnsForLine(line1 + 1);
        Assert.True(sel1 is { IsEmpty: false });
        Assert.True(sel2 is { IsEmpty: false });
        Assert.InRange(sel1.Value.StartColumn, colStart, borderAfter - 1);
        Assert.True(sel1.Value.EndColumn < borderAfter, "Selection on first wrapped cell line must not bleed across the right divider.");
        Assert.True(sel2.Value.StartColumn > borderBefore && sel2.Value.EndColumn < borderAfter, "Selection on second wrapped cell line must stay strictly inside the Notes cell.");

        string copied = session.CopySelection();
        Assert.Contains("Proportional", copied, StringComparison.Ordinal);
        Assert.DoesNotContain("0.4 ms", copied, StringComparison.Ordinal);
        Assert.DoesNotContain("LayoutComposer", copied, StringComparison.Ordinal);
        Assert.DoesNotContain('│', copied);

        // Reverse (upward) drag line 2 -> line 1 inside the Notes cell.
        (int xMid1, _) = session.GetPreviewPixelPoint(line1, colStart + 13);
        session.Drag(x2, y2, xMid1, y1);
        string revCopied = session.CopySelection();
        Assert.DoesNotContain("0.4 ms", revCopied, StringComparison.Ordinal);
        Assert.DoesNotContain('│', revCopied);
        Assert.False(string.IsNullOrWhiteSpace(revCopied));
    }

    [Fact]
    public void TripleClickSelectsEntireWrappedCellAndCrossColumnDragStillWorks()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.Preview,
            showFileTree: false,
            widthPx: 1100,
            heightPx: 1600);

        DocumentLayout layout = session.Workbench.Document.Layout;
        int line1 = FindWrappedNotesRowLine(layout);
        string text1 = layout.Lines[line1].ExtractPlainText();

        int colStart = text1.IndexOf("Proportional", StringComparison.Ordinal);
        int colNextCell = text1.IndexOf("0.4 ms", StringComparison.Ordinal);
        Assert.True(colNextCell > colStart);

        (int x1, int y1) = session.GetPreviewPixelPoint(line1, colStart);

        // Triple-click selects all wrapped sub-rows of the Notes cell and nothing from adjacent columns.
        session.Click(x1, y1, clickCount: 3);
        string tripleCopied = session.CopySelection();
        Assert.Contains("Proportional", tripleCopied, StringComparison.Ordinal);
        Assert.Contains("weighting", tripleCopied, StringComparison.Ordinal);
        Assert.DoesNotContain("0.4 ms", tripleCopied, StringComparison.Ordinal);
        Assert.DoesNotContain("Ready", tripleCopied, StringComparison.Ordinal);

        // Dragging horizontally across columns still selects across cells.
        (int xLatency, _) = session.GetPreviewPixelPoint(line1, colNextCell + 4);
        session.Drag(x1, y1, xLatency, y1);
        string crossCell = session.CopySelection();
        Assert.Contains("Proportional", crossCell, StringComparison.Ordinal);
        Assert.Contains("0.4", crossCell, StringComparison.Ordinal);
    }

    [Fact]
    public void WrappedTableCellSelectionSyncsOnlyCellSourceRangeToEditor()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.SplitHorizontal,
            showFileTree: false,
            widthPx: 1920,
            heightPx: 1600);

        DocumentLayout layout = session.Workbench.Document.Layout;
        int line1 = FindWrappedNotesRowLine(layout);
        string text1 = layout.Lines[line1].ExtractPlainText();

        int colStart = text1.IndexOf("Proportional", StringComparison.Ordinal);
        int borderBefore = text1.LastIndexOf('│', colStart);
        int borderAfter = text1.IndexOf('│', colStart);
        int endCol2 = Math.Min(borderAfter - 2, borderBefore + 14);

        (int x1, int y1) = session.GetPreviewPixelPoint(line1, colStart);
        (int x2, int y2) = session.GetPreviewPixelPoint(line1 + 1, endCol2);
        session.Drag(x1, y1, x2, y2);

        TextSelection? synced = session.Workbench.Editor.SyncedSelectionFromPreview;
        Assert.True(synced is { IsEmpty: false });
        Assert.NotNull(session.Workbench.Editor.Buffer);

        string sourceLine = session.Workbench.Editor.Buffer.Lines[synced.Value.Start.Line];
        string slice = sourceLine[synced.Value.Start.Column..synced.Value.End.Column];
        Assert.Contains("Proportional", slice, StringComparison.Ordinal);
        Assert.DoesNotContain("0.4 ms", slice, StringComparison.Ordinal);
    }

    [Fact]
    public void MultiRowMultiCellTableSelectionExcludesBordersAndSeparatesCellsWithTabs()
    {
        using var workspace = new TempWorkspaceFixture();
        string docPath = workspace.WriteFile(
            "table-select.md",
            "| ColA | ColB | ColC |\n| :--- | :---: | ---: |\n| alpha | beta | gamma |\n| delta | epsilon | zeta |\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.Preview, showFileTree: false, widthPx: 1100, heightPx: 800);
        DocumentLayout layout = session.Workbench.Document.Layout;

        int rowAlpha = -1;
        int rowDelta = -1;
        int borderLine = -1;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            string plain = layout.Lines[i].ExtractPlainText();
            if (plain.Contains("alpha", StringComparison.Ordinal)) rowAlpha = i;
            if (plain.Contains("delta", StringComparison.Ordinal)) rowDelta = i;
            if (rowAlpha >= 0 && rowDelta < 0 && plain.Contains('┼')) borderLine = i;
        }

        Assert.True(rowAlpha >= 0 && rowDelta > rowAlpha && borderLine > rowAlpha);

        int colA = layout.Lines[rowAlpha].ExtractPlainText().IndexOf("alpha", StringComparison.Ordinal);
        int colEnd = layout.Lines[rowDelta].ExtractPlainText().IndexOf("zeta", StringComparison.Ordinal) + 4;
        (int x1, int y1) = session.GetPreviewPixelPoint(rowAlpha, colA);
        (int x2, int y2) = session.GetPreviewPixelPoint(rowDelta, colEnd);
        session.Drag(x1, y1, x2, y2);

        // Decorative border-only row between table rows must not produce any selection range.
        Assert.Null(session.Workbench.Preview.GetSelectionColumnsForLine(borderLine));

        string copied = session.CopySelection();
        Assert.DoesNotContain('│', copied);
        Assert.DoesNotContain('─', copied);
        Assert.DoesNotContain('├', copied);
        Assert.DoesNotContain('┼', copied);
        Assert.DoesNotContain('┤', copied);
        Assert.DoesNotContain('┌', copied);
        Assert.DoesNotContain('└', copied);
        Assert.Equal("alpha\tbeta\tgamma\ndelta\tepsilon\tzeta", copied);
    }

    [Fact]
    public void PreviewSelectionExcludesBlockquoteBarsHorizontalRulesAndListBullets()
    {
        using var workspace = new TempWorkspaceFixture();
        string docPath = workspace.WriteFile(
            "chrome-select.md",
            "> Quoted line one\n\n---\n\n- Bullet item\n- [x] Checked task\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.Preview, showFileTree: false, widthPx: 1100, heightPx: 800);
        DocumentLayout layout = session.Workbench.Document.Layout;

        int firstLine = -1;
        int hrLine = -1;
        int lastLine = -1;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            string plain = layout.Lines[i].ExtractPlainText();
            if (plain.Contains("Quoted line one", StringComparison.Ordinal)) firstLine = i;
            if (plain.Contains('─') && !plain.Contains('│')) hrLine = i;
            if (plain.Contains("Checked task", StringComparison.Ordinal)) lastLine = i;
        }

        Assert.True(firstLine >= 0 && hrLine > firstLine && lastLine > hrLine);

        (int x1, int y1) = session.GetPreviewPixelPoint(firstLine, 0);
        (int x2, int y2) = session.GetPreviewPixelPoint(lastLine, layout.Lines[lastLine].ExtractPlainText().Length);
        session.Drag(x1, y1, x2, y2);

        // Horizontal rule line has only non-selectable spans so it must not highlight at all.
        Assert.Null(session.Workbench.Preview.GetSelectionColumnsForLine(hrLine));

        string copied = session.CopySelection();
        Assert.Contains("Quoted line one", copied, StringComparison.Ordinal);
        Assert.Contains("Bullet item", copied, StringComparison.Ordinal);
        Assert.Contains("Checked task", copied, StringComparison.Ordinal);
        Assert.DoesNotContain('▎', copied);
        Assert.DoesNotContain('─', copied);
        Assert.DoesNotContain('•', copied);
        Assert.DoesNotContain("[✓]", copied, StringComparison.Ordinal);
    }

    private static int FindWrappedNotesRowLine(DocumentLayout layout)
    {
        for (int i = 0; i + 1 < layout.Lines.Count; i++)
        {
            string t1 = layout.Lines[i].ExtractPlainText();
            string t2 = layout.Lines[i + 1].ExtractPlainText();
            if (t1.Contains("Proportional", StringComparison.Ordinal)
                && t1.Contains("0.4 ms", StringComparison.Ordinal)
                && t2.Contains('│'))
            {
                return i;
            }
        }

        throw new InvalidOperationException("Expected wrapped table row containing 'Proportional' and '0.4 ms' in kitchen-sink.md.");
    }
}
