using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using EscMark.Linux.Imaging.Remote;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Disk-backed asynchronous remote HTTP/HTTPS and <c>data:image/...</c> image cache backed by <see cref="NativeCurlClient"/> and bounded LRU pruning.
/// </summary>
internal sealed class RemoteImageCache : IRemoteImageStore, IDisposable
{
    private const int MaxDownloadBytes = 16 * 1024 * 1024;
    private const long MaxDiskCacheBytes = 128L * 1024 * 1024;
    private const long PruneTargetDiskBytes = 96L * 1024 * 1024;
    private const long FailureBackoffMs = 60_000;
    private const int MaxQueuedFetches = 512;

    private readonly SimdImageDecoder _decoder;
    private readonly IDiagnosticSink? _diagnosticSink;
    private readonly string _cacheDirectory;
    private readonly int _timeoutMs;
    private readonly Lock _stateLock = new();
    private readonly Dictionary<string, string> _readyPaths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _failedUntilMs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _failedReasons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _inFlight = new(StringComparer.Ordinal);
    private readonly Channel<string> _queue;
    private readonly ManualResetEventSlim _completionSignal = new(initialState: false);
    private readonly CancellationTokenSource _disposeCts = new();
    private Task[]? _workers;
    private Action? _onCompleted;
    private int _hasPendingUpdate;
    private bool _disposed;

