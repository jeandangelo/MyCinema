using System;
using System.IO;
using System.Text.Json;

namespace MyCinema.Core
{
    // Configuración local (appsettings.local.json junto al ejecutable).
    // Única autoridad de rutas y secretos: nada de esto vive en el código.
    // La API key de TMDB va AQUÍ; el archivo está en .gitignore.
    public static class AppConfig
    {
        private const string Placeholder = "TU_API_KEY_DE_TMDB_AQUI";

        // Respaldo para instalaciones que aún no declaran "movies_root".
        // No es un valor de negocio: es el default histórico del proyecto.
        private const string MoviesRootPorDefecto = @"X:\Peliculas";

        public static string TmdbApiKey { get; private set; } = "";

        // Carpeta raíz de la biblioteca de video (unidad rclone).
        public static string MoviesRoot { get; private set; } = MoviesRootPorDefecto;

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

                // Ruta de la biblioteca: opcional. Si falta, se mantiene el
                // default y el escaneo simplemente no encuentra nada (la
                // ausencia de la carpeta ya se maneja en LocalLibraryService).
                if (doc.RootElement.TryGetProperty("movies_root", out var r)
                    && !string.IsNullOrWhiteSpace(r.GetString()))
                {
                    MoviesRoot = r.GetString();
                }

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
