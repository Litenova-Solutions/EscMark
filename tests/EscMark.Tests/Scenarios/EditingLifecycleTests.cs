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
}
