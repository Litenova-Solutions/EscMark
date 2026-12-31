namespace EscMark.Workbench.Abstractions.Input;

/// <summary>
/// Closed union of platform-independent input events dispatched by a native host into <see cref="IWorkbench.Dispatch"/>.
/// </summary>
public abstract class InputEvent
{
    /// <summary>Initializes an input event.</summary>
    protected InputEvent()
    {
    }

    /// <summary>A logical key press with modifiers.</summary>
    public sealed class KeyPressed : InputEvent
    {
        /// <summary>Logical key code.</summary>
        public required KeyCode Key { get; init; }

        /// <summary>Modifier flags held during the press.</summary>
        public required KeyModifiers Modifiers { get; init; }
    }

    /// <summary>Committed UTF-16 text from OS keyboard/IME input.</summary>
    public sealed class TextEntered : InputEvent
    {
        /// <summary>Committed text string.</summary>
        public required string Text { get; init; }
    }

    /// <summary>Primary mouse button pressed at physical pixel coordinates.</summary>
    public sealed class PointerDown : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Consecutive click count (1 = single, 2 = double, 3 = triple).</summary>
        public required int ClickCount { get; init; }

        /// <summary>Modifier flags held during the click.</summary>
        public required KeyModifiers Modifiers { get; init; }
    }

    /// <summary>Secondary (right) mouse button pressed at physical pixel coordinates.</summary>
    public sealed class SecondaryPointerDown : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }
    }

    /// <summary>Middle (wheel) mouse button pressed at physical pixel coordinates.</summary>
    public sealed class MiddlePointerDown : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }
    }

    /// <summary>Mouse pointer moved to physical pixel coordinates.</summary>
    public sealed class PointerMoved : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Whether the primary mouse button is currently held down.</summary>
        public required bool PrimaryButtonHeld { get; init; }
    }

    /// <summary>Primary mouse button released at physical pixel coordinates.</summary>
    public sealed class PointerUp : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }
    }

    /// <summary>Mouse wheel or touchpad scroll delta at pointer position.</summary>
    public sealed class MouseWheel : InputEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Vertical scroll delta in lines.</summary>
        public required float DeltaLines { get; init; }

        /// <summary>Horizontal scroll delta in lines.</summary>
        public float DeltaHorizontalLines { get; init; }

        /// <summary>Modifier flags held during scrolling.</summary>
        public KeyModifiers Modifiers { get; init; } = KeyModifiers.None;
    }

    /// <summary>Viewport physical pixel dimensions or monospace cell metrics changed.</summary>
    public sealed class ViewportResized : InputEvent
    {
        /// <summary>Viewport width in physical pixels.</summary>
        public required int WidthPx { get; init; }

        /// <summary>Viewport height in physical pixels.</summary>
        public required int HeightPx { get; init; }

        /// <summary>Primary monospace cell width in pixels.</summary>
        public required int CellWidthPx { get; init; }

        /// <summary>Primary monospace cell height in pixels.</summary>
        public required int CellHeightPx { get; init; }

        /// <summary>Gutter line-number cell width in pixels.</summary>
        public required int GutterCellWidthPx { get; init; }

        /// <summary>Optional H1 glyph advance width in pixels.</summary>
        public int Heading1CellWidthPx { get; init; }

        /// <summary>Optional H2 glyph advance width in pixels.</summary>
        public int Heading2CellWidthPx { get; init; }

        /// <summary>Optional H3 glyph advance width in pixels.</summary>
        public int Heading3CellWidthPx { get; init; }

        /// <summary>Display DPI scale factor reported by the host surface.</summary>
        public float DpiScale { get; init; } = 1.0f;
    }

    /// <summary>Clipboard text delivered by the host in response to a paste request.</summary>
    public sealed class PasteText : InputEvent
    {
        /// <summary>Clipboard text string.</summary>
        public required string Text { get; init; }
    }

    /// <summary>Signals that one or more background remote image fetches completed and preview image bounds should refresh.</summary>
    public sealed class RemoteImagesUpdated : InputEvent;

    /// <summary>One or more filesystem paths were dropped onto the window.</summary>
    public sealed class FilesDropped : InputEvent
    {
        /// <summary>Dropped file or folder paths.</summary>
        public required IReadOnlyList<string> Paths { get; init; }
    }

    /// <summary>A file path was selected through an external host open dialog.</summary>
    public sealed class ExternalFileOpened : InputEvent
    {
        /// <summary>Absolute path of the selected file.</summary>
        public required string FilePath { get; init; }
    }

    /// <summary>A folder path was selected through an external host folder dialog.</summary>
    public sealed class ExternalFolderOpened : InputEvent
    {
        /// <summary>Absolute path of the selected workspace folder.</summary>
        public required string FolderPath { get; init; }
    }

    /// <summary>A destination file path was chosen through an external host save dialog.</summary>
    public sealed class ExternalSavePathChosen : InputEvent
    {
        /// <summary>Absolute destination file path chosen by the user.</summary>
        public required string FilePath { get; init; }

        /// <summary>Export format when the dialog was requested for exporting, or <see langword="null"/> for Save As.</summary>
        public ExportFormat? ExportFormat { get; init; }
    }

    /// <summary>PNG image bytes were pasted from the operating system clipboard.</summary>
    public sealed class ImagePasted : InputEvent
    {
        /// <summary>Encoded PNG bytes of the pasted image.</summary>
        public required byte[] PngBytes { get; init; }
    }

    /// <summary>The operating system light or dark theme preference changed.</summary>
    public sealed class SystemThemeChanged : InputEvent
    {
        /// <summary>True when the system prefers a dark appearance; false for light.</summary>
        public required bool IsDark { get; init; }
    }
}
