namespace EscMark.Workbench.Abstractions.Theming;

/// <summary>
/// Closed union identifying whether a palette originates from a built-in theme or an external file.
/// </summary>
public abstract class ThemeId : IEquatable<ThemeId>
{
    /// <summary>Initializes a theme identifier.</summary>
    protected ThemeId()
    {
    }

    /// <inheritdoc/>
    public abstract bool Equals(ThemeId? other);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ThemeId other && Equals(other);

    /// <inheritdoc/>
    public abstract override int GetHashCode();

    /// <summary>Identifies a built-in EscMark palette.</summary>
    public sealed class BuiltIn : ThemeId
    {
        /// <summary>Built-in theme identifier.</summary>
        public required BuiltInTheme Theme { get; init; }

        /// <inheritdoc/>
        public override bool Equals(ThemeId? other) => other is BuiltIn b && b.Theme == Theme;

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(typeof(BuiltIn), Theme);
    }

    /// <summary>Identifies a palette loaded from an external terminal theme file.</summary>
    public sealed class ExternalFile : ThemeId
    {
        /// <summary>Source theme file path.</summary>
        public required string FilePath { get; init; }

        /// <inheritdoc/>
        public override bool Equals(ThemeId? other)
            => other is ExternalFile e && string.Equals(e.FilePath, FilePath, StringComparison.Ordinal);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(typeof(ExternalFile), FilePath);
    }
}
