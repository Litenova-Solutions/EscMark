using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions;

/// <summary>
/// Root composition factory for opening <see cref="IWorkbench"/> sessions and exposing host-level parsers, theming, and storage services.
/// </summary>
public interface IWorkbenchFactory
{
    /// <summary>Filesystem abstraction used by the workbench runtime.</summary>
    IFileSystem FileSystem { get; }

    /// <summary>Process environment abstraction used by the workbench runtime.</summary>
    IEnvironment Environment { get; }

    /// <summary>Persistent user settings store.</summary>
    ISettingsStore SettingsStore { get; }

    /// <summary>Parser for UI style names and aliases.</summary>
    IUiStyleParser StyleParser { get; }

    /// <summary>Parser for document view mode names and aliases.</summary>
    IViewModeParser ViewModeParser { get; }

    /// <summary>Theme resolver supporting built-in and registered external themes.</summary>
    IThemeResolver ThemeResolver { get; }

    /// <summary>Default theme identifier selected when no explicit theme is requested.</summary>
    ThemeId DefaultThemeId { get; }

    /// <summary>Opens a new <see cref="IWorkbench"/> aggregate root for <paramref name="targetPath"/>.</summary>
    /// <param name="targetPath">File or workspace directory path to open, or <see langword="null"/> to open in Start Page mode.</param>
    /// <param name="settings">Initial user and layout settings.</param>
    /// <param name="initialThemeName">Optional theme name or file path overriding <paramref name="settings"/>.</param>
    /// <param name="maxFileSizeBytes">Maximum markdown file size in bytes.</param>
    /// <param name="deferInitialLayout">When <see langword="true"/>, skips initial placeholder layout until the host dispatches <see cref="Input.InputEvent.ViewportResized"/>.</param>
    IWorkbench Open(
        string? targetPath,
        WorkbenchSettings settings,
        string? initialThemeName = null,
        long maxFileSizeBytes = WorkbenchMetrics.DefaultMaxFileSizeBytes,
        bool deferInitialLayout = false);
}
