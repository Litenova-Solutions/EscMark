namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Availability status for a remote HTTP or HTTPS image asset tracked by <see cref="IRemoteImageStore"/>.
/// </summary>
public enum RemoteImageFetchStatus : byte
{
    /// <summary>Remote image loading is disabled or no remote image store is configured.</summary>
    Disabled = 0,

    /// <summary>Remote image download is currently in progress.</summary>
    Loading = 1,

    /// <summary>Remote image is cached locally on disk and ready for header probing and decoding.</summary>
    Ready = 2,

    /// <summary>Remote image download failed or returned unsupported content.</summary>
    Failed = 3,
}
