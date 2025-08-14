// OWA.App/Resources/I18n.cs
using System.Globalization;
using System.Reflection;
using System.Resources;

namespace OWA.App.Resources
{
    /// <summary>
    /// Acceso sencillo a recursos .resx (base: OWA.App.Resx.Strings).
    /// </summary>
    public static class I18n
    {
        private static readonly ResourceManager Rm =
            new("OWA.App.Resx.Strings", Assembly.GetExecutingAssembly());

        public static string T(string key) =>
            Rm.GetString(key, CultureInfo.CurrentUICulture) ?? key;

        public static string T(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentUICulture, T(key), args);
    }
}
