using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EscMark.Linux.Imaging.Remote;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Runtime-bound native <c>libcurl.so.4</c> HTTP/HTTPS client with bounded response streaming, redirect caps, protocol allowlisting, and zero direct ELF links.
/// </summary>
internal static unsafe class NativeCurlClient
{
    private const long CurlGlobalDefault = 3L;
    private const long CurlProtoHttpHttps = 3L; // CURLPROTO_HTTP (1) | CURLPROTO_HTTPS (2)
    private const int CurlOptWriteData = 10001;
    private const int CurlOptUrl = 10002;
    private const int CurlOptUserAgent = 10018;
    private const int CurlOptHttpHeader = 10023;
    private const int CurlOptAcceptEncoding = 10102;
    private const int CurlOptWriteFunction = 20011;
    private const int CurlOptFailOnError = 45;
    private const int CurlOptFollowLocation = 52;
    private const int CurlOptMaxRedirs = 68;
    private const int CurlOptNoSignal = 99;
    private const int CurlOptTimeoutMs = 155;
    private const int CurlOptConnectTimeoutMs = 156;
    private const int CurlOptProtocols = 181;
    private const int CurlOptRedirProtocols = 182;
    private const int CurlInfoResponseCode = 0x200002;

    private const int CurlErrCouldntResolveHost = 6;
    private const int CurlErrCouldntConnect = 7;
    private const int CurlErrHttpReturnedError = 22;
    private const int CurlErrWriteError = 23;
    private const int CurlErrOperationTimedOut = 28;
    private const int CurlErrTooManyRedirects = 47;
    private const int CurlErrSslConnectError = 35;
    private const int CurlErrPeerFailedVerification = 60;

    private static readonly byte[] UserAgentUtf8 = Encoding.UTF8.GetBytes("EscMark/0.3 (+https://github.com/Litenova-Solutions/EscMark)\0");
    private static readonly byte[] EmptyEncodingUtf8 = [0];
    private static readonly byte[] AcceptHeaderUtf8 = Encoding.UTF8.GetBytes("Accept: image/webp,image/avif,image/png,image/jpeg,image/gif,image/svg+xml,image/*;q=0.8,*/*;q=0.5\0");

    private static readonly Lock InitLock = new();
    private static CurlApi? _api;
    private static bool _probed;

    public static bool IsAvailable => EnsureLoaded() is not null;

