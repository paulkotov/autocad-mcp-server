using System.IO;

namespace AutoCADConnector.Utils
{
    public static class Logger
    {
        private static readonly object Gate = new object();

        public static void Info(string message) => Write("INFO", message, null);
        public static void Warn(string message) => Write("WARN", message, null);
        public static void Error(string message, Exception ex = null) => Write("ERROR", message, ex);

        private static void Write(string level, string message, Exception ex)
        {
            try
            {
                var path = Path.Combine(PathManager.GetLogsDirectoryPath(), "connector.log");
                var line = DateTime.Now.ToString("s") + " " + level + " " + message;
                if (ex != null)
                {
                    line += " " + ex;
                }

                lock (Gate)
                {
                    File.AppendAllText(path, line + Environment.NewLine);
                }
            }
            catch
            {
                // Logging must not take down the AutoCAD session.
            }
        }
    }
}
