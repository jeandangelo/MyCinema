using System.Collections.Generic;
using System.Threading.Tasks;
using MyCinema.Models;

namespace MyCinema.Services
{
    public interface IDatabaseService
    {
        Task<LocalMovie> GetMovieByTmdbIdAsync(int tmdbId);
        Task<List<LocalMovie>> GetWatchlistAsync();
        Task<List<LocalMovie>> GetLibraryAsync();   // "lo que tengo" (FilePath != null)
        Task<List<LocalMovie>> GetWatchedAsync();   // "lo que vi" (IsWatched) — diario
        Task SaveMovieAsync(LocalMovie movie);
        Task<LocalMovie> GetMovieAsync(int id);

        // Vincula un archivo de video local (ruta de rclone) a una película
        Task UpdateMovieLinkAsync(int tmdbId, string localFilePath);

        // Guarda el progreso de reproducción ("continuar viendo")
        Task SaveProgressAsync(int tmdbId, double seconds);

        // --- MODO LETTERBOXD ---

        // Guarda/actualiza la calificación y reseña personal
        Task SetRatingAndReviewAsync(int tmdbId, double? userRating, string reviewText);

        // Solo la calificación (no toca la reseña existente)
        Task SetRatingAsync(int tmdbId, double? userRating);

        // Marca como vista y registra la fecha en el diario (WatchEntry)
        Task MarkAsWatchedAsync(int tmdbId);

        // Solo la reseña (no toca la nota). Vacía = sin reseña (NULL).
        Task SetReviewAsync(int tmdbId, string reviewText);

        // Devuelve el historial de visualizaciones de una película
        Task<List<WatchEntry>> GetWatchHistoryAsync(int tmdbId);

        // Marcadores de escena (para el automatizador de reels)
        Task AddSceneMarkerAsync(SceneMarker marker);
        Task<List<SceneMarker>> GetSceneMarkersAsync(int tmdbId);
        // Guarda/actualiza SOLO la metadata visible (título, póster, etc.)
        // sin pisar flags de usuario ni progreso.
        Task SaveMovieMetadataAsync(Movie movie);

        // Agrega o quita de "Mi Lista"
        Task SetWatchlistAsync(Movie movie, bool isInWatchlist);
        Task<bool> IsInWatchlistAsync(int tmdbId);

        // "Continuar viendo": con progreso y sin terminar
        Task<List<LocalMovie>> GetContinueWatchingAsync();

        // --- PERFILES DE USUARIO ---
        Task<List<UserProfile>> GetProfilesAsync();
        Task<UserProfile> GetProfileByUsernameAsync(string username);
        Task CreateProfileAsync(UserProfile profile);
    }
}