using MyCinema.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface IMovieService
    {
        Task<List<Movie>> GetPopularMoviesAsync();
        // year (opcional) acota la búsqueda; la vista Agregar lo saca del nombre del archivo.
        Task<List<Movie>> SearchMoviesAsync(string query, int? year = null);
        // Ficha completa: fondo, reparto, tráiler y recomendaciones. null si TMDB falla.
        Task<FichaPelicula> GetFichaAsync(int movieId);
        Task<string> GetDirectorAsync(int movieId);
        // A5: géneros, keywords, idioma original y título para reels (original,
        // o inglés si el original no es alfabeto latino). null si TMDB falla.
        Task<MovieMetadata> GetMovieMetadataAsync(int movieId);
    }
}