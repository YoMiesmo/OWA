// OWA.Infrastructure/Logging/LogConfig.cs
using System;

namespace OWA.Infrastructure.Logging
{
    /// <summary>
    /// Configuración de logging en archivo.
    /// </summary>
    public sealed class LogConfig
    {
        /// <summary>Habilitar/deshabilitar logs.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>Ruta absoluta al archivo de log principal (p. ej. C:\...\OWA.log).</summary>
        public string FilePath { get; init; } = "";

        /// <summary>Número máximo de archivos históricos a conservar (rotación).</summary>
        public int MaxFiles { get; init; } = 5;

        /// <summary>Tamaño máximo del archivo principal en MB antes de rotar.</summary>
        public int MaxSizeMB { get; init; } = 10;

        internal long MaxBytes => Math.Max(1, MaxSizeMB) * 1024L * 1024L;
    }
}
