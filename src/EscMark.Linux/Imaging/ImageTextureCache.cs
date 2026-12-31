using System.Collections.Concurrent;
using System.Threading.Channels;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Asynchronous bounded LRU cache of decoded local and inline SVG image textures owned by an <see cref="IRenderTarget"/>.
/// Image files and inline SVGs are decoded off the UI thread with <see cref="SimdImageDecoder"/> and uploaded on the main thread.
/// </summary>
internal sealed class ImageTextureCache : IDisposable
{
    private const long MaxCacheBytes = 64L * 1024 * 1024;
    private const long MaxFileSizeBytes = 32L * 1024 * 1024;
    private const long StalenessCheckIntervalMs = 2000;
    private const long FailedRetryIntervalMs = 2000;

    private readonly SimdImageDecoder _decoder;
    private readonly Lock _enqueueLock = new();
    private readonly Dictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _lru = new();
    private readonly Dictionary<string, long> _failedUntilMs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _svgPathFlags = new(StringComparer.Ordinal);
    private readonly HashSet<string> _inFlight = new(StringComparer.Ordinal);
    private readonly Channel<DecodeJob> _jobs;
    private readonly ConcurrentQueue<CompletedDecode> _completed = new();
    private readonly ManualResetEventSlim _completionWaiter = new(initialState: false);
    private readonly CancellationTokenSource _disposeCts = new();
    private Task[]? _workers;

    private Action? _onDecodeCompleted;
    private long _totalBytes;
    private bool _disposed;

    /// <summary>Creates an asynchronous image texture cache backed by <paramref name="decoder"/>.</summary>
    /// <param name="decoder">Pure-C# SIMD image decoder invoked on background worker tasks.</param>
    public ImageTextureCache(SimdImageDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        _decoder = decoder;
        _jobs = Channel.CreateUnbounded<DecodeJob>(new UnboundedChannelOptions
        {
            SingleWriter = false,
            SingleReader = false,
            AllowSynchronousContinuations = false,
        });
    }

    /// <summary>Whether any background image decode or main-thread texture upload is currently pending.</summary>
    public bool HasPendingWork
    {
        get
        {
            lock (_enqueueLock)
            {
                return _inFlight.Count > 0 || !_completed.IsEmpty;
            }
        }
    }

    /// <summary>
    /// Enqueues an off-thread RGBA decode before a renderer exists so images upload immediately on frame 1.
    /// </summary>
    /// <param name="fullPath">Absolute local image file path.</param>
    public void Predecode(string fullPath)
    {
        if (_disposed || string.IsNullOrWhiteSpace(fullPath))
        {
            return;
        }

        bool added;
        lock (_enqueueLock)
        {
            added = _inFlight.Add(fullPath);
        }

        if (added)
        {
            EnqueueJob(new DecodeJob(fullPath, fullPath, null, 0, 0, null, null));
        }
    }

    /// <summary>Registers a thread-safe callback invoked whenever a background decode completes and is ready for upload.</summary>
    /// <param name="notifier">Callback used to wake the main event loop, or <see langword="null"/> to detach.</param>
    public void SetCompletionNotifier(Action? notifier)
        => Volatile.Write(ref _onDecodeCompleted, notifier);