    public RemoteImageCache(
        SimdImageDecoder decoder,
        string? cacheDirectory = null,
        int timeoutMs = 8000,
        IDiagnosticSink? diagnosticSink = null)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        _decoder = decoder;
        _diagnosticSink = diagnosticSink;
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory) ? ResolveDefaultCacheDirectory() : cacheDirectory;
        _timeoutMs = Math.Clamp(timeoutMs, 1000, 30_000);
        _queue = Channel.CreateBounded<string>(new BoundedChannelOptions(MaxQueuedFetches)
        {
            SingleReader = false,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropWrite,
            AllowSynchronousContinuations = false,
        });
    }

    public bool HasPendingWork
    {
        get
        {
            lock (_stateLock)
            {
                return _inFlight.Count > 0;
            }
        }
    }

    public void SetCompletionNotifier(Action? notifier)
        => Volatile.Write(ref _onCompleted, notifier);

    public bool ConsumeCompletedUpdates()
        => Interlocked.Exchange(ref _hasPendingUpdate, 0) != 0;

    public RemoteImageResolution Resolve(string url, bool allowFetch)
    {
        if (_disposed || !allowFetch || string.IsNullOrWhiteSpace(url))
        {
            return new RemoteImageResolution(RemoteImageFetchStatus.Disabled, null);
        }

        string normalized = url.Trim();
        if (DataUriImageDecoder.IsDataImageUri(normalized))
        {
            return ResolveDataUri(normalized);
        }

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out Uri? uri)
            || (!uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)))
        {
            return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, "Unsupported URL scheme");
        }

        long nowMs = Environment.TickCount64;
        string cachePath = ComputeCacheFilePath(normalized);

        lock (_stateLock)
        {
            if (_readyPaths.TryGetValue(normalized, out string? existing))
            {
                if (File.Exists(existing))
                {
                    return new RemoteImageResolution(RemoteImageFetchStatus.Ready, existing);
                }

                _readyPaths.Remove(normalized);
            }

            if (TryVerifyExistingCacheFile(cachePath))
            {
                _readyPaths[normalized] = cachePath;
                return new RemoteImageResolution(RemoteImageFetchStatus.Ready, cachePath);
            }

            if (_inFlight.Contains(normalized))
            {
                return new RemoteImageResolution(RemoteImageFetchStatus.Loading, null);
            }

            if (_failedUntilMs.TryGetValue(normalized, out long retryAfterMs))
            {
                if (nowMs < retryAfterMs)
                {
                    _failedReasons.TryGetValue(normalized, out string? reason);
                    return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
                }

                _failedUntilMs.Remove(normalized);
                _failedReasons.Remove(normalized);
            }

            if (!NativeCurlClient.IsAvailable)
            {
                const string reason = "libcurl unavailable";
                _failedUntilMs[normalized] = nowMs + FailureBackoffMs;
                _failedReasons[normalized] = reason;
                _diagnosticSink?.ReportWarning("RemoteImageCache", $"Cannot fetch '{normalized}': {reason}");
                return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
            }

            if (!_inFlight.Add(normalized))
            {
                return new RemoteImageResolution(RemoteImageFetchStatus.Loading, null);
            }
        }

        EnsureWorkersStarted();
        if (!_queue.Writer.TryWrite(normalized))
        {
            const string reason = "Fetch queue full";
            lock (_stateLock)
            {
                _inFlight.Remove(normalized);
                _failedUntilMs[normalized] = nowMs + FailureBackoffMs;
                _failedReasons[normalized] = reason;
            }

            _diagnosticSink?.ReportWarning("RemoteImageCache", $"Skipped '{normalized}': {reason}");
            return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
        }

        return new RemoteImageResolution(RemoteImageFetchStatus.Loading, null);
    }

    public void ResetFailures()
    {
        lock (_stateLock)
        {
            _failedUntilMs.Clear();
            _failedReasons.Clear();
        }
    }

    public bool WaitForPendingDownloads(TimeSpan timeout)
    {
        if (_disposed)
        {
            return false;
        }

        long deadlineMs = Environment.TickCount64 + Math.Max(0L, (long)timeout.TotalMilliseconds);
        while (HasPendingWork)
        {
            long remainingMs = deadlineMs - Environment.TickCount64;
            if (remainingMs <= 0)
            {
                break;
            }

            _completionSignal.Reset();
            if (!HasPendingWork)
            {
                break;
            }

            _completionSignal.Wait((int)Math.Min(remainingMs, 50));
        }

        return ConsumeCompletedUpdates();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Volatile.Write(ref _onCompleted, null);
        _queue.Writer.TryComplete();
        _disposeCts.Cancel();

        if (_workers is { } workers)
        {
            try
            {
                Task.WaitAll(workers, TimeSpan.FromSeconds(1));
            }
            catch (AggregateException)
            {
            }
        }

        _completionSignal.Dispose();
        _disposeCts.Dispose();
    }

    private RemoteImageResolution ResolveDataUri(string dataUri)
    {
        string cachePath = ComputeCacheFilePath(dataUri);
        long nowMs = Environment.TickCount64;

        lock (_stateLock)
        {
            if (_readyPaths.TryGetValue(dataUri, out string? existing))
            {
                if (File.Exists(existing))
                {
                    return new RemoteImageResolution(RemoteImageFetchStatus.Ready, existing);
                }

                _readyPaths.Remove(dataUri);
            }

            if (TryVerifyExistingCacheFile(cachePath))
            {
                _readyPaths[dataUri] = cachePath;
                return new RemoteImageResolution(RemoteImageFetchStatus.Ready, cachePath);
            }

            if (_failedUntilMs.TryGetValue(dataUri, out long retryAfterMs))
            {
                if (nowMs < retryAfterMs)
                {
                    _failedReasons.TryGetValue(dataUri, out string? reason);
                    return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
                }

                _failedUntilMs.Remove(dataUri);
                _failedReasons.Remove(dataUri);
            }
        }

        if (!DataUriImageDecoder.TryDecode(dataUri, MaxDownloadBytes, out byte[]? bytes, out string? decodeError) || bytes is null)
        {
            string reason = decodeError ?? "Invalid data URI";
            RecordDataUriFailure(dataUri, nowMs, reason);
            return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
        }

        if (!_decoder.CanDecodeBytes(bytes))
        {
            const string reason = "Unsupported image format";
            RecordDataUriFailure(dataUri, nowMs, reason);
            return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
        }

        string? savedPath = WriteBytesToCache(dataUri, bytes, out string? ioError);
        if (savedPath is null)
        {
            string reason = ioError ?? "Cache write failed";
            RecordDataUriFailure(dataUri, nowMs, reason);
            return new RemoteImageResolution(RemoteImageFetchStatus.Failed, null, reason);
        }

        lock (_stateLock)
        {
            _failedUntilMs.Remove(dataUri);
            _failedReasons.Remove(dataUri);
            _readyPaths[dataUri] = savedPath;
        }

        return new RemoteImageResolution(RemoteImageFetchStatus.Ready, savedPath);
    }

    private void RecordDataUriFailure(string key, long nowMs, string reason)
    {
        lock (_stateLock)
        {
            _failedUntilMs[key] = nowMs + FailureBackoffMs;
            _failedReasons[key] = reason;
        }

        _diagnosticSink?.ReportWarning("RemoteImageCache", $"Failed to decode data URI: {reason}");
    }

    private void EnsureWorkersStarted()
    {
        if (Volatile.Read(ref _workers) is not null)
        {
            return;
        }

        lock (_stateLock)
        {
            if (_workers is not null)
            {
                return;
            }

            int workerCount = Math.Clamp(Environment.ProcessorCount / 2, 2, 4);
            Task[] workers = new Task[workerCount];
            for (int i = 0; i < workerCount; i++)
            {
                workers[i] = Task.Run(RunWorkerAsync);
            }

            Volatile.Write(ref _workers, workers);
        }
    }

    private async Task RunWorkerAsync()
    {
        CancellationToken token = _disposeCts.Token;
        try
        {
            await foreach (string url in _queue.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                string? savedPath = FetchAndCache(url, token, out string? failureReason);
                long nowMs = Environment.TickCount64;

                lock (_stateLock)
                {
                    _inFlight.Remove(url);
                    if (savedPath is not null)
                    {
                        _failedUntilMs.Remove(url);
                        _failedReasons.Remove(url);
                        _readyPaths[url] = savedPath;
                    }
                    else
                    {
                        string reason = failureReason ?? "Download failed";
                        _failedUntilMs[url] = nowMs + FailureBackoffMs;
                        _failedReasons[url] = reason;
                    }
                }

                if (savedPath is null)
                {
                    _diagnosticSink?.ReportWarning("RemoteImageCache", $"Failed to fetch '{url}': {failureReason ?? "Download failed"}");
                }

                Interlocked.Exchange(ref _hasPendingUpdate, 1);
                _completionSignal.Set();
                Volatile.Read(ref _onCompleted)?.Invoke();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ChannelClosedException)
        {
        }
    }

    private string? FetchAndCache(string url, CancellationToken token, out string? failureReason)
    {
        CurlDownloadResult download = NativeCurlClient.Download(url, MaxDownloadBytes, _timeoutMs, token);
        if (!download.IsSuccess || download.Bytes is null)
        {
            failureReason = download.ErrorDetail ?? "Download failed";
            return null;
        }

        if (!_decoder.CanDecodeBytes(download.Bytes))
        {
            failureReason = "Unsupported image format";
            return null;
        }

        return WriteBytesToCache(url, download.Bytes, out failureReason);
    }

    private string? WriteBytesToCache(string cacheKey, byte[] bytes, out string? failureReason)
    {
        string targetPath = ComputeCacheFilePath(cacheKey);
        string tempPath = $"{targetPath}.{Environment.ProcessId}.{Environment.CurrentManagedThreadId}.tmp";

        try
        {
            Directory.CreateDirectory(_cacheDirectory);
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, targetPath, overwrite: true);
            PruneDiskCacheIfNeeded();
            failureReason = null;
            return targetPath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDeleteQuietly(tempPath);
            failureReason = "Cache write failed";
            return null;
        }
    }

    private void PruneDiskCacheIfNeeded()
    {
        try
        {
            var dirInfo = new DirectoryInfo(_cacheDirectory);
            if (!dirInfo.Exists)
            {
                return;
            }

            FileInfo[] files = dirInfo.GetFiles("*.img");
            long totalBytes = 0;
            for (int i = 0; i < files.Length; i++)
            {
                totalBytes += files[i].Length;
            }

            if (totalBytes <= MaxDiskCacheBytes)
            {
                return;
            }

            Array.Sort(files, static (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            for (int i = 0; i < files.Length && totalBytes > PruneTargetDiskBytes; i++)
            {
                long len = files[i].Length;
                if (TryDeleteQuietly(files[i].FullName))
                {
                    totalBytes -= len;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string ComputeCacheFilePath(string url)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        return Path.Combine(_cacheDirectory, $"{Convert.ToHexStringLower(hash)}.img");
    }

    private static bool TryVerifyExistingCacheFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length > 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TryDeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string ResolveDefaultCacheDirectory()
    {
        string cacheRoot = Environment.GetEnvironmentVariable("XDG_CACHE_HOME")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
        return Path.Combine(cacheRoot, "escmark", "images");
    }
}
