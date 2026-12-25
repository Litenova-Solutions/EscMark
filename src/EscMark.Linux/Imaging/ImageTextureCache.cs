using System.Collections.Concurrent;
using System.Threading.Channels;
using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Asynchronous bounded LRU cache of decoded local image <c>SDL_Texture</c> objects.
/// Image files are decoded off the UI thread with <see cref="SimdImageDecoder"/> and uploaded to SDL2 on the main thread.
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
    /// Enqueues an off-thread RGBA decode before an SDL renderer exists so images upload immediately on frame 1.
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
            EnqueueJob(new DecodeJob(fullPath, nint.Zero));
        }
    }

    /// <summary>Registers a thread-safe callback invoked whenever a background decode completes and is ready for upload.</summary>
    /// <param name="notifier">Callback used to wake the main SDL event loop, or <see langword="null"/> to detach.</param>
    public void SetCompletionNotifier(Action? notifier)
        => Volatile.Write(ref _onDecodeCompleted, notifier);

    /// <summary>
    /// Returns the cached texture state for <paramref name="fullPath"/> without blocking the UI thread,
    /// enqueueing an asynchronous decode when not yet loaded.
    /// </summary>
    /// <param name="renderer">Native SDL2 renderer owning uploaded textures.</param>
    /// <param name="fullPath">Absolute local image file path.</param>
    public ImageTextureLookup GetOrRequestTexture(nint renderer, string fullPath)
    {
        if (_disposed || renderer == 0 || string.IsNullOrWhiteSpace(fullPath))
        {
            return ImageTextureLookup.Unavailable;
        }

        long nowMs = Environment.TickCount64;
        if (_entries.TryGetValue(fullPath, out CacheEntry? existing))
        {
            if (existing.Renderer == renderer)
            {
                TouchLru(existing);
                if (nowMs - existing.LastVerifiedMs >= StalenessCheckIntervalMs)
                {
                    existing.LastVerifiedMs = nowMs;
                    if (!TryGetFileStamp(fullPath, out DateTime lastWriteUtc, out long fileLength))
                    {
                        RemoveEntry(fullPath);
                        _failedUntilMs[fullPath] = nowMs + FailedRetryIntervalMs;
                        return ImageTextureLookup.Unavailable;
                    }

                    bool enqueueStale = false;
                    if (existing.LastWriteTimeUtc != lastWriteUtc || existing.FileLength != fileLength)
                    {
                        lock (_enqueueLock)
                        {
                            enqueueStale = _inFlight.Add(fullPath);
                        }
                    }

                    if (enqueueStale)
                    {
                        EnqueueJob(new DecodeJob(fullPath, renderer));
                    }
                }

                return ImageTextureLookup.Ready(existing.Texture, existing.Dimensions);
            }

            RemoveEntry(fullPath);
        }

        lock (_enqueueLock)
        {
            if (_inFlight.Contains(fullPath))
            {
                return ImageTextureLookup.Loading;
            }
        }

        if (_failedUntilMs.TryGetValue(fullPath, out long retryAfterMs))
        {
            if (nowMs < retryAfterMs)
            {
                return ImageTextureLookup.Unavailable;
            }

            _failedUntilMs.Remove(fullPath);
        }

        bool started;
        lock (_enqueueLock)
        {
            started = _inFlight.Add(fullPath);
        }

        if (started)
        {
            EnqueueJob(new DecodeJob(fullPath, renderer));
        }

        return ImageTextureLookup.Loading;
    }

    /// <summary>
    /// Uploads all completed background decodes to SDL2 textures on the main thread and releases their pooled RGBA buffers.
    /// Returns <see langword="true"/> when at least one image state changed and a repaint is needed.
    /// </summary>
    /// <param name="renderer">Active main-thread SDL2 renderer handle.</param>
    public bool DrainCompleted(nint renderer)
    {
        if (_disposed || renderer == 0)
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
                _inFlight.Remove(item.FullPath);
            }

            if ((item.Renderer != renderer && item.Renderer != nint.Zero) || buffer is null || !buffer.Dimensions.IsValid)
            {
                _failedUntilMs[item.FullPath] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            nint texture = UploadRgbaTexture(renderer, buffer.Pixels, buffer.Dimensions.WidthPx, buffer.Dimensions.HeightPx);
            if (texture == nint.Zero)
            {
                _failedUntilMs[item.FullPath] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            long byteSize = (long)buffer.Dimensions.WidthPx * buffer.Dimensions.HeightPx * 4;
            if (byteSize > MaxCacheBytes)
            {
                SdlBindings.DestroyTexture(texture);
                _failedUntilMs[item.FullPath] = nowMs + FailedRetryIntervalMs;
                changed = true;
                continue;
            }

            _failedUntilMs.Remove(item.FullPath);
            StoreEntry(item.FullPath, renderer, texture, buffer.Dimensions, item.LastWriteTimeUtc, item.FileLength, byteSize, nowMs);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Waits on the main thread until all in-flight background decodes finish and are uploaded, or <paramref name="timeout"/> elapses.
    /// Intended for headless frame dumps where all visible images must appear in a single exported frame.
    /// </summary>
    /// <param name="renderer">Active main-thread SDL2 renderer handle.</param>
    /// <param name="timeout">Maximum duration to wait for pending decodes.</param>
    public bool WaitForPendingUploads(nint renderer, TimeSpan timeout)
    {
        if (_disposed || renderer == 0)
        {
            return false;
        }

        bool anyChanged = false;
        long deadlineMs = Environment.TickCount64 + Math.Max(0L, (long)timeout.TotalMilliseconds);

        while (HasPendingWork)
        {
            if (DrainCompleted(renderer))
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
                SdlBindings.DestroyTexture(entry.Texture);
            }
        }

        _entries.Clear();
        _lru.Clear();
        _failedUntilMs.Clear();
        _inFlight.Clear();
        _totalBytes = 0;
        _completionWaiter.Dispose();
        _disposeCts.Dispose();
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
        if (!TryGetFileStamp(job.FullPath, out DateTime lastWriteUtc, out long fileLength)
            || fileLength <= 0
            || fileLength > MaxFileSizeBytes)
        {
            return new CompletedDecode(job.FullPath, job.Renderer, default, 0, null);
        }

        DecodedImageBuffer? buffer = _decoder.TryDecodeRgba(job.FullPath, MaxFileSizeBytes, MaxCacheBytes);
        return new CompletedDecode(job.FullPath, job.Renderer, lastWriteUtc, fileLength, buffer);
    }

    private void StoreEntry(
        string fullPath,
        nint renderer,
        nint texture,
        ImageDimensions dimensions,
        DateTime lastWriteUtc,
        long fileLength,
        long byteSize,
        long nowMs)
    {
        RemoveEntry(fullPath);

        while (_totalBytes + byteSize > MaxCacheBytes && _lru.Last is { } oldest)
        {
            RemoveEntry(oldest.Value);
        }

        LinkedListNode<string> node = _lru.AddFirst(fullPath);
        _entries[fullPath] = new CacheEntry
        {
            Node = node,
            Renderer = renderer,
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

    private void RemoveEntry(string fullPath)
    {
        if (!_entries.Remove(fullPath, out CacheEntry? removed))
        {
            return;
        }

        _lru.Remove(removed.Node);
        _totalBytes = Math.Max(0, _totalBytes - removed.ByteSize);
        if (removed.Texture != 0)
        {
            SdlBindings.DestroyTexture(removed.Texture);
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

    private static unsafe nint UploadRgbaTexture(nint renderer, ReadOnlySpan<byte> pixels, int width, int height)
    {
        nint texture = SdlBindings.CreateTexture(renderer, SdlBindings.PixelFormatAbgr8888, SdlBindings.TextureAccessStatic, width, height);
        if (texture == 0)
        {
            return nint.Zero;
        }

        int pitch = width * 4;
        fixed (byte* rgbaPtr = pixels)
        {
            if (SdlBindings.UpdateTexture(texture, null, rgbaPtr, pitch) != 0)
            {
                SdlBindings.DestroyTexture(texture);
                return nint.Zero;
            }
        }

        SdlBindings.SetTextureBlendMode(texture, SdlBindings.BlendModeBlend);
        SdlBindings.SetTextureScaleMode(texture, SdlBindings.ScaleModeLinear);
        return texture;
    }

    private readonly record struct DecodeJob(string FullPath, nint Renderer);

    private readonly record struct CompletedDecode(
        string FullPath,
        nint Renderer,
        DateTime LastWriteTimeUtc,
        long FileLength,
        DecodedImageBuffer? Buffer);

    private sealed class CacheEntry
    {
        public required LinkedListNode<string> Node { get; init; }

        public required nint Renderer { get; init; }

        public required nint Texture { get; init; }

        public required ImageDimensions Dimensions { get; init; }

        public required DateTime LastWriteTimeUtc { get; init; }

        public required long FileLength { get; init; }

        public required long ByteSize { get; init; }

        public long LastVerifiedMs { get; set; }
    }
}
