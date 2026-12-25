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

    [Fact]
    public void SelectingHeadingInEditorScrollsPreviewToMakeItVisible()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.SplitHorizontal,
            showFileTree: false,
            widthPx: 1440,
            heightPx: 800);

        IWorkbench wb = session.Workbench;
        Assert.NotNull(wb.Editor.Buffer);

        const string headingText = "## Multi-Language Code Blocks & Copy Button Verification";
        int targetSourceLine = -1;
        for (int i = 0; i < wb.Editor.Buffer.LineCount; i++)
        {
            if (wb.Editor.Buffer.Lines[i].Contains(headingText, StringComparison.Ordinal))
            {
                targetSourceLine = i;
                break;
            }
        }

        Assert.True(targetSourceLine > 20, "Expected target heading in samples/kitchen-sink.md.");

        // Scroll Editor down so the target heading is visible in Editor, then click-drag across it.
        int edX = wb.Layout.EditorRect.X + wb.Layout.EditorTextStartOffsetPx;
        int edTopY = wb.Layout.EditorRect.Y + wb.Layout.DocumentHeaderHeightPx + wb.Layout.PanePaddingY;
        int cellH = wb.Layout.CellHeightPx;

        for (int step = 0; step < 30; step++)
        {
            (int visRow, _) = wb.Editor.ToVisualPosition(new TextPosition(targetSourceLine, 0));
            int screenY = edTopY + (visRow * cellH) - wb.Editor.ScrollOffsetPx;
            if (screenY >= edTopY + 40 && screenY <= wb.Layout.EditorRect.Bottom - 80)
            {
                break;
            }

            wb.Dispatch(new InputEvent.MouseWheel { X = edX + 40, Y = edTopY + 100, DeltaLines = -3f });
        }

        (int headingVisRow, _) = wb.Editor.ToVisualPosition(new TextPosition(targetSourceLine, 0));
        int clickY = edTopY + (headingVisRow * cellH) - wb.Editor.ScrollOffsetPx + 4;
        session.Drag(edX, clickY, edX + (20 * wb.Layout.CellWidthPx), clickY);

        // Locate the rendered heading in Preview and confirm it is strictly inside Preview's visible viewport.
        DocumentLayout layout = wb.Document.Layout;
        int previewLine = -1;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            if (layout.Lines[i].ExtractPlainText().Contains("Multi-Language Code Blocks", StringComparison.Ordinal))
            {
                previewLine = i;
                break;
            }
        }

        Assert.True(previewLine >= 0);
        int previewY = wb.Preview.LineMetrics.GetLineTopY(previewLine);
        int previewH = wb.Preview.LineMetrics.GetLineHeight(previewLine);
        int previewBodyH = wb.Layout.PreviewRect.Height - Math.Max(wb.Layout.PaneHeaderHeightPx, wb.Layout.DocumentHeaderHeightPx) - (wb.Layout.PanePaddingY * 2);
        int visibleTop = wb.Preview.ScrollOffsetPx;
        int visibleBottom = visibleTop + previewBodyH;

        Assert.True(
            previewY >= visibleTop && previewY + previewH <= visibleBottom,
            $"Expected Preview heading y=[{previewY}, {previewY + previewH}] inside visible viewport [{visibleTop}, {visibleBottom}].");
    }

    [Fact]
    public void SelectingTextInPreviewRevealsSourceLineInEditor()
    {
        using var session = new WorkbenchTestSession(
            RepoPaths.KitchenSinkPath,
            ViewMode.SplitHorizontal,
            showFileTree: false,
            widthPx: 1440,
            heightPx: 800);

        IWorkbench wb = session.Workbench;
        DocumentLayout layout = wb.Document.Layout;

        int previewLine = -1;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            if (layout.Lines[i].ExtractPlainText().Contains("Multi-Language Code Blocks", StringComparison.Ordinal))
            {
                previewLine = i;
                break;
            }
        }

        Assert.True(previewLine >= 0);

        // Scroll Preview down to the heading (leaving Editor misaligned if sync drifts), then double-click the heading.
        int pvX = wb.Layout.PreviewRect.X + 80;
        int pvTopY = wb.Layout.PreviewRect.Y + wb.Layout.DocumentHeaderHeightPx + wb.Layout.PanePaddingY;
        for (int step = 0; step < 50; step++)
        {
            int screenY = pvTopY + wb.Preview.LineMetrics.GetLineTopY(previewLine) - wb.Preview.ScrollOffsetPx;
            if (screenY >= pvTopY + 40 && screenY <= wb.Layout.PreviewRect.Bottom - 80)
            {
                break;
            }

            wb.Dispatch(new InputEvent.MouseWheel { X = pvX, Y = pvTopY + 100, DeltaLines = -3f });
        }

        int col = layout.Lines[previewLine].ExtractPlainText().IndexOf("Code", StringComparison.Ordinal);
        Assert.True(col >= 0);
        (int clickX, int clickY) = session.GetPreviewPixelPoint(previewLine, col + 1);
        session.Click(clickX, clickY, clickCount: 2);

        TextSelection? synced = wb.Editor.SyncedSelectionFromPreview;
        Assert.True(synced is { IsEmpty: false });

        (int visRow, _) = wb.Editor.ToVisualPosition(synced.Value.Start);
        int edY = visRow * wb.Layout.CellHeightPx;
        int edBodyH = wb.Layout.EditorRect.Height - wb.Layout.DocumentHeaderHeightPx - (wb.Layout.PanePaddingY * 2);
        Assert.True(
            edY >= wb.Editor.ScrollOffsetPx && edY + wb.Layout.CellHeightPx <= wb.Editor.ScrollOffsetPx + edBodyH,
            $"Expected synced Editor line y={edY} inside visible viewport [{wb.Editor.ScrollOffsetPx}, {wb.Editor.ScrollOffsetPx + edBodyH}].");
    }
}
