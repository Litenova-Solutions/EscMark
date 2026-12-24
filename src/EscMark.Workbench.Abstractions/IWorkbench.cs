using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions;

/// <summary>
/// Aggregate root for an open EscMark workbench session, exposing command/input dispatch, effect draining, and read-only pane views.
/// </summary>
public interface IWorkbench : IDisposable
{
    /// <summary>Human-readable platform windowing backend name reported in the About dialog and copied summaries.</summary>
    string PlatformBackendName { get; set; }

    /// <summary>Whether the workbench state has changed and requires a repaint.</summary>
    bool IsRepaintRequired { get; set; }

    /// <summary>Whether a timed UI update (such as copy/format feedback or debounced reload) is pending.</summary>
    bool HasPendingTimer { get; }

    /// <summary>Dispatches a platform input event into the workbench.</summary>
    /// <param name="input">Input event translated by the host.</param>
    void Dispatch(InputEvent input);

    /// <summary>Advances pending timers, debounced reloads, and transient feedback states.</summary>
    void Tick();

    /// <summary>Executes a high-level semantic workbench command.</summary>
    /// <param name="command">Command to execute.</param>
    void Execute(WorkbenchCommand command);

    /// <summary>Requests closing the workbench session, prompting on unsaved changes unless <paramref name="force"/> is <see langword="true"/>.</summary>
    /// <param name="force">Whether to bypass unsaved-changes confirmation.</param>
    void RequestQuit(bool force);

    /// <summary>Drains all pending host side effects emitted since the last call.</summary>
    IReadOnlyList<HostEffect> DrainEffects();

    /// <summary>Read-only view of the workspace directory tree and selection.</summary>
    IWorkspaceView Workspace { get; }

    /// <summary>Read-only view of the currently open document and its rendered layout.</summary>
    IOpenDocumentView Document { get; }

    /// <summary>Read-only view of the raw Markdown editor pane.</summary>
    IEditorPaneView Editor { get; }

    /// <summary>Read-only view of the rendered Markdown preview pane.</summary>
    IPreviewPaneView Preview { get; }

    /// <summary>Read-only view of the floating Find Bar and search results.</summary>
    IFindBarView FindBar { get; }

    /// <summary>Read-only view of the active modal dialog overlay.</summary>
    IDialogView Dialogs { get; }

    /// <summary>Read-only view of top/bottom chrome layout, menus, hover targets, and status text.</summary>
    IChromeView Chrome { get; }

    /// <summary>Read-only view of active theme, style, view mode, and persisted appearance preferences.</summary>
    IAppearanceView Appearance { get; }

    /// <summary>Read-only view of viewport metrics and pane bounding rectangles.</summary>
    IWorkspaceLayoutView Layout { get; }
}
