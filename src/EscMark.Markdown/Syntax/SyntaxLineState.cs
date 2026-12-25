using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Syntax;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Compact 2-byte immutable lexical state carried across line boundaries during syntax or Markdown highlighting.
/// </summary>
internal readonly struct SyntaxLineState : IEquatable<SyntaxLineState>
{
    private const ushort FlagInCodeFence = 1 << 0;
    private const ushort FlagInBlockComment = 1 << 1;
    private const ushort FlagTildeMarker = 1 << 2;
    private const int LengthShift = 3;
    private const ushort LengthMask = 0x1F;
    private const int LanguageShift = 8;

    private readonly ushort _bits;

    private SyntaxLineState(ushort bits)
    {
        _bits = bits;
    }

    public static SyntaxLineState Initial => default;

    public bool InCodeFence
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_bits & FlagInCodeFence) != 0;
    }

    public bool InBlockComment
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_bits & FlagInBlockComment) != 0;
    }

    public char FenceMarker
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => !InCodeFence ? '\0' : (_bits & FlagTildeMarker) != 0 ? '~' : '`';
    }

    public int FenceLength
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_bits >> LengthShift) & LengthMask;
    }

    public SyntaxLanguage FenceLanguage
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (SyntaxLanguage)(_bits >> LanguageShift);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SyntaxLineState WithBlockComment(bool inBlockComment)
        => inBlockComment
            ? new((ushort)(_bits | FlagInBlockComment))
            : new((ushort)(_bits & ~FlagInBlockComment));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SyntaxLineState EnterCodeFence(char marker, int length, SyntaxLanguage language)
    {
        int clampedLen = Math.Clamp(length, 3, LengthMask);
        ushort bits = (ushort)(FlagInCodeFence
            | (marker == '~' ? FlagTildeMarker : 0)
            | (clampedLen << LengthShift)
            | ((int)language << LanguageShift));
        return new SyntaxLineState(bits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SyntaxLineState ExitCodeFence() => Initial;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(SyntaxLineState other) => _bits == other._bits;

    public override bool Equals(object? obj) => obj is SyntaxLineState other && _bits == other._bits;

    public override int GetHashCode() => _bits;

    public static bool operator ==(SyntaxLineState left, SyntaxLineState right) => left._bits == right._bits;

    public static bool operator !=(SyntaxLineState left, SyntaxLineState right) => left._bits != right._bits;
}
