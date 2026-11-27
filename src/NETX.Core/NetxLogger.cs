namespace NETX.Core;

/// <summary>
/// Thread-safe persistent file logger for NETX startup, navigation, and crash diagnostics.
/// Writes to %LOCALAPPDATA%\NETX\logs\netx.log.
/// </summary>
public static class NetxLogger
{
    private static readonly object _lock = new();
    private static readonly string _logDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NETX", "logs");
    private static readonly string _logPath = Path.Combine(_logDir, "netx.log");

    public static string LogFilePath => _logPath;

    public static void Info(string component, string message) => Write("INFO", component, message);
    public static void Warn(string component, string message) => Write("WARN", component, message);

    public static void Error(string component, string message, Exception? ex = null)
    {
        var full = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
        if (ex?.InnerException is not null)
            full += $"\n  Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}\n{ex.InnerException.StackTrace}";
        Write("ERROR", component, full);
    }

    private static void Write(string level, string component, string message)
    {
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(_logDir);
                var line = $"{DateTime.UtcNow:O} [{level}] [{component}] (T{Environment.CurrentManagedThreadId}) {message}{Environment.NewLine}";
                File.AppendAllText(_logPath, line);
            }
        }
        catch
        {
            // Never crash the app due to logging I/O
        }
    }
}
