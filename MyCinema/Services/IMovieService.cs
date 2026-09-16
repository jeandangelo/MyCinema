using MyCinema.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface IMovieService
    {
        Task<List<Movie>> GetPopularMoviesAsync();
        Task<List<Movie>> SearchMoviesAsync(string query);
        Task<string> GetDirectorAsync(int movieId);
        // A5: géneros, keywords, idioma original y título para reels (original,
        // o inglés si el original no es alfabeto latino). null si TMDB falla.
        Task<MovieMetadata> GetMovieMetadataAsync(int movieId);
    }
}