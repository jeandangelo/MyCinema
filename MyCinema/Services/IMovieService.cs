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
    }
}