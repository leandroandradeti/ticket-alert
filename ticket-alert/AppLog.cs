using System.Diagnostics;

namespace TicketAlert;

public static class AppLog
{
    public static void Write(Exception exception)
    {
        Write(exception.ToString());
    }

    public static void Write(string message)
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITSupportMonitor",
            "Logs",
            "app.log");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.AppendAllText(logPath, $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (IOException exception)
        {
            Trace.WriteLine($"Could not write the application log: {exception.Message}; original message: {message}");
        }
        catch (UnauthorizedAccessException exception)
        {
            Trace.WriteLine($"Could not write the application log: {exception.Message}; original message: {message}");
        }
    }
}
