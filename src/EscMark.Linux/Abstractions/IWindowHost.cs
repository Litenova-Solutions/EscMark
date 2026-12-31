using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Desktop window host operations executed in response to drained workbench <see cref="HostEffect"/> commands.
/// </summary>
internal interface IWindowHost
{
    /// <summary>Updates the native window title.</summary>
    /// <param name="title">New title text.</param>
    void SetTitle(string title);

    /// <summary>Minimizes the window.</summary>
    void Minimize();

    /// <summary>Toggles between maximized and restored window states.</summary>
    void ToggleMaximize();

    /// <summary>Requests closing the window and exiting the event loop.</summary>
    void RequestClose();

    /// <summary>Updates the active OS pointer cursor shape.</summary>
    /// <param name="cursor">Desired pointer cursor.</param>
    void SetCursor(PointerCursor cursor);

    /// <summary>Writes UTF-8 text to the system clipboard.</summary>
    /// <param name="text">Text to place on the clipboard.</param>
    void SetClipboardText(string text);

    /// <summary>Reads UTF-8 text from the system clipboard, or <see langword="null"/> when empty.</summary>
    string? GetClipboardText();

    /// <summary>Opens an external URL with the operating system default handler.</summary>
    /// <param name="url">Target URL string.</param>
    void OpenExternalUrl(string url);

    /// <summary>Launches a new EscMark window displaying <paramref name="filePath"/>.</summary>
    /// <param name="filePath">Absolute local path to the Markdown file.</param>
    void OpenFileInNewWindow(string filePath);

    /// <summary>Reveals <paramref name="path"/> in the operating system file manager.</summary>
    /// <param name="path">Target file or directory path.</param>
    void ShowInFileManager(string path);

    /// <summary>Applies an updated semantic color palette to the host.</summary>
    /// <param name="palette">New active palette.</param>
    void SetPalette(ColorPalette palette);

    /// <summary>Adjusts the active font size by <paramref name="deltaPoints"/>.</summary>
    /// <param name="deltaPoints">Point size delta.</param>
    void AdjustFontSize(int deltaPoints);

    /// <summary>Resets the active font size to the default value.</summary>
    void ResetFontSize();

    /// <summary>Switches between native OS decorations and custom borderless chrome.</summary>
    /// <param name="useNativeFrame">Whether to enable native OS decorations.</param>
    void SetNativeWindowFrame(bool useNativeFrame);

    /// <summary>Persists current workbench settings to disk.</summary>
    void PersistSettings();

    /// <summary>Displays a transient status message in the workbench status bar.</summary>
    /// <param name="message">Status message text.</param>
    void SetStatus(string message);

    /// <summary>Dispatches pasted clipboard text into the active workbench session.</summary>
    /// <param name="text">Clipboard text to paste.</param>
    void DispatchPaste(string text);

    /// <summary>Reads PNG image bytes from the system clipboard, or <see langword="null"/> when unavailable.</summary>
    byte[]? GetClipboardPng();

    /// <summary>Dispatches pasted clipboard PNG image bytes into the active workbench session.</summary>
    /// <param name="pngBytes">Encoded PNG image bytes.</param>
    void DispatchImagePaste(byte[] pngBytes);

    /// <summary>Launches an asynchronous native open file dialog.</summary>
    /// <param name="initialDir">Optional initial directory.</param>
    void RequestOpenFileDialog(string? initialDir);

    /// <summary>Launches an asynchronous native open folder dialog.</summary>
    /// <param name="initialDir">Optional initial directory.</param>
    void RequestOpenFolderDialog(string? initialDir);

    /// <summary>Launches an asynchronous native save file dialog.</summary>
    /// <param name="initialDir">Optional initial directory.</param>
    /// <param name="suggestedName">Suggested default filename.</param>
    /// <param name="exportFormat">Export format when exporting, or <see langword="null"/> for Save As.</param>
    void RequestSaveFileDialog(string? initialDir, string suggestedName, ExportFormat? exportFormat);

    /// <summary>Exports the active document to the specified format and output path.</summary>
    /// <param name="format">Target export format.</param>
    /// <param name="outputPath">Destination file path.</param>
    /// <param name="title">Document title for the exported output.</param>
    /// <param name="isDarkTheme">Whether to apply dark theme colors to the export.</param>
    void ExportDocument(ExportFormat format, string outputPath, string title, bool isDarkTheme);
}
