namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Host-supplied asynchronous store fetching and disk-caching remote HTTP/HTTPS images without blocking layout or painting.
/// </summary>
public interface IRemoteImageStore
{
    /// <summary>
    /// Resolves <paramref name="url"/> from the local cache or schedules an asynchronous background download when <paramref name="allowFetch"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="url">Absolute HTTP or HTTPS image URL.</param>
    /// <param name="allowFetch">Whether to enqueue a network download when the image is not yet cached locally.</param>
    /// <returns>Current resolution status and cached local file path when ready.</returns>
    RemoteImageResolution Resolve(string url, bool allowFetch);

    /// <summary>
    /// Clears cached failure backoff entries so previously failed remote images can be retried.
    /// </summary>
    void ResetFailures();
}
