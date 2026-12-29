using System.Runtime.InteropServices;
using System.Text;

namespace Echo.Windows.Services;

/// <summary>
/// Startup-failure surfacing. A WinUI app dying before its first window shows
/// NOTHING to the user (worst possible UX), so every fatal startup path lands
/// here: full exception in %LOCALAPPDATA%\Echo\startup-error.log, a startup
/// phase trace in startup-trace.log, and a native MessageBox on fatal errors.
/// </summary>
internal static class StartupDiagnostics
{
    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo");

    public static string TracePath => Path.Combine(LogDirectory, "startup-trace.log");
    public static string ErrorPath => Path.Combine(LogDirectory, "startup-error.log");

    private static bool _fatalShown;

    public static void Trace(string message)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(TracePath, $"{DateTime.Now:O} [trace] {message}{Environment.NewLine}");
        }
        catch { /* diagnostics must never crash the app */ }
    }

    public static void LogError(string context, Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var sb = new StringBuilder();
            sb.AppendLine($"=== {DateTime.Now:O} [{context}] ===");
            sb.AppendLine(ex?.ToString() ?? "(no exception object)");
            sb.AppendLine();
            File.AppendAllText(ErrorPath, sb.ToString());
        }
        catch { /* diagnostics must never crash the app */ }
    }

    /// <summary>Fatal startup error: log + visible native dialog (no XAML needed).</summary>
    public static void Fatal(Exception ex)
    {
        LogError("fatal", ex);
        Trace($"FATAL: {ex.GetType().Name}: {ex.Message}");
        var headline = ex is System.Runtime.InteropServices.COMException
            ? $"{ex.GetType().Name} (HRESULT 0x{ex.HResult:X8}): {ex.Message}"
            : $"{ex.GetType().Name}: {ex.Message}";
        var dump = ex.ToString();
        if (dump.Length > 700) dump = dump[..700] + "…";
        ShowOnce(
            "ECHO FOR WINDOWS 11 non si è avviato.\n\n" +
            $"{headline}\n\n{dump}\n\n" +
            $"Dettagli completi in:\n{ErrorPath}\n(fase di avvio in: {TracePath})",
            "ECHO FOR WINDOWS 11 — errore di avvio");
    }

    /// <summary>Non-fatal runtime exception: log + dialog once, app stays alive.</summary>
    public static void ReportUnhandled(Exception ex)
    {
        LogError("unhandled", ex);
        ShowOnce(
            "Si è verificato un errore inatteso.\n\n" +
            $"{ex.GetType().Name}: {ex.Message}\n\n" +
            $"Dettagli in:\n{ErrorPath}",
            "ECHO FOR WINDOWS 11 — errore");
    }

    private static void ShowOnce(string text, string caption)
    {
        if (_fatalShown) return;
        _fatalShown = true;
        ShowMessage(text, caption);
    }

    public static void ShowMessage(string text, string caption)
    {
        try { MessageBoxW(IntPtr.Zero, text, caption, 0x10 /* MB_ICONERROR */); }
        catch { /* no UI available: the log file remains the evidence */ }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
