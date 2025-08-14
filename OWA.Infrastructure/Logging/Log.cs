// OWA.Infrastructure/Logging/Log.cs
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace OWA.Infrastructure.Logging
{
    /// <summary>
    /// Logger de archivo con rotación por tamaño. Thread-safe. Sin dependencias externas.
    /// </summary>
    public static class Log
    {
        private static readonly object _sync = new();
        private static LogConfig _cfg = new();
        private static string _path = "";
        private static long _maxBytes = 10 * 1024 * 1024; // 10MB por defecto
        private static int _maxFiles = 5;
        private static bool _enabled = false;

        /// <summary>Configura el sistema de logs. Idempotente; se puede llamar varias veces.</summary>
        public static void Configure(LogConfig config)
        {
            lock (_sync)
            {
                _cfg = config ?? new LogConfig();
                _enabled = _cfg.Enabled && !string.IsNullOrWhiteSpace(_cfg.FilePath);
                _path = _cfg.FilePath ?? "";
                _maxFiles = Math.Max(1, _cfg.MaxFiles);
                _maxBytes = _cfg.MaxBytes;

                if (_enabled)
                {
                    var dir = Path.GetDirectoryName(_path);
                    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                    // prueba de escritura/rotación perezosa (en primer Write)
                }
            }
        }

        public static IDisposable Scope(string name)
            => new LogScope(name);

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message) => Write("ERROR", message);
        public static void Debug(string message) => Write("DEBUG", message);

        public static void Exception(Exception ex, string? message = null)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(message)) sb.AppendLine(message);
            sb.AppendLine(ex.GetType().FullName ?? "Exception");
            sb.AppendLine(ex.Message);
            sb.AppendLine(ex.StackTrace ?? "(sin stack)");
            Write("ERROR", sb.ToString().TrimEnd());
        }

        private static void Write(string level, string message)
        {
            if (!_enabled) return;
            var ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var line = $"[{ts}][{level}] {message}{Environment.NewLine}";

            lock (_sync)
            {
                try
                {
                    RotateIfNeeded_NoLock();
                    File.AppendAllText(_path, line, Encoding.UTF8);
                }
                catch
                {
                    // Silenciar errores de logging para no interferir en la app.
                }
            }
        }

        private static void RotateIfNeeded_NoLock()
        {
            try
            {
                var fi = new FileInfo(_path);
                if (fi.Exists && fi.Length >= _maxBytes)
                {
                    // Desplaza: .(max-1) -> .max ; .1 -> .2 ; base -> .1
                    for (int i = _maxFiles - 1; i >= 1; i--)
                    {
                        var src = $"{_path}.{i}";
                        var dst = $"{_path}.{i + 1}";
                        if (File.Exists(dst)) File.Delete(dst);
                        if (File.Exists(src)) File.Move(src, dst);
                    }
                    var first = $"{_path}.1";
                    if (File.Exists(first)) File.Delete(first);
                    File.Move(_path, first);
                }
            }
            catch
            {
                // No romper por fallos de rotación.
            }
        }

        private sealed class LogScope : IDisposable
        {
            private readonly string _name;
            private readonly Stopwatch _sw;

            public LogScope(string name)
            {
                _name = name;
                _sw = Stopwatch.StartNew();
                Write("INFO", $"BEGIN: {_name}");
            }

            public void Dispose()
            {
                _sw.Stop();
                Write("INFO", $"END: {_name} (t={_sw.ElapsedMilliseconds}ms)");
            }
        }
    }
}
