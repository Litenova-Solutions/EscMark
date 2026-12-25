using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class FindAndNavigationTests
{
    [Fact]
    public void DualPaneFindMatchCaseToggleAndNavigationWorkCorrectly()
    {
        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.SplitHorizontal, showFileTree: true);
        IWorkbench wb = session.Workbench;

        wb.Execute(new ViewCommand.Find());
        Assert.True(wb.FindBar.IsOpen);

        session.TypeText("computescrollbarthumb");
        int insensitivePreview = wb.FindBar.PreviewMatches.Matches.Count;
        int insensitiveEditor = wb.FindBar.EditorMatches.Matches.Count;
        Assert.True(insensitivePreview > 0);
        Assert.True(insensitiveEditor > 0);

        // Cycle forward and backward across matches.
        session.PressKey(KeyCode.Enter);
        session.PressKey(KeyCode.Enter, KeyModifiers.Shift);

        // Toggle MatchCase ON via clicking the CaseButton rect.
        PaneRect caseBtn = wb.FindBar.Layout.CaseButton;
        session.Click(caseBtn.X + (caseBtn.Width / 2), caseBtn.Y + (caseBtn.Height / 2));
        Assert.True(wb.FindBar.MatchCase);
        Assert.Empty(wb.FindBar.PreviewMatches.Matches);
        Assert.Empty(wb.FindBar.EditorMatches.Matches);

        // Toggle MatchCase OFF restores previous match counts.
        session.Click(caseBtn.X + (caseBtn.Width / 2), caseBtn.Y + (caseBtn.Height / 2));
        Assert.False(wb.FindBar.MatchCase);
        Assert.Equal(insensitivePreview, wb.FindBar.PreviewMatches.Matches.Count);

        session.PressKey(KeyCode.Escape);
        Assert.False(wb.FindBar.IsOpen);
    }

    [Fact]
    public void ViewModeSwitchingTableFormattingAndDialogsOperateCleanly()
    {
        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.Preview, showFileTree: false);
        IWorkbench wb = session.Workbench;

        // Switching from Preview -> Editor must materialize editor wrap rows.
        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.Editor });
        Assert.True(wb.Editor.WrapRows.Count >= 259);

        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitVertical });
        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal });
        Assert.Equal(ViewMode.SplitHorizontal, wb.Appearance.ViewMode);

        // Format tables command executes without throwing and preserves table count.
        wb.Execute(new DocumentCommand.FormatTables());
        Assert.Equal(2, wb.Document.MarkdownDocument.Tables.Count);

        // Modal dialogs open and close cleanly with Escape.
        wb.Execute(new DialogCommand.ShowAbout());
        Assert.IsType<ActiveOverlay.About>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);

        wb.Execute(new DialogCommand.ShowHelp());
        Assert.IsType<ActiveOverlay.Help>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);

        wb.Execute(new NavigationCommand.OpenLinks());
        Assert.IsType<ActiveOverlay.LinkPicker>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);
    }
}
