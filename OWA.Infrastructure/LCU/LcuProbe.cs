// OWA.Infrastructure/LCU/LcuProbe.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace OWA.Infrastructure.LCU
{
    public static class LcuProbe
    {
        public sealed record LockfileInfo(string ProcessName, int Pid, int Port, string Token, string Protocol);

        /// <summary>
        /// Intenta leer el lockfile del LCU. Si se indica installDir, se prioriza esa ruta.
        /// Apertura con FileShare.ReadWrite|Delete para evitar el error "being used by another process".
        /// Incluye pequeños reintentos para tolerar escrituras concurrentes.
        /// </summary>
        public static bool TryReadLockfile(out LockfileInfo? info, string? installDir = null)
        {
            info = null;

            try
            {
                foreach (var candidate in EnumerateCandidateLockfiles(installDir))
                {
                    var raw = TryReadAllTextWithSharing(candidate, attempts: 6, delayMs: 50);
                    if (raw is null) continue;

                    var parts = raw.Trim().Split(':');
                    if (parts.Length != 5) continue;

                    if (!int.TryParse(parts[1], out var pid)) continue;
                    if (!int.TryParse(parts[2], out var port)) continue;

                    var token = parts[3];
                    var protocol = parts[4];

                    if (pid <= 0 || port <= 0 || string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(protocol))
                        continue;

                    info = new LockfileInfo(parts[0], pid, port, token, protocol);
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Devuelve la ruta completa del archivo lockfile si existe (según installDir y autodetecciones).
        /// </summary>
        public static bool TryResolveLockfilePath(out string? lockfileFullPath, string? installDir = null)
        {
            lockfileFullPath = null;
            try
            {
                foreach (var candidate in EnumerateCandidateLockfiles(installDir))
                {
                    if (File.Exists(candidate))
                    {
                        lockfileFullPath = candidate;
                        return true;
                    }
                }
                return false;
            }
            catch { return false; }
        }

        private static IEnumerable<string> EnumerateCandidateLockfiles(string? installDir)
        {
            // 1) Ruta proporcionada por el usuario
            if (!string.IsNullOrWhiteSpace(installDir))
            {
                var trimmed = installDir.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(Path.GetFileName(trimmed), "lockfile", StringComparison.OrdinalIgnoreCase) && File.Exists(trimmed))
                    yield return trimmed;
                else
                    yield return Path.Combine(trimmed, "lockfile");
            }

            // 2) Rutas por defecto (orden definido en MASTERDOC 5.6)
            yield return @"C:\Riot Games\League of Legends\lockfile";

            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrWhiteSpace(pf))
                yield return Path.Combine(pf, "Riot Games", "League of Legends", "lockfile");

            var pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrWhiteSpace(pfx86))
                yield return Path.Combine(pfx86, "Riot Games", "League of Legends", "lockfile");
        }

        /// <summary>
        /// Lee el archivo permitiendo que otro proceso lo tenga abierto (compartición de lectura/escritura).
        /// Reintenta ante IOException/UnauthorizedAccessException.
        /// </summary>
        private static string? TryReadAllTextWithSharing(string path, int attempts, int delayMs)
        {
            for (int i = 0; i < attempts; i++)
            {
                try
                {
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var sr = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                    return sr.ReadToEnd();
                }
                catch (IOException) { /* backoff */ }
                catch (UnauthorizedAccessException) { /* backoff */ }
                try { Thread.Sleep(delayMs); } catch { }
            }
            return null;
        }
    }
}
