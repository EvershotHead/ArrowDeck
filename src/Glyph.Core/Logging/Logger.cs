using System.Threading.Channels;

namespace Glyph.Core.Logging;

/// <summary>
/// Asynchronous channel-backed file logger (adapted from upstream Glyph).
/// Defaults to ArrowDeck's own log directory and rolls oversized log files so logs stay bounded.
/// </summary>
public static class Logger
{
    private const long DefaultMaxLogBytes = 5L * 1024 * 1024; // 5 MiB per file
    private const int RetentionDays = 14;
    private const int MaxRollBackupsPerDay = 5;

    private static readonly object InitSync = new();
    private static readonly Channel<string> Queue = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false,
        AllowSynchronousContinuations = false,
    });

    private static CancellationTokenSource? _cts;
    private static Task? _writerTask;
    private static string _logDir = string.Empty;
    private static string _logFile = string.Empty;
    private static string _filePrefix = "arrowdeck";
    private static long _maxBytes = DefaultMaxLogBytes;
    private static bool _initialized;
    private static int _shutdown;

    public static string LogDirectory
    {
        get { EnsureInitialized(); return _logDir; }
    }

    public static string LogFile
    {
        get { EnsureInitialized(); return _logFile; }
    }

    /// <summary>
    /// Optional early configuration. Must be called before any log write to take effect for the current process.
    /// </summary>
    public static void Configure(string? logDirectory = null, string? filePrefix = null, long maxBytes = DefaultMaxLogBytes)
    {
        lock (InitSync)
        {
            if (_initialized)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(logDirectory))
            {
                _logDir = logDirectory!;
            }
            if (!string.IsNullOrWhiteSpace(filePrefix))
            {
                _filePrefix = filePrefix!.Trim();
            }
            if (maxBytes >= 64 * 1024)
            {
                _maxBytes = maxBytes;
            }
        }
    }

    private static void EnsureInitialized()
    {
        lock (InitSync)
        {
            if (_initialized)
            {
                return;
            }

            if (string.IsNullOrEmpty(_logDir))
            {
                _logDir = ArrowDeck.Core.AppPaths.LogDirectory;
            }
            _logFile = Path.Combine(_logDir, $"{_filePrefix}_{DateTime.Now:yyyy-MM-dd}.log");

            try
            {
                Directory.CreateDirectory(_logDir);
                CleanupOldLogs();
            }
            catch
            {
                // Logging must never prevent app startup.
            }

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            var dir = _logDir;
            var file = _logFile;
            var prefix = _filePrefix;
            var maxBytes = _maxBytes;

            _writerTask = Task.Run(() => WriterLoopAsync(file, dir, prefix, maxBytes, token));
            _initialized = true;

            AppDomain.CurrentDomain.ProcessExit += (_, _) => Shutdown();
        }
    }

    private static async Task WriterLoopAsync(string initialFile, string dir, string prefix, long maxBytes, CancellationToken token)
    {
        var currentPath = initialFile;
        FileStream? stream = null;
        StreamWriter? writer = null;
        long bytesWritten = 0;

        void OpenWriter()
        {
            stream?.Dispose();
            stream = new FileStream(currentPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            writer = new StreamWriter(stream) { AutoFlush = false };
            bytesWritten = stream.Length;
        }

        try
        {
            OpenWriter();

            while (!token.IsCancellationRequested)
            {
                bool hasData;
                try
                {
                    hasData = await Queue.Reader.WaitToReadAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (!hasData)
                {
                    break;
                }

                var wroteAny = false;
                while (Queue.Reader.TryRead(out var line))
                {
                    try
                    {
                        if (writer is null || bytesWritten >= maxBytes)
                        {
                            if (writer is not null)
                            {
                                await writer.FlushAsync().ConfigureAwait(false);
                            }

                            currentPath = RollLogFilePath(dir, prefix, currentPath, maxBytes);
                            OpenWriter();
                        }

                        await writer!.WriteLineAsync(line).ConfigureAwait(false);
                        bytesWritten += System.Text.Encoding.UTF8.GetByteCount(line) + 2;
                        wroteAny = true;
                    }
                    catch
                    {
                        // Never throw from background logger.
                    }
                }

                if (wroteAny && writer is not null)
                {
                    try { await writer.FlushAsync().ConfigureAwait(false); } catch { }
                }
            }

            // Drain remaining entries on shutdown.
            while (Queue.Reader.TryRead(out var lastLine))
            {
                try { if (writer is not null) await writer.WriteLineAsync(lastLine).ConfigureAwait(false); } catch { }
            }

            if (writer is not null)
            {
                await writer.FlushAsync().ConfigureAwait(false);
                writer.Dispose();
            }
            stream?.Dispose();
        }
        catch
        {
            try { writer?.Dispose(); } catch { }
            try { stream?.Dispose(); } catch { }
        }
    }

    private static string RollLogFilePath(string dir, string prefix, string currentPath, long maxBytes)
    {
        try
        {
            var fi = new FileInfo(currentPath);
            if (!fi.Exists || fi.Length < maxBytes)
            {
                return currentPath;
            }

            var datePart = DateTime.Now.ToString("yyyy-MM-dd");
            for (int i = 1; i <= MaxRollBackupsPerDay; i++)
            {
                var candidate = Path.Combine(dir, $"{prefix}_{datePart}.{i}.log");
                var cfi = new FileInfo(candidate);
                if (!cfi.Exists || cfi.Length < maxBytes)
                {
                    return candidate;
                }
            }

            // All numbered slots full: keep appending to the highest slot to avoid file proliferation.
            return Path.Combine(dir, $"{prefix}_{datePart}.{MaxRollBackupsPerDay}.log");
        }
        catch
        {
            return currentPath;
        }
    }

    private static void CleanupOldLogs()
    {
        try
        {
            if (!Directory.Exists(_logDir)) return;
            var cutoff = DateTime.Now.AddDays(-RetentionDays);
            foreach (var file in Directory.EnumerateFiles(_logDir, "*.log"))
            {
                var fi = new FileInfo(file);
                if (fi.LastWriteTime < cutoff)
                {
                    try { fi.Delete(); } catch { }
                }
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }

    public static void Info(string message) => WriteLog("INFO", message);
    public static void Warning(string message) => WriteLog("WARN", message);
    public static void Error(string message) => WriteLog("ERROR", message);
    public static void Error(string message, Exception ex) => WriteLog("ERROR", $"{message}: {ex.GetType().Name}: {ex.Message}");

    private static void WriteLog(string level, string message)
    {
        if (Volatile.Read(ref _shutdown) != 0)
        {
            return;
        }

        try
        {
            EnsureInitialized();
            var entry = $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
            Queue.Writer.TryWrite(entry);
        }
        catch
        {
            // Swallow logging errors.
        }
    }

    public static void Shutdown()
    {
        if (Interlocked.Exchange(ref _shutdown, 1) != 0)
        {
            return;
        }

        try
        {
            Queue.Writer.TryComplete();
        }
        catch { }

        try
        {
            _cts?.CancelAfter(TimeSpan.FromMilliseconds(400));
        }
        catch { }

        try
        {
            _writerTask?.Wait(millisecondsTimeout: 600);
        }
        catch { }
    }
}
