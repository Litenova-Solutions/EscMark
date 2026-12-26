namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Non-blocking resolution result for a remote HTTP or HTTPS image URL.
/// </summary>
/// <param name="Status">Current fetch or cache state of the remote image.</param>
/// <param name="CachedLocalPath">Absolute path to the locally cached image file when <see cref="Status"/> is <see cref="RemoteImageFetchStatus.Ready"/>; otherwise <see langword="null"/>.</param>
public readonly record struct RemoteImageResolution(RemoteImageFetchStatus Status, string? CachedLocalPath);
