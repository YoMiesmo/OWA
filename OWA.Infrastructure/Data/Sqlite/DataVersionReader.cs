// OWA.Infrastructure/Data/Sqlite/DataVersionReader.cs
using Microsoft.Data.Sqlite;

namespace OWA.Infrastructure.Data.Sqlite
{
    /// <summary>
    /// Lector mínimo para obtener data_version.patch_version desde la base por-locale.
    /// </summary>
    public static class DataVersionReader
    {
        public static string? TryGetPatchVersion(string dbPath)
        {
            try
            {
                using var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
                con.Open();
                using var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT patch_version FROM data_version WHERE id=1;";
                var obj = cmd.ExecuteScalar();
                return obj?.ToString();
            }
            catch
            {
                return null;
            }
        }
    }
}
