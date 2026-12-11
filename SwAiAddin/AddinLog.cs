using System;
using System.IO;
using System.Text;

namespace SwAiAddin
{
    internal static class AddinLog
    {
        private static readonly object SyncRoot = new object();
        private static readonly string LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwAiAddin");

        private static readonly string LogPath = Path.Combine(LogDirectory, "addin.log");

        public static void Write(string message)
        {
            Append("INFO", message);
        }

        public static void Error(string message, Exception exception)
        {
            Append("ERROR", message + " | " + exception);
        }

        private static void Append(string level, string message)
        {
            try
            {
                lock (SyncRoot)
                {
                    Directory.CreateDirectory(LogDirectory);
                    var line = string.Format(
                        "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}{3}",
                        DateTime.Now,
                        level,
                        message,
                        Environment.NewLine);
                    File.AppendAllText(LogPath, line, Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Addin log write failed: " + ex);
            }
        }
    }
}
