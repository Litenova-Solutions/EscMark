using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Translates native SDL2 keyboard symbols and modifier bitmasks into platform-independent input values.
/// </summary>
internal interface IKeyMapper
{
    /// <summary>Extracts normalized <see cref="KeyModifiers"/> from an SDL2 <c>SDL_Keymod</c> mask.</summary>
    /// <param name="sdlMod">Raw SDL2 modifier bitmask.</param>
    KeyModifiers MapModifiers(ushort sdlMod);

    /// <summary>Maps an SDL2 <c>SDL_Keycode</c> and modifier flags to a logical <see cref="KeyCode"/>.</summary>
    /// <param name="sdlKeySym">Raw SDL2 key symbol.</param>
    /// <param name="modifiers">Normalized active modifier keys.</param>
    KeyCode MapKey(int sdlKeySym, KeyModifiers modifiers);
}
