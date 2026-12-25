using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class EditingLifecycleTests
{
    [Fact]
    public void InsertTypingUndoRedoSaveAndReloadWorkEndToEnd()
    {
        using var workspace = new TempWorkspaceFixture();
        string docPath = workspace.WriteFile("notes.md", "# Original Heading\n\nBody paragraph.\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.SplitHorizontal, showFileTree: true);
        IWorkbench wb = session.Workbench;
        Assert.NotNull(wb.Editor.Buffer);
        Assert.False(wb.Document.IsDirty);

        // Enter Vim Insert mode, type text, verify same-frame syntax highlight update and dirty flag.
        session.PressKey(KeyCode.I);
        Assert.Equal(SessionMode.EditInsert, wb.Chrome.Mode);

        session.TypeText("Prefix ");
        Assert.True(wb.Document.IsDirty);
        Assert.StartsWith("Prefix # Original Heading", wb.Editor.Buffer.Lines[0], StringComparison.Ordinal);

        // Escape to Normal mode, Undo reverts text, Redo reapplies text.
        session.PressKey(KeyCode.Escape);
        Assert.Equal(SessionMode.EditNormal, wb.Chrome.Mode);

        wb.Execute(new DocumentCommand.Undo());
        Assert.Equal("# Original Heading", wb.Editor.Buffer.Lines[0]);

        wb.Execute(new DocumentCommand.Redo());
        Assert.StartsWith("Prefix # Original Heading", wb.Editor.Buffer.Lines[0], StringComparison.Ordinal);

        // Save persists edited text to disk and clears dirty state.
        wb.Execute(new DocumentCommand.Save());
        Assert.False(wb.Document.IsDirty);
        Assert.StartsWith("Prefix # Original Heading", File.ReadAllText(docPath), StringComparison.Ordinal);

        // External disk edit reloads cleanly when Reload command is executed.
        File.WriteAllText(docPath, "# External Update\n\nReloaded content.\n");
        wb.Execute(new DocumentCommand.Reload());
        Assert.Equal("# External Update", wb.Editor.Buffer.Lines[0]);
        Assert.False(wb.Document.IsDirty);
    }

    [Fact]
    public void UnsavedChangesGuardPromptsOnQuitAndAllowsDiscardOrCancel()
    {
        using var workspace = new TempWorkspaceFixture();
        string docPath = workspace.WriteFile("draft.md", "# Draft\n\nInitial text.\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.SplitHorizontal, showFileTree: false);
        IWorkbench wb = session.Workbench;

        session.PressKey(KeyCode.I);
        session.TypeText("Unsaved edit ");
        Assert.True(wb.Document.IsDirty);

        // RequestQuit(force: false) must open UnsavedChanges overlay instead of emitting Quit effect.
        wb.DrainEffects();
        wb.RequestQuit(force: false);
        Assert.IsType<ActiveOverlay.UnsavedChanges>(wb.Dialogs.Overlay);
        Assert.DoesNotContain(wb.DrainEffects(), static e => e is HostEffect.Quit);

        // Pressing Escape cancels quit and keeps the document open.
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);
        Assert.True(wb.Document.IsDirty);

        // RequestQuit(force: true) emits HostEffect.Quit immediately.
        wb.RequestQuit(force: true);
        Assert.Contains(wb.DrainEffects(), static e => e is HostEffect.Quit);
    }

    [Fact]
    public void TableFormatButtonHidesWhenAlignedAndFormattingDoesNotJumpScroll()
    {
        using var workspace = new TempWorkspaceFixture();
        string filler = string.Concat(Enumerable.Repeat("Filler paragraph line for scrolling far down.\n\n", 45));
        string docPath = workspace.WriteFile(
            "tables.md",
            "# Top Heading\n\n"
            + filler
            + "| Name | Value |\n| --- | ---: |\n| alpha | 1 |\n| very_long_name | 9999 |\n\n"
            + "Trailing paragraph.\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.SplitHorizontal, showFileTree: false, widthPx: 1440, heightPx: 700);
        IWorkbench wb = session.Workbench;

        // Cursor stays at top (line 0), while user scrolls editor down to the unaligned table.
        EscMark.Markdown.Abstractions.Tables.EditorTableRegion unalignedTable = Assert.Single(wb.Editor.Tables, static t => !t.IsCodeFence);
        Assert.True(unalignedTable.NeedsFormatting);

        int edX = wb.Layout.EditorRect.X + 40;
        int edY = wb.Layout.EditorRect.Y + 120;
        for (int i = 0; i < 40; i++)
        {
            wb.Dispatch(new InputEvent.MouseWheel { X = edX, Y = edY, DeltaLines = -3f });
        }

        int scrollBeforeFormat = wb.Editor.ScrollOffsetPx;
        Assert.True(scrollBeforeFormat > 600, $"Expected editor scrolled down to table, got {scrollBeforeFormat}px.");

        // Unaligned table must expose a clickable Format button pill.
        PaneRect? buttonRect = wb.Editor.ComputeTableFormatButtonRect(unalignedTable);
        Assert.True(buttonRect is { IsVisible: true }, "Expected visible Format button on unaligned table.");

        // Clicking the hovering Format pill aligns the table WITHOUT jumping scroll back to line 0.
        session.Click(buttonRect.Value.X + (buttonRect.Value.Width / 2), buttonRect.Value.Y + (buttonRect.Value.Height / 2));

        int scrollAfterFormat = wb.Editor.ScrollOffsetPx;
        Assert.True(Math.Abs(scrollAfterFormat - scrollBeforeFormat) <= 80, $"Formatting jumped scroll from {scrollBeforeFormat}px to {scrollAfterFormat}px.");
        Assert.Equal(0, wb.Editor.Cursor.Line);

        // Once aligned (after reloading fresh so temporary "Aligned" feedback is not active), the Format pill stays hidden.
        wb.Execute(new DocumentCommand.Save());
        using var reloaded = new WorkbenchTestSession(docPath, ViewMode.SplitHorizontal, showFileTree: false, widthPx: 1440, heightPx: 700);
        EscMark.Markdown.Abstractions.Tables.EditorTableRegion alignedTable = Assert.Single(reloaded.Workbench.Editor.Tables, static t => !t.IsCodeFence);
        Assert.False(alignedTable.NeedsFormatting);
        Assert.Null(reloaded.Workbench.Editor.ComputeTableFormatButtonRect(alignedTable));
    }

    [Fact]
    public void EditorCodeFencesAreUnwrappedScrollableBlocksWithoutFormatButton()
    {
        using var workspace = new TempWorkspaceFixture();
        string longCodeLine = "const veryLongIdentifierName = computeSomethingImportantWithManyParameters(firstArgument, secondArgument, thirdArgument, fourthArgument);";
        string docPath = workspace.WriteFile(
            "code.md",
            $"# Code Test\n\n```ts\n{longCodeLine}\n```\n");

        using var session = new WorkbenchTestSession(docPath, ViewMode.SplitHorizontal, showFileTree: false, widthPx: 1200, heightPx: 800);
        IWorkbench wb = session.Workbench;

        EscMark.Markdown.Abstractions.Tables.EditorTableRegion fence = Assert.Single(wb.Editor.Tables, static t => t.IsCodeFence);
        Assert.False(fence.NeedsFormatting);
        Assert.Null(wb.Editor.ComputeTableFormatButtonRect(fence));

        // The long line inside the fenced code block must remain a single unwrapped row (no soft wrapping).
        var codeLineRows = wb.Editor.WrapRows.Where(r => r.LogicalLine == 3 && !r.IsTableScrollbarRow).ToList();
        Assert.Single(codeLineRows);
        Assert.Equal(longCodeLine.Length, codeLineRows[0].Length);
        Assert.Equal(fence.Id, codeLineRows[0].TableId);

        // Bounds must expose a horizontal scrollbar and Shift+Wheel must scroll the fence horizontally.
        var bounds = wb.Editor.ComputeTableBounds(fence);
        Assert.NotNull(bounds);
        Assert.True(bounds.NeedsHorizontalScroll);
        Assert.Equal(0, wb.Editor.GetTableHorizontalScrollPx(fence.Id));

        int midX = bounds.ContentClipRect.X + (bounds.ContentClipRect.Width / 2);
        int midY = bounds.ContentClipRect.Y + (bounds.ContentClipRect.Height / 2);
        wb.Dispatch(new InputEvent.MouseWheel { X = midX, Y = midY, DeltaLines = -3f, Modifiers = KeyModifiers.Shift });
        Assert.True(wb.Editor.GetTableHorizontalScrollPx(fence.Id) > 0, "Expected horizontal scroll inside wide Editor code fence.");
    }
}