    /// <summary>
    /// Rewrites GitHub <c>/blob/</c> image URLs to <c>raw.githubusercontent.com</c> unless <c>raw=true</c> is already present.
    /// </summary>
    public static string NormalizeImageUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        if (uri.Query.Contains("raw=true", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        string path = uri.AbsolutePath;
        int blobIndex = path.IndexOf("/blob/", StringComparison.Ordinal);
        if (blobIndex <= 1)
        {
            return url;
        }

        string prefix = path[..blobIndex];
        string rest = path[(blobIndex + "/blob/".Length)..];
        if (string.IsNullOrEmpty(rest))
        {
            return url;
        }

        return $"https://raw.githubusercontent.com{prefix}/{rest}{uri.Query}";
    }

    public static byte[]? TryDownloadBytes(string url, int maxBytes, int timeoutMs, CancellationToken cancellationToken)
        => Download(url, maxBytes, timeoutMs, cancellationToken).Bytes;

    public static CurlDownloadResult Download(string url, int maxBytes, int timeoutMs, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return new CurlDownloadResult { ErrorDetail = "Cancelled" };
        }

        if (string.IsNullOrWhiteSpace(url) || maxBytes <= 0)
        {
            return new CurlDownloadResult { ErrorDetail = "Invalid URL" };
        }

        if (EnsureLoaded() is not { } api)
        {
            return new CurlDownloadResult { ErrorDetail = "libcurl unavailable" };
        }

        nint easy = api.EasyInit();
        if (easy == 0)
        {
            return new CurlDownloadResult { ErrorDetail = "Failed to initialize curl" };
        }

        var sink = new DownloadSink(maxBytes, cancellationToken);
        GCHandle sinkHandle = GCHandle.Alloc(sink);
        nint headers = 0;

        try
        {
            string fetchUrl = NormalizeImageUrl(url);
            byte[] urlBytes = Encoding.UTF8.GetBytes(fetchUrl + "\0");
            fixed (byte* urlPtr = urlBytes)
            fixed (byte* uaPtr = UserAgentUtf8)
            fixed (byte* encPtr = EmptyEncodingUtf8)
            fixed (byte* acceptPtr = AcceptHeaderUtf8)
            {
                headers = api.SlistAppend(0, acceptPtr);

                _ = api.EasySetOptPtr(easy, CurlOptUrl, (nint)urlPtr);
                _ = api.EasySetOptPtr(easy, CurlOptUserAgent, (nint)uaPtr);
                _ = api.EasySetOptPtr(easy, CurlOptAcceptEncoding, (nint)encPtr);
                if (headers != 0)
                {
                    _ = api.EasySetOptPtr(easy, CurlOptHttpHeader, headers);
                }

                _ = api.EasySetOptLong(easy, CurlOptFollowLocation, 1L);
                _ = api.EasySetOptLong(easy, CurlOptMaxRedirs, 10L);
                _ = api.EasySetOptLong(easy, CurlOptProtocols, CurlProtoHttpHttps);
                _ = api.EasySetOptLong(easy, CurlOptRedirProtocols, CurlProtoHttpHttps);
                _ = api.EasySetOptLong(easy, CurlOptNoSignal, 1L);
                _ = api.EasySetOptLong(easy, CurlOptFailOnError, 1L);
                _ = api.EasySetOptLong(easy, CurlOptConnectTimeoutMs, Math.Clamp(timeoutMs, 1000, 5000));
                _ = api.EasySetOptLong(easy, CurlOptTimeoutMs, Math.Max(1000, timeoutMs));

                delegate* unmanaged[Cdecl]<byte*, nuint, nuint, void*, nuint> writeCb = &WriteCallback;
                _ = api.EasySetOptPtr(easy, CurlOptWriteFunction, (nint)writeCb);
                _ = api.EasySetOptPtr(easy, CurlOptWriteData, GCHandle.ToIntPtr(sinkHandle));

                int code = api.EasyPerform(easy);
                long httpStatus = 0;
                if (api.EasyGetInfoLong is not null)
                {
                    _ = api.EasyGetInfoLong(easy, CurlInfoResponseCode, &httpStatus);
                }

                if (code == 0 && !sink.Aborted && sink.Stream.Length > 0)
                {
                    return new CurlDownloadResult
                    {
                        Bytes = sink.Stream.ToArray(),
                        CurlErrorCode = 0,
                        HttpStatusCode = httpStatus,
                    };
                }

                string errorDetail = DescribeFailure(code, httpStatus, sink.ExceededSize, sink.Aborted, sink.Stream.Length);
                return new CurlDownloadResult
                {
                    CurlErrorCode = code,
                    HttpStatusCode = httpStatus,
                    ErrorDetail = errorDetail,
                };
            }
        }
        finally
        {
            if (headers != 0)
            {
                api.SlistFreeAll(headers);
            }

            api.EasyCleanup(easy);
            sinkHandle.Free();
            sink.Stream.Dispose();
        }
    }

