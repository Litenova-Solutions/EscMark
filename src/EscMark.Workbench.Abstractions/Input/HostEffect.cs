using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Abstractions.Input;

/// <summary>
/// Closed union of side effects emitted by the workbench session for the native OS host to perform.
/// </summary>
public abstract class HostEffect
{
    /// <summary>Initializes a host side effect.</summary>
    protected HostEffect()
    {
    }

    /// <summary>Close the application window and exit cleanly.</summary>
    public sealed class Quit : HostEffect;

    /// <summary>Copy text to the operating system clipboard.</summary>
    public sealed class CopyToClipboard : HostEffect
    {
        /// <summary>Plain text to place on the clipboard.</summary>
        public required string Text { get; init; }
    }

    /// <summary>Read text from the operating system clipboard and feed it back as a paste event.</summary>
    public sealed class RequestPaste : HostEffect;

    /// <summary>Open an external HTTP/HTTPS URL in the default system browser.</summary>
    public sealed class OpenUrl : HostEffect
    {
        /// <summary>Target URL to launch.</summary>
        public required string Url { get; init; }
    }

    /// <summary>Launch a new EscMark window displaying a local Markdown file.</summary>
    public sealed class OpenInNewWindow : HostEffect
    {
        /// <summary>Absolute local path of the file to open in the new window.</summary>
        public required string FilePath { get; init; }
    }

    /// <summary>Update the OS window title bar text.</summary>
    public sealed class SetWindowTitle : HostEffect
    {
        /// <summary>Window title string.</summary>
        public required string Title { get; init; }
    }

    /// <summary>Switch the active color palette immediately.</summary>
    public sealed class ChangeTheme : HostEffect
    {
        /// <summary>Selected color palette.</summary>
        public required ColorPalette Palette { get; init; }
    }

    /// <summary>Adjust the base font size in points (<c>0</c> resets to default).</summary>
    public sealed class AdjustZoom : HostEffect
    {
        /// <summary>Signed point adjustment, or zero to reset.</summary>
        public required int DeltaPoints { get; init; }
    }

    /// <summary>Minimize the desktop window.</summary>
    public sealed class MinimizeWindow : HostEffect;

    /// <summary>Toggle maximized/restored window state.</summary>
    public sealed class ToggleMaximizeWindow : HostEffect;

    /// <summary>Switch between integrated custom titlebar and native OS window decorations.</summary>
    public sealed class SetNativeWindowFrame : HostEffect
    {
        /// <summary>True to use native OS decorations; false for the integrated titlebar.</summary>
        public required bool UseNativeFrame { get; init; }
    }

    /// <summary>Persist updated user settings and live window geometry to disk.</summary>
    public sealed class PersistSettings : HostEffect;

    /// <summary>Request that the host display a native open file dialog.</summary>
    public sealed class RequestOpenFileDialog : HostEffect
    {
        /// <summary>Optional initial directory shown when the dialog opens.</summary>
        public string? InitialDirectory { get; init; }
    }

    /// <summary>Request that the host display a native open folder dialog.</summary>
    public sealed class RequestOpenFolderDialog : HostEffect
    {
        /// <summary>Optional initial directory shown when the dialog opens.</summary>
        public string? InitialDirectory { get; init; }
    }

    /// <summary>Request that the host display a native save file dialog.</summary>
    public sealed class RequestSaveFileDialog : HostEffect
    {
        /// <summary>Optional initial directory shown when the dialog opens.</summary>
        public string? InitialDirectory { get; init; }

        /// <summary>Suggested default filename shown in the dialog.</summary>
        public required string SuggestedFileName { get; init; }

        /// <summary>Export format when saving an exported output, or <see langword="null"/> for Save As.</summary>
        public ExportFormat? ExportFormat { get; init; }
    }

    /// <summary>Export the active document to an external output format.</summary>
    public sealed class ExportDocument : HostEffect
    {
        /// <summary>Target export format.</summary>
        public required ExportFormat Format { get; init; }

        /// <summary>Absolute destination path for the exported file.</summary>
        public required string OutputPath { get; init; }

        /// <summary>Document title included in the exported output.</summary>
        public required string Title { get; init; }

        /// <summary>Whether the exported output should use dark theme styling.</summary>
        public required bool IsDarkTheme { get; init; }
    }
}
