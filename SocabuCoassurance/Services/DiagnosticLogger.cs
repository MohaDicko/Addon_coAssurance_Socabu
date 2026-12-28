using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Socabu.Coassurance.Services
{
    /// <summary>
    /// Dispositif centralisé de diagnostic pour les tests RDP :
    /// trace les lenteurs (Stopwatch), les anomalies (WARN) et les erreurs (ERROR)
    /// dans un fichier journal quotidien + sortie Debug/Console.
    /// </summary>
    internal static class DiagnosticLogger
    {
        private static readonly object Sync = new object();

        public static string LogDirectory { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SocabuCoassurance",
            "Logs");

        public static string CurrentLogFile => Path.Combine(
            LogDirectory,
            $"coassurance_{DateTime.Now:yyyy-MM-dd}.log");

        public static void Info(string source, string message)
            => Write("INFO", source, message);

        public static void Warn(string source, string message)
            => Write("WARN", source, message);

        public static void Error(string source, string message, Exception ex = null)
        {
            var sb = new StringBuilder(message ?? string.Empty);
            if (ex != null)
            {
                sb.Append(" | Exception: ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
                if (ex.InnerException != null)
                    sb.Append(" | Inner: ").Append(ex.InnerException.Message);
                sb.AppendLine().Append(ex.StackTrace);
            }
            Write("ERROR", source, sb.ToString());
        }

        public static IDisposable Measure(string source, string operation, long slowThresholdMs = 500, bool onlyLogSlow = false)
        {
            return new PerfScope(source, operation, slowThresholdMs, onlyLogSlow);
        }

        private static void Write(string level, string source, string message)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level,-5}] [{source}] {message}";
            Debug.WriteLine(line);
            Console.WriteLine(line);

            try
            {
                lock (Sync)
                {
                    if (!Directory.Exists(LogDirectory))
                        Directory.CreateDirectory(LogDirectory);
                    File.AppendAllText(CurrentLogFile, line + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch
            {
                // Ne jamais bloquer l'add-on si le système de fichiers est temporairement verrouillé
            }
        }

        private sealed class PerfScope : IDisposable
        {
            private readonly string _source;
            private readonly string _operation;
            private readonly long _slowThresholdMs;
            private readonly bool _onlyLogSlow;
            private readonly Stopwatch _sw;

            public PerfScope(string source, string operation, long slowThresholdMs, bool onlyLogSlow)
            {
                _source = source;
                _operation = operation;
                _slowThresholdMs = slowThresholdMs;
                _onlyLogSlow = onlyLogSlow;
                _sw = Stopwatch.StartNew();
            }

            public void Dispose()
            {
                _sw.Stop();
                long ms = _sw.ElapsedMilliseconds;
                if (ms >= _slowThresholdMs)
                    Write("SLOW", _source, $"{_operation} terminé en {ms} ms (seuil {_slowThresholdMs} ms)");
                else if (!_onlyLogSlow)
                    Write("PERF", _source, $"{_operation} : {ms} ms");
            }
        }
    }
}
