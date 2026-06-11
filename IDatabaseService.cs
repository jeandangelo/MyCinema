using System.Collections.Generic;
using System.Threading.Tasks;
using MyCinema.Models;

namespace MyCinema.Services
{
    public interface IDatabaseService
    {
        Task<LocalMovie> GetMovieByTmdbIdAsync(int tmdbId);
        Task<List<LocalMovie>> GetWatchlistAsync();
        Task<List<LocalMovie>> GetLibraryAsync();
        Task SaveMovieAsync(LocalMovie movie);
        Task<LocalMovie> GetMovieAsync(int id);

        // Añadido: actualiza el vínculo de un movie en la base de datos
        Task UpdateMovieLinkAsync(int id, string driveFileId, string webContentLink);
    }
}