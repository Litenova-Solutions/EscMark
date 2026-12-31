using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux;

/// <summary>
/// Parsed command-line options for the Linux EscMark desktop host.
/// </summary>
internal sealed class CliOptions
{
    /// <summary>Gets a value indicating whether to print usage information and exit.</summary>
    public bool ShowHelp { get; init; }

    /// <summary>Gets a value indicating whether to print the application version and exit.</summary>
    public bool ShowVersion { get; init; }

    /// <summary>Gets the optional initial file or workspace directory path.</summary>
    public string? TargetPath { get; init; }

    /// <summary>Gets the maximum allowed markdown file size in bytes.</summary>
    public required long MaxFileSizeBytes { get; init; }

    /// <summary>Gets the optional theme name or palette file path override.</summary>
    public string? Theme { get; init; }

    /// <summary>Gets the optional UI style override.</summary>
    public UiStyle? Style { get; init; }

    /// <summary>Gets the optional monospace font family override.</summary>
    public string? FontFamily { get; init; }

    /// <summary>Gets the optional base font size override in points.</summary>
    public int? FontSizePoints { get; init; }

    /// <summary>Gets the optional startup view mode override.</summary>
    public ViewMode? ViewMode { get; init; }

    /// <summary>Gets the optional output path for single-frame PPM screenshot dumping.</summary>
    public string? DumpFramePath { get; init; }

    /// <summary>Gets the optional top-level menu index to open before dumping a frame.</summary>
    public int? DumpOpenMenu { get; init; }

    /// <summary>Gets a value indicating whether to open the Help dialog before dumping a frame.</summary>
    public bool DumpHelp { get; init; }

    /// <summary>Gets a value indicating whether to trigger the Unsaved Changes dialog before dumping a frame.</summary>
    public bool DumpUnsaved { get; init; }

    /// <summary>Gets a value indicating whether to open the About dialog before dumping a frame.</summary>
    public bool DumpAbout { get; init; }

    /// <summary>Gets a value indicating whether to open the preview Image Viewer dialog before dumping a frame.</summary>
    public bool DumpImage { get; init; }

    /// <summary>Gets the optional Find Bar query to populate before dumping a frame.</summary>
    public string? DumpFindQuery { get; init; }

    /// <summary>Gets the optional named interaction scenario to replay before dumping a frame.</summary>
    public string? DumpScenario { get; init; }

    /// <summary>Gets a value indicating whether to ignore persisted user settings and host terminal profile defaults.</summary>
    public bool IgnoreSavedSettings { get; init; }

    /// <summary>Gets the optional initial logical window width override in pixels.</summary>
    public int? WindowWidth { get; init; }

    /// <summary>Gets the optional initial logical window height override in pixels.</summary>
    public int? WindowHeight { get; init; }

    /// <summary>Gets a value indicating whether to render and present the first frame and immediately exit for startup benchmarking.</summary>
    public bool BenchmarkFirstFrame { get; init; }

    /// <summary>Gets the optional display backend override (<c>auto</c>, <c>wayland</c>, <c>sdl2</c>, or <c>offscreen</c>).</summary>
    public string? Backend { get; init; }

    /// <summary>Gets the optional override enabling or disabling remote HTTP/HTTPS image loading.</summary>
    public bool? LoadRemoteImages { get; init; }

    /// <summary>Gets the optional output path for headless standalone HTML5 export.</summary>
    public string? ExportHtmlPath { get; init; }

    /// <summary>Gets the optional output path for headless vector PDF export.</summary>
    public string? ExportPdfPath { get; init; }
}
