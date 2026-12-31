#nullable enable

using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ByteTools_Modding_Engine.Helpers
{
    internal static class ExceptionHandler
    {
        private const long MaxLogBytes = 5L * 1024 * 1024;
        private static readonly object LogLock = new();

        public static string GetLogDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ByteTools",
                "Logs");
        }

        public static string GetLogFilePath()
        {
            return Path.Combine(GetLogDirectory(), "log_file.txt");
        }

        public static void LogError(Exception ex)
        {
            if (ex is null) return;
            var sb = new StringBuilder(512);
            sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] - Exception: {ex.GetType().FullName}");
            sb.AppendLine($"Message: {ex.Message}");
            sb.AppendLine($"StackTrace: {ex.StackTrace}");
            sb.AppendLine();
            WriteLocked(sb.ToString());
        }

        public static void LogMessage(string message)
        {
            WriteLocked($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] - INFO: {message}{Environment.NewLine}");
        }

        public static void UnhandledExceptionHandler(object? sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LogError(ex);
            else if (e.ExceptionObject is not null)
                LogMessage($"Unhandled non-Exception object: {e.ExceptionObject}");
        }

        private static void WriteLocked(string text)
        {
            lock (LogLock)
            {
                try
                {
                    string dir = GetLogDirectory();
                    Directory.CreateDirectory(dir);
                    string logPath = Path.Combine(dir, "log_file.txt");

                    if (File.Exists(logPath) && new FileInfo(logPath).Length >= MaxLogBytes)
                    {
                        string prevPath = Path.Combine(dir, "log_file.prev.txt");
                        File.Move(logPath, prevPath, overwrite: true);
                    }

                    File.AppendAllText(logPath, text, Encoding.UTF8);
                }
                catch (Exception logEx)
                {
                    Debug.WriteLine("Logging failed: " + logEx.Message);
                }
            }
        }
    }
}
