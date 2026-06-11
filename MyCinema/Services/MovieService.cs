using MyCinema.Models;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text.Json;

namespace MyCinema.Services
{
    public class MovieService : IMovieService
    {
        private const string ApiKey = "d0bfd79096ec04eac223bf879137b38d";
        private const string BaseUrl = "https://api.themoviedb.org/3";
        private readonly HttpClient _httpClient;
        private readonly JsonSerializerOptions _options;

        public MovieService()
        {
            _httpClient = new HttpClient();
            _options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        }

        public async Task<List<Movie>> GetPopularMoviesAsync()
        {
            try
            {
                string url = $"{BaseUrl}/movie/popular?api_key={ApiKey}&language=es-ES&page=1";
                var stream = await _httpClient.GetStreamAsync(url);
                var result = await JsonSerializer.DeserializeAsync<MovieResponse>(stream, _options);
                return result?.Results ?? new List<Movie>();
            }
            catch { return new List<Movie>(); }
        }

        public async Task<List<Movie>> SearchMoviesAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<Movie>();
            try
            {
                string url = $"{BaseUrl}/search/movie?api_key={ApiKey}&language=es-ES&query={query}";
                var stream = await _httpClient.GetStreamAsync(url);
                var result = await JsonSerializer.DeserializeAsync<MovieResponse>(stream, _options);
                return result?.Results ?? new List<Movie>();
            }
            catch { return new List<Movie>(); }
        }
    }

    public class MovieResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("results")]
        public List<Movie> Results { get; set; }
    }
}