    /// <summary>
    /// Returns the cached texture state for <paramref name="fullPath"/> without blocking the UI thread,
    /// enqueueing an asynchronous decode when not yet loaded.
    /// </summary>
    /// <param name="renderTarget">Render target owning uploaded textures.</param>
    /// <param name="fullPath">Absolute local image file path.</param>
    /// <param name="targetWidthPx">Optional target raster width in physical pixels for SVG/SVGZ images.</param>
    /// <param name="targetHeightPx">Optional target raster height in physical pixels for SVG/SVGZ images.</param>
    /// <param name="isDarkTheme">Optional theme polarity hint for <c>currentColor</c> SVG rendering.</param>
    public ImageTextureLookup GetOrRequestTexture(
        IRenderTarget renderTarget,
        string fullPath,
        int targetWidthPx = 0,
        int targetHeightPx = 0,
        bool? isDarkTheme = null)
    {
        if (_disposed || renderTarget is null || string.IsNullOrWhiteSpace(fullPath))
        {
            return ImageTextureLookup.Unavailable;
        }

        string cacheKey = BuildFileCacheKey(fullPath, targetWidthPx, targetHeightPx, isDarkTheme);
        long nowMs = Environment.TickCount64;
        if (_entries.TryGetValue(cacheKey, out CacheEntry? existing))
        {
            if (ReferenceEquals(existing.RenderTarget, renderTarget))
            {
                TouchLru(existing);
                if (nowMs - existing.LastVerifiedMs >= StalenessCheckIntervalMs)
                {
                    existing.LastVerifiedMs = nowMs;
                    if (!TryGetFileStamp(fullPath, out DateTime lastWriteUtc, out long fileLength))
                    {
                        RemoveEntry(cacheKey);
                        _failedUntilMs[cacheKey] = nowMs + FailedRetryIntervalMs;
                        return ImageTextureLookup.Unavailable;
                    }

                    bool enqueueStale = false;
                    if (existing.LastWriteTimeUtc != lastWriteUtc || existing.FileLength != fileLength)
                    {
                        _svgPathFlags.Remove(fullPath);
                        lock (_enqueueLock)
                        {
                            enqueueStale = _inFlight.Add(cacheKey);
                        }
                    }

                    if (enqueueStale)
                    {
                        EnqueueJob(new DecodeJob(cacheKey, fullPath, null, targetWidthPx, targetHeightPx, isDarkTheme, renderTarget));
                    }
                }

                return ImageTextureLookup.Ready(existing.Texture, existing.Dimensions);
            }

            RemoveEntry(cacheKey);
        }

        lock (_enqueueLock)
        {
            if (_inFlight.Contains(cacheKey))
            {
                return ImageTextureLookup.Loading;
            }
        }

        if (_failedUntilMs.TryGetValue(cacheKey, out long retryAfterMs))
        {
            if (nowMs < retryAfterMs)
            {
                return ImageTextureLookup.Unavailable;
            }

            _failedUntilMs.Remove(cacheKey);
        }

        bool started;
        lock (_enqueueLock)
        {
            started = _inFlight.Add(cacheKey);
        }

        if (started)
        {
            EnqueueJob(new DecodeJob(cacheKey, fullPath, null, targetWidthPx, targetHeightPx, isDarkTheme, renderTarget));
        }

        return ImageTextureLookup.Loading;
    }

    /// <summary>
    /// Returns the cached texture state for an in-memory SVG document (such as a rendered diagram or math formula)
    /// without blocking the UI thread, enqueueing an asynchronous rasterization when not yet loaded.
    /// </summary>
    /// <param name="renderTarget">Render target owning uploaded textures.</param>
    /// <param name="cacheKey">Unique cache key identifying the inline SVG content and size.</param>
    /// <param name="svgXml">Raw SVG XML document text.</param>
    /// <param name="targetWidthPx">Target raster width in physical pixels.</param>
    /// <param name="targetHeightPx">Target raster height in physical pixels.</param>
    /// <param name="isDarkTheme">Optional theme polarity hint for <c>currentColor</c> SVG rendering.</param>
    public ImageTextureLookup GetOrRequestInlineSvgTexture(
        IRenderTarget renderTarget,
        string cacheKey,
        string svgXml,
        int targetWidthPx,
        int targetHeightPx,
        bool? isDarkTheme = null)
    {
        if (_disposed || renderTarget is null || string.IsNullOrWhiteSpace(cacheKey) || string.IsNullOrWhiteSpace(svgXml))
        {
            return ImageTextureLookup.Unavailable;
        }

        long nowMs = Environment.TickCount64;
        if (_entries.TryGetValue(cacheKey, out CacheEntry? existing))
        {
            if (ReferenceEquals(existing.RenderTarget, renderTarget))
            {
                TouchLru(existing);
                return ImageTextureLookup.Ready(existing.Texture, existing.Dimensions);
            }

            RemoveEntry(cacheKey);
        }

        lock (_enqueueLock)
        {
            if (_inFlight.Contains(cacheKey))
            {
                return ImageTextureLookup.Loading;
            }
        }

        if (_failedUntilMs.TryGetValue(cacheKey, out long retryAfterMs))
        {
            if (nowMs < retryAfterMs)
            {
                return ImageTextureLookup.Unavailable;
            }

            _failedUntilMs.Remove(cacheKey);
        }

        bool started;
        lock (_enqueueLock)
        {
            started = _inFlight.Add(cacheKey);
        }

        if (started)
        {
            EnqueueJob(new DecodeJob(cacheKey, null, svgXml, targetWidthPx, targetHeightPx, isDarkTheme, renderTarget));
        }

        return ImageTextureLookup.Loading;
    }

