namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Decodes HTML5 named character references and decimal or hexadecimal numeric entities.
/// </summary>
public interface IHtmlEntityDecoder
{
    /// <summary>
    /// Attempts to decode an HTML character reference starting at <paramref name="input"/>[0] (which must be <c>&amp;</c>).
    /// </summary>
    /// <param name="input">Character span beginning at an ampersand.</param>
    /// <param name="consumed">Number of input characters consumed by the entity when decoded.</param>
    /// <param name="decoded">Decoded Unicode string when successful.</param>
    /// <returns><see langword="true"/> when a valid entity was decoded; otherwise <see langword="false"/>.</returns>
    bool TryDecode(ReadOnlySpan<char> input, out int consumed, out string decoded);

    /// <summary>
    /// Decodes all recognized HTML character references within <paramref name="text"/>, returning the original text when none are present.
    /// </summary>
    /// <param name="text">Input span to decode.</param>
    /// <returns>Decoded string.</returns>
    string Decode(ReadOnlySpan<char> text);
}