    private static string DescribeFailure(int curlCode, long httpStatus, bool exceededSize, bool aborted, long receivedBytes)
    {
        if (exceededSize)
        {
            return "Response too large";
        }

        if (httpStatus >= 400)
        {
            return $"HTTP {httpStatus}";
        }

        return curlCode switch
        {
            CurlErrOperationTimedOut => "Timed out",
            CurlErrTooManyRedirects => "Too many redirects",
            CurlErrCouldntResolveHost => "DNS lookup failed",
            CurlErrCouldntConnect => "Connection failed",
            CurlErrSslConnectError or CurlErrPeerFailedVerification => "TLS error",
            CurlErrHttpReturnedError => httpStatus > 0 ? $"HTTP {httpStatus}" : "HTTP error",
            CurlErrWriteError => aborted ? "Download aborted" : "Write error",
            0 when receivedBytes == 0 => "Empty response",
            _ => $"curl error {curlCode}",
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint WriteCallback(byte* ptr, nuint size, nuint nmemb, void* userdata)
    {
        if (ptr == null || userdata == null)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr((nint)userdata);
        if (!handle.IsAllocated || handle.Target is not DownloadSink sink)
        {
            return 0;
        }

        if (sink.CancellationToken.IsCancellationRequested)
        {
            sink.Aborted = true;
            return 0;
        }

        ulong totalUlong = (ulong)size * nmemb;
        if (totalUlong == 0)
        {
            return 0;
        }

        if (totalUlong > (ulong)sink.MaxBytes || sink.Stream.Length + (long)totalUlong > sink.MaxBytes)
        {
            sink.ExceededSize = true;
            sink.Aborted = true;
            return 0;
        }

        int count = (int)totalUlong;
        sink.Stream.Write(new ReadOnlySpan<byte>(ptr, count));
        return (nuint)count;
    }

    private static CurlApi? EnsureLoaded()
    {
        if (Volatile.Read(ref _probed))
        {
            return _api;
        }

        lock (InitLock)
        {
            if (_probed)
            {
                return _api;
            }

            _api = TryLoadApi();
            Volatile.Write(ref _probed, true);
            return _api;
        }
    }

    private static CurlApi? TryLoadApi()
    {
        if (!NativeLibrary.TryLoad("libcurl.so.4", out nint handle)
            && !NativeLibrary.TryLoad("libcurl-gnutls.so.4", out handle)
            && !NativeLibrary.TryLoad("libcurl.so", out handle))
        {
            return null;
        }

        if (!NativeLibrary.TryGetExport(handle, "curl_global_init", out nint globalInit)
            || !NativeLibrary.TryGetExport(handle, "curl_easy_init", out nint easyInit)
            || !NativeLibrary.TryGetExport(handle, "curl_easy_setopt", out nint easySetOpt)
            || !NativeLibrary.TryGetExport(handle, "curl_easy_perform", out nint easyPerform)
            || !NativeLibrary.TryGetExport(handle, "curl_easy_cleanup", out nint easyCleanup)
            || !NativeLibrary.TryGetExport(handle, "curl_slist_append", out nint slistAppend)
            || !NativeLibrary.TryGetExport(handle, "curl_slist_free_all", out nint slistFreeAll))
        {
            return null;
        }

        NativeLibrary.TryGetExport(handle, "curl_easy_getinfo", out nint easyGetInfo);

        var globalInitFn = (delegate* unmanaged[Cdecl]<long, int>)globalInit;
        if (globalInitFn(CurlGlobalDefault) != 0)
        {
            return null;
        }

        return new CurlApi
        {
            EasyInit = (delegate* unmanaged[Cdecl]<nint>)easyInit,
            EasySetOptPtr = (delegate* unmanaged[Cdecl]<nint, int, nint, int>)easySetOpt,
            EasySetOptLong = (delegate* unmanaged[Cdecl]<nint, int, long, int>)easySetOpt,
            EasyGetInfoLong = easyGetInfo != 0 ? (delegate* unmanaged[Cdecl]<nint, int, long*, int>)easyGetInfo : null,
            EasyPerform = (delegate* unmanaged[Cdecl]<nint, int>)easyPerform,
            EasyCleanup = (delegate* unmanaged[Cdecl]<nint, void>)easyCleanup,
            SlistAppend = (delegate* unmanaged[Cdecl]<nint, byte*, nint>)slistAppend,
            SlistFreeAll = (delegate* unmanaged[Cdecl]<nint, void>)slistFreeAll,
        };
    }

    private sealed class DownloadSink
    {
        public DownloadSink(int maxBytes, CancellationToken cancellationToken)
        {
            MaxBytes = maxBytes;
            CancellationToken = cancellationToken;
        }

        public int MaxBytes { get; }

        public CancellationToken CancellationToken { get; }

        public MemoryStream Stream { get; } = new();

        public bool Aborted { get; set; }

        public bool ExceededSize { get; set; }
    }

    private sealed class CurlApi
    {
        public required delegate* unmanaged[Cdecl]<nint> EasyInit;
        public required delegate* unmanaged[Cdecl]<nint, int, nint, int> EasySetOptPtr;
        public required delegate* unmanaged[Cdecl]<nint, int, long, int> EasySetOptLong;
        public delegate* unmanaged[Cdecl]<nint, int, long*, int> EasyGetInfoLong;
        public required delegate* unmanaged[Cdecl]<nint, int> EasyPerform;
        public required delegate* unmanaged[Cdecl]<nint, void> EasyCleanup;
        public required delegate* unmanaged[Cdecl]<nint, byte*, nint> SlistAppend;
        public required delegate* unmanaged[Cdecl]<nint, void> SlistFreeAll;
    }
}
