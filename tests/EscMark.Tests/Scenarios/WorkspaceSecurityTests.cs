using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class WorkspaceSecurityTests
{
    [Fact]
    public void CreateFileRejectsPathTraversalOutsideWorkspaceRoot()
    {
        using var workspace = new TempWorkspaceFixture();
        workspace.WriteFile("index.md", "# Workspace\n");

        using var session = new WorkbenchTestSession(workspace.RootPath, ViewMode.SplitHorizontal, showFileTree: true);
        IWorkbench wb = session.Workbench;

        string traversalTarget = Path.GetFullPath(Path.Combine(workspace.RootPath, "..", "escmark-traversal-probe.md"));
        if (File.Exists(traversalTarget))
        {
            File.Delete(traversalTarget);
        }

        wb.Execute(new DocumentCommand.NewFile());
        session.TypeText("../escmark-traversal-probe.md");
        session.PressKey(KeyCode.Enter);

        Assert.False(File.Exists(traversalTarget), "Workspace path containment must reject parent-directory traversal.");

        // Creating a valid file inside the workspace succeeds.
        session.PressKey(KeyCode.Escape);
        wb.Execute(new DocumentCommand.NewFile());
        session.TypeText("nested/created.md");
        session.PressKey(KeyCode.Enter);

        Assert.True(File.Exists(Path.Combine(workspace.RootPath, "nested", "created.md")));
    }
}
