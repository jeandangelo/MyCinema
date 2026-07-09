using MyCinema.Models;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text.Json;

namespace MyCinema.Services
{
    public class MovieService : IMovieService
    {
        // La key vive en appsettings.local.json (App.OnStartup valida que
        // exista antes de llegar acá); jamás hardcodeada en el código.
        private static string ApiKey => Core.AppConfig.TmdbApiKey;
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

        // Director desde los créditos de TMDB (para el JSON del banco de escenas).
        public async Task<string> GetDirectorAsync(int movieId)
        {
            try
            {
                string url = $"{BaseUrl}/movie/{movieId}/credits?api_key={ApiKey}";
                var stream = await _httpClient.GetStreamAsync(url);
                var result = await JsonSerializer.DeserializeAsync<CreditsResponse>(stream, _options);
                foreach (var c in result?.Crew ?? new List<CrewMember>())
                    if (c.Job == "Director") return c.Name;
                return "";
            }
            catch { return ""; }
        }
    }

    public class CreditsResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("crew")]
        public List<CrewMember> Crew { get; set; }
    }

    public class CrewMember
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("job")]
        public string Job { get; set; }
    }

    public class MovieResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("results")]
        public List<Movie> Results { get; set; }
    }
}