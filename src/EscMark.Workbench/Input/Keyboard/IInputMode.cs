using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>
/// State contract for a discrete keyboard interaction mode (pane, editor mode, prompt bar, or modal dialog).
/// </summary>
internal interface IInputMode
{
    /// <summary>Handles a key-press event while this mode is active.</summary>
    void HandleKey(InputEvent.KeyPressed key);

    /// <summary>Handles committed Unicode text input while this mode is active.</summary>
    /// <returns><see langword="true"/> when the text was consumed by this mode.</returns>
    bool HandleText(string text);
}
