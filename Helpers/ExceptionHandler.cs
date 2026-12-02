#nullable enable

using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine.Helpers
{
    internal static class ExceptionHandler
    {
        public static string GetLogFilePath()
        {
            string baseDir = Application.StartupPath;
            string subDir = Path.Combine(baseDir, "User", "Logs");
            string logFilePath = Path.Combine(subDir, "log_file.txt");
            Directory.CreateDirectory(subDir);
            return logFilePath;
        }

        public static void LogError(Exception ex)
        {
            try
            {
                string logFilePath = GetLogFilePath();
                using var writer = new StreamWriter(logFilePath, true);
                writer.WriteLine($"[{DateTime.Now}] - Exception: {ex.GetType().FullName}");
                writer.WriteLine($"Message: {ex.Message}");
                writer.WriteLine($"StackTrace: {ex.StackTrace}");
                writer.WriteLine();
            }
            catch (Exception logEx)
            {
                Debug.WriteLine("Error logging failed: " + logEx.Message);
            }
        }

        public static void LogMessage(string message)
        {
            try
            {
                string logFilePath = GetLogFilePath();
                string logEntry = $"[{DateTime.Now}] - INFO: {message}";
                using var writer = new StreamWriter(logFilePath, true);
                writer.WriteLine(logEntry);
            }
            catch (Exception logEx)
            {
                Debug.WriteLine("Message logging failed: " + logEx.Message);
            }
        }

        public static void UnhandledExceptionHandler(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                LogError(ex);
            }
        }
    }
}