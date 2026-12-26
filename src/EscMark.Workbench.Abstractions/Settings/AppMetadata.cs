using System.Reflection;

namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Application identity and runtime metadata displayed in the About dialog and copied summaries.
/// </summary>
public sealed class AppMetadata
{
    private const string FallbackVersion = "0.0.0-dev";

    /// <summary>Product display name.</summary>
    public required string Name { get; init; }

    /// <summary>Semantic application version string.</summary>
    public required string Version { get; init; }

    /// <summary>Short product description.</summary>
    public required string Tagline { get; init; }

    /// <summary>Organization or author credit line.</summary>
    public required string Vendor { get; init; }

    /// <summary>Target runtime description.</summary>
    public required string Runtime { get; init; }

    /// <summary>Graphics backend description.</summary>
    public required string Renderer { get; init; }

    /// <summary>Software license identifier.</summary>
    public required string License { get; init; }

    /// <summary>Metadata instance for the current EscMark release.</summary>
    public static AppMetadata Current { get; } = new()
    {
        Name = "EscMark",
        Version = ResolveAssemblyVersion(),
        Tagline = "Fast Native AOT Markdown Viewer & Editor",
        Vendor = "Developed by LiteNova Solutions",
        Runtime = ".NET 11 Native AOT",
        Renderer = "EscMark.Wayland SIMD / SDL2 + FreeType",
        License = "MIT",
    };

    /// <summary>
    /// Formats a multi-line summary suitable for copying to the system clipboard.
    /// </summary>
    /// <param name="platformBackendName">Active platform windowing backend name.</param>
    public string FormatClipboardSummary(string platformBackendName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platformBackendName);
        return $"{Name} {Version}\n{Vendor}\nRuntime: {Runtime}\nRenderer: {Renderer}\nPlatform: {platformBackendName}";
    }

    private static string ResolveAssemblyVersion()
    {
        string? informational = typeof(AppMetadata).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            int plusIdx = informational.IndexOf('+');
            return plusIdx > 0 ? informational[..plusIdx] : informational;
        }

        Version? version = typeof(AppMetadata).Assembly.GetName().Version;
        return version is not null ? $"{version.Major}.{version.Minor}.{version.Build}" : FallbackVersion;
    }
}