    /// <summary>
    /// Uploads all completed background decodes to textures on the main thread and releases their pooled RGBA buffers.
    /// Returns <see langword="true"/> when at least one image state changed and a repaint is needed.
    /// </summary>
    /// <param name="renderTarget">Active main-thread render target.</param>
    public bool DrainCompleted(IRenderTarget renderTarget)
    {
        if (_disposed || renderTarget is null)
        {
            return false;
        }

        bool changed = false;
        long nowMs = Environment.TickCount64;

        while (_completed.TryDequeue(out CompletedDecode item))
        {
            using DecodedImageBuffer? buffer = item.Buffer;
            lock (_enqueueLock)
            {
                _inFlight.Remove(item.CacheKey);
            }

            if ((item.RenderTarget is not null && !ReferenceEquals(item.RenderTarget, renderTarget)) || buffer is null || !buffer.Dimensions.IsValid)
            {
                _failedUntilMs[item.CacheKey] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            nint texture = renderTarget.CreateRgbaImage(buffer.Dimensions.WidthPx, buffer.Dimensions.HeightPx, buffer.Pixels);
            if (texture == nint.Zero)
            {
                _failedUntilMs[item.CacheKey] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            long byteSize = (long)buffer.Dimensions.WidthPx * buffer.Dimensions.HeightPx * 4;
            if (byteSize > MaxCacheBytes)
            {
                renderTarget.DestroyTexture(texture);
                _failedUntilMs[item.CacheKey] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            _failedUntilMs.Remove(item.CacheKey);
            StoreEntry(item.CacheKey, renderTarget, texture, buffer.Dimensions, item.LastWriteTimeUtc, item.FileLength, byteSize, nowMs);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Waits on the main thread until all in-flight background decodes finish and are uploaded, or <paramref name="timeout"/> elapses.
    /// Intended for headless frame dumps where all visible images must appear in a single exported frame.
    /// </summary>
    /// <param name="renderTarget">Active main-thread render target.</param>
    /// <param name="timeout">Maximum duration to wait for pending decodes.</param>
    public bool WaitForPendingUploads(IRenderTarget renderTarget, TimeSpan timeout)
    {
        if (_disposed || renderTarget is null)
        {
            return false;
        }

        bool anyChanged = false;
        long deadlineMs = Environment.TickCount64 + Math.Max(0L, (long)timeout.TotalMilliseconds);

        while (HasPendingWork)
        {
            if (DrainCompleted(renderTarget))
            {
                anyChanged = true;
            }

            if (!HasPendingWork)
            {
                break;
            }

            long remainingMs = deadlineMs - Environment.TickCount64;
            if (remainingMs <= 0)
            {
                break;
            }

            _completionWaiter.Reset();
            if (!_completed.IsEmpty)
            {
                continue;
            }

            _completionWaiter.Wait((int)Math.Min(remainingMs, 50));
        }

        return anyChanged;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Volatile.Write(ref _onDecodeCompleted, null);
        _jobs.Writer.TryComplete();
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

        while (_completed.TryDequeue(out CompletedDecode leftover))
        {
            leftover.Buffer?.Dispose();
        }

        foreach (CacheEntry entry in _entries.Values)
        {
            if (entry.Texture != 0)
            {
                entry.RenderTarget.DestroyTexture(entry.Texture);
            }
        }

        _entries.Clear();
        _lru.Clear();
        _failedUntilMs.Clear();
        _svgPathFlags.Clear();
        _inFlight.Clear();
        _totalBytes = 0;
        _completionWaiter.Dispose();
        _disposeCts.Dispose();
    }

    private string BuildFileCacheKey(string fullPath, int targetWidthPx, int targetHeightPx, bool? isDarkTheme)
    {
        if ((targetWidthPx <= 0 || targetHeightPx <= 0) && !isDarkTheme.HasValue)
        {
            return fullPath;
        }

        if (!IsSvgPathCached(fullPath))
        {
            return fullPath;
        }

        char themeTag = isDarkTheme switch
        {
            true => 'D',
            false => 'L',
            null => 'N',
        };
        return $"{fullPath}\0{Math.Max(0, targetWidthPx)}x{Math.Max(0, targetHeightPx)}\0{themeTag}";
    }

    private bool IsSvgPathCached(string fullPath)
    {
        if (_decoder.IsSvgFileExtension(fullPath))
        {
            return true;
        }

        if (_svgPathFlags.TryGetValue(fullPath, out bool isSvg))
        {
            return isSvg;
        }

        isSvg = _decoder.IsSvgFile(fullPath);
        _svgPathFlags[fullPath] = isSvg;
        return isSvg;
    }

    private void EnqueueJob(DecodeJob job)
    {
        EnsureWorkersStarted();
        _jobs.Writer.TryWrite(job);
    }

    private void EnsureWorkersStarted()
    {
        if (Volatile.Read(ref _workers) is not null)
        {
            return;
        }

        lock (_enqueueLock)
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
            await foreach (DecodeJob job in _jobs.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                CompletedDecode completed = DecodeJobOnWorker(job);
                if (token.IsCancellationRequested)
                {
                    completed.Buffer?.Dispose();
                    break;
                }

                _completed.Enqueue(completed);
                _completionWaiter.Set();
                Volatile.Read(ref _onDecodeCompleted)?.Invoke();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ChannelClosedException)
        {
        }
    }

    private CompletedDecode DecodeJobOnWorker(DecodeJob job)
    {
        if (job.InlineSvgXml is not null)
        {
            DecodedImageBuffer? svgBuffer = NativeSvgDecoder.TryDecodeSvgTextRgba(
                job.InlineSvgXml,
                MaxCacheBytes,
                job.TargetWidthPx,
                job.TargetHeightPx,
                job.IsDarkTheme);
            return new CompletedDecode(job.CacheKey, job.RenderTarget, default, 0, svgBuffer);
        }

        if (job.FullPath is null
            || !TryGetFileStamp(job.FullPath, out DateTime lastWriteUtc, out long fileLength)
            || fileLength <= 0
            || fileLength > MaxFileSizeBytes)
        {
            return new CompletedDecode(job.CacheKey, job.RenderTarget, default, 0, null);
        }

        DecodedImageBuffer? buffer = _decoder.TryDecodeRgba(
            job.FullPath,
            MaxFileSizeBytes,
            MaxCacheBytes,
            job.TargetWidthPx,
            job.TargetHeightPx,
            job.IsDarkTheme);
        return new CompletedDecode(job.CacheKey, job.RenderTarget, lastWriteUtc, fileLength, buffer);
    }

    private void StoreEntry(
        string cacheKey,
        IRenderTarget renderTarget,
        nint texture,
        ImageDimensions dimensions,
        DateTime lastWriteUtc,
        long fileLength,
        long byteSize,
        long nowMs)
    {
        RemoveEntry(cacheKey);

        while (_totalBytes + byteSize > MaxCacheBytes && _lru.Last is { } oldest)
        {
            RemoveEntry(oldest.Value);
        }

        LinkedListNode<string> node = _lru.AddFirst(cacheKey);
        _entries[cacheKey] = new CacheEntry
        {
            Node = node,
            RenderTarget = renderTarget,
            Texture = texture,
            Dimensions = dimensions,
            LastWriteTimeUtc = lastWriteUtc,
            FileLength = fileLength,
            ByteSize = byteSize,
            LastVerifiedMs = nowMs,
        };
        _totalBytes += byteSize;
    }

    private void TouchLru(CacheEntry entry)
    {
        if (!ReferenceEquals(_lru.First, entry.Node))
        {
            _lru.Remove(entry.Node);
            _lru.AddFirst(entry.Node);
        }
    }

    private void RemoveEntry(string cacheKey)
    {
        if (!_entries.Remove(cacheKey, out CacheEntry? removed))
        {
            return;
        }

        _lru.Remove(removed.Node);
        _totalBytes = Math.Max(0, _totalBytes - removed.ByteSize);
        if (removed.Texture != 0)
        {
            removed.RenderTarget.DestroyTexture(removed.Texture);
        }
    }

    private static bool TryGetFileStamp(string fullPath, out DateTime lastWriteUtc, out long fileLength)
    {
        lastWriteUtc = default;
        fileLength = 0;
        try
        {
            var info = new FileInfo(fullPath);
            if (!info.Exists || info.Length <= 0)
            {
                return false;
            }

            lastWriteUtc = info.LastWriteTimeUtc;
            fileLength = info.Length;
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private readonly record struct DecodeJob(
        string CacheKey,
        string? FullPath,
        string? InlineSvgXml,
        int TargetWidthPx,
        int TargetHeightPx,
        bool? IsDarkTheme,
        IRenderTarget? RenderTarget);

    private readonly record struct CompletedDecode(
        string CacheKey,
        IRenderTarget? RenderTarget,
        DateTime LastWriteTimeUtc,
        long FileLength,
        DecodedImageBuffer? Buffer);

    private sealed class CacheEntry
    {
        public required LinkedListNode<string> Node { get; init; }

        public required IRenderTarget RenderTarget { get; init; }

        public required nint Texture { get; init; }

        public required ImageDimensions Dimensions { get; init; }

        public required DateTime LastWriteTimeUtc { get; init; }

        public required long FileLength { get; init; }

        public required long ByteSize { get; init; }

        public long LastVerifiedMs { get; set; }
    }
}
