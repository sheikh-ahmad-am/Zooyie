using System.IO;

namespace Zooyie.Services;

/// <summary>
/// Crash log: when Zooyie dies on startup (or anywhere unhandled), the
/// exact exception is written here so the cause can be found instead of
/// guessing. Two copies: next to the EXE (easy to find) and in
/// %AppData%\Zooyie (survives the EXE folder being moved).
/// Best effort everywhere: logging must never throw.
/// </summary>
public static class CrashLog
{
    public static void Log(Exception ex, string where)
    {
        try
        {
            var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {where}\r\n{ex}\r\n\r\n";
            TryAppend(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log"), text);
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Zooyie", "crash.log");
            TryAppend(appData, text);
        }
        catch
        {
            // Logging must never crash the app.
        }
    }

    private static void TryAppend(string path, string text)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.AppendAllText(path, text);
        }
        catch
        {
            // Best effort.
        }
    }
}
