using System.Diagnostics.CodeAnalysis;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Diagnostics;

namespace EscMark.Workbench.Theming;

/// <summary>
/// Resolves built-in palettes and external theme files via injected <see cref="IThemeReader"/> strategies.
/// </summary>
internal sealed class ThemeResolver : IThemeResolver
{
    private readonly IFileSystem _fileSystem;
    private readonly IReadOnlyList<IThemeReader> _readers;

    /// <summary>Initializes a theme resolver with the default Windows Terminal reader.</summary>
    public ThemeResolver(IFileSystem fileSystem)
        : this(fileSystem, [new WindowsTerminalThemeReader(fileSystem, NullDiagnosticSink.Instance)])
    {
    }

    /// <summary>Initializes a theme resolver with explicit filesystem and external theme readers.</summary>
    public ThemeResolver(IFileSystem fileSystem, IReadOnlyList<IThemeReader> readers)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(readers);
        _fileSystem = fileSystem;
        _readers = readers;
    }

    /// <inheritdoc/>
    public ColorPalette Resolve(ThemeId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (BuiltInPalettes.TryGetBuiltIn(id, out ColorPalette? builtIn))
        {
            return builtIn;
        }

        if (id is ThemeId.ExternalFile external && TryReadFromReaders(external.FilePath, out ColorPalette? loaded))
        {
            return loaded;
        }

        return BuiltInPalettes.JetBrainsRiderDark;
    }

    /// <inheritdoc/>
    public ColorPalette Resolve(string? nameOrPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath))
        {
            return BuiltInPalettes.JetBrainsRiderDark;
        }

        string trimmed = nameOrPath.Trim();
        if (_fileSystem.FileExists(trimmed) && TryReadFromReaders(trimmed, out ColorPalette? loaded))
        {
            return loaded;
        }

        if (BuiltInPalettes.TryGetByAlias(trimmed, out ColorPalette? builtIn))
        {
            return builtIn;
        }

        string normalized = trimmed.ToLowerInvariant();
        if (normalized.Contains("light", StringComparison.Ordinal)
            || normalized.Contains("latte", StringComparison.Ordinal)
            || normalized.Contains("paper", StringComparison.Ordinal))
        {
            return BuiltInPalettes.JetBrainsRiderLight;
        }

        return BuiltInPalettes.JetBrainsRiderDark;
    }

    private bool TryReadFromReaders(string filePath, [NotNullWhen(true)] out ColorPalette? palette)
    {
        for (int i = 0; i < _readers.Count; i++)
        {
            ColorPalette? candidate = _readers[i].LoadFromFile(filePath);
            if (candidate is not null)
            {
                palette = candidate;
                return true;
            }
        }

        palette = null;
        return false;
    }
}
