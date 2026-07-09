using System;
using System.IO;
using System.Text.Json;

namespace MyCinema.Core
{
    // Configuración local (appsettings.local.json junto al ejecutable).
    // La API key de TMDB vive AQUÍ, nunca en el código: el historial de Git
    // contiene la key vieja y por eso este repo permanece privado.
    public static class AppConfig
    {
        private const string Placeholder = "TU_API_KEY_DE_TMDB_AQUI";

        public static string TmdbApiKey { get; private set; } = "";

        // Devuelve null si la configuración está completa; si no, un mensaje
        // claro con los pasos para crear el archivo local.
        public static string Cargar()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");

            if (!File.Exists(path))
                return "Falta el archivo de configuración local:\n" +
                       $"{path}\n\n" +
                       "Copia appsettings.example.json como appsettings.local.json " +
                       "(en la carpeta del proyecto) y pega tu API key de TMDB " +
                       "(themoviedb.org → Settings → API).";

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("tmdb_api_key", out var p)
                    && !string.IsNullOrWhiteSpace(p.GetString())
                    && p.GetString() != Placeholder)
                {
                    TmdbApiKey = p.GetString();
                    return null;
                }
                return "appsettings.local.json existe pero 'tmdb_api_key' está " +
                       "vacía o sigue con el placeholder. Pega tu API key de TMDB.";
            }
            catch (Exception ex)
            {
                return $"appsettings.local.json no es un JSON válido:\n{ex.Message}";
            }
        }
    }
}
