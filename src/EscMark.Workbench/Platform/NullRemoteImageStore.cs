using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Platform;

/// <summary>
/// No-op <see cref="IRemoteImageStore"/> used when a host does not supply remote image fetching.
/// </summary>
internal sealed class NullRemoteImageStore : IRemoteImageStore
{
    public static NullRemoteImageStore Instance { get; } = new();

    private NullRemoteImageStore()
    {
    }

    public RemoteImageResolution Resolve(string url, bool allowFetch)
        => new(RemoteImageFetchStatus.Disabled, null);

    public void ResetFailures()
    {
    }
}
