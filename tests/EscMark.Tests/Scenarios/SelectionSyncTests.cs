using EscMark.Markdown.Abstractions.Layout;
using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class SelectionSyncTests
{
    [Fact]
    public void DoubleClickingRepeatedShortWordInPreviewSyncsOnlyClickedOccurrence()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.SplitHorizontal,
            showFileTree: false,
            widthPx: 1600,
            heightPx: 1200);

        DocumentLayout layout = session.Workbench.Document.Layout;
        int targetLine = -1;
        int firstNativeCol = -1;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            string text = layout.Lines[i].ExtractPlainText();
            if (text.Contains("native here", StringComparison.Ordinal)
                || text.Contains("word native", StringComparison.Ordinal))
            {
                targetLine = i;
                firstNativeCol = text.IndexOf("native", StringComparison.Ordinal);
                break;
            }
        }

        Assert.True(targetLine >= 0 && firstNativeCol >= 0, "Expected repeated 'native' test paragraph in kitchen-sink.md.");

        (int x, int y) = session.GetPreviewPixelPoint(targetLine, firstNativeCol + 2);
        session.Click(x, y, clickCount: 2);

        Assert.Equal("native", session.CopySelection());

        TextSelection? synced = session.Workbench.Editor.SyncedSelectionFromPreview;
        Assert.True(synced is { IsEmpty: false });
        Assert.Equal(synced.Value.Start.Line, synced.Value.End.Line);
        Assert.NotNull(session.Workbench.Editor.Buffer);

        string edLine = session.Workbench.Editor.Buffer.Lines[synced.Value.Start.Line];
        string syncedWord = edLine[synced.Value.Start.Column..synced.Value.End.Column];
        Assert.Equal("native", syncedWord);
    }

    [Fact]
    public void AltDragInEditorCreatesRectangularBoxSelection()
    {
        using var workspace = new TempWorkspaceFixture();
        string docPath = workspace.WriteFile(
            "grid.md",
            "alpha_01 beta_01\nalpha_02 beta_02\nalpha_03 beta_03\n");

        using var session = new WorkbenchTestSession(
            docPath,
            ViewMode.Editor,
            showFileTree: false,
            widthPx: 1200,
            heightPx: 800);

        IWorkbench wb = session.Workbench;
        int editorOriginX = wb.Layout.EditorRect.X + wb.Layout.EditorTextStartOffsetPx;
        int editorOriginY = wb.Layout.EditorRect.Y + wb.Layout.DocumentHeaderHeightPx + wb.Layout.PanePaddingY;
        int cellW = wb.Layout.CellWidthPx;
        int cellH = wb.Layout.CellHeightPx;

        // Alt+Drag across columns 0..5 on lines 0..2 ("alpha" on all 3 lines).
        session.Drag(
            editorOriginX + (0 * cellW),
            editorOriginY + 4,
            editorOriginX + (5 * cellW),
            editorOriginY + (2 * cellH) + 4,
            KeyModifiers.Alt);

        Assert.True(wb.Editor.Selection is { IsEmpty: false, IsBox: true });
        string copied = session.CopySelection();
        Assert.Equal("alpha\nalpha\nalpha", copied);
    }
}
