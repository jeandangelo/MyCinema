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

        // A5: géneros (es-ES), keywords, idioma original y título para reels.
        public async Task<MovieMetadata> GetMovieMetadataAsync(int movieId)
        {
            try
            {
                string url = $"{BaseUrl}/movie/{movieId}?api_key={ApiKey}"
                             + "&language=es-ES&append_to_response=keywords";
                var stream = await _httpClient.GetStreamAsync(url);
                var d = await JsonSerializer.DeserializeAsync<MovieDetailResponse>(stream, _options);
                if (d == null) return null;

                var meta = new MovieMetadata
                {
                    Genres = (d.Genres ?? new()).ConvertAll(g => g.Name),
                    Keywords = (d.Keywords?.Keywords ?? new()).ConvertAll(k => k.Name),
                    OriginalLanguage = d.OriginalLanguage,
                    ReelTitle = EsLatino(d.OriginalTitle) ? d.OriginalTitle : null,
                };

                // Título original no latino (p.ej. 霍元甲): usamos el inglés.
                if (string.IsNullOrEmpty(meta.ReelTitle))
                {
                    string en = await TituloEnAsync(movieId);
                    meta.ReelTitle = !string.IsNullOrWhiteSpace(en) ? en
                                     : (d.OriginalTitle ?? d.Title);
                }
                return meta;
            }
            catch { return null; }
        }

        private async Task<string> TituloEnAsync(int movieId)
        {
            try
            {
                string url = $"{BaseUrl}/movie/{movieId}?api_key={ApiKey}&language=en-US";
                var stream = await _httpClient.GetStreamAsync(url);
                var d = await JsonSerializer.DeserializeAsync<MovieDetailResponse>(stream, _options);
                return d?.Title;
            }
            catch { return null; }
        }

        // Alfabeto latino: sin letras fuera del rango latino (CJK, cirílico,
        // árabe, griego...). Permite acentos (español/francés) y signos.
        private static bool EsLatino(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            foreach (char c in s)
                if (char.IsLetter(c) && c > 'ɏ') return false;
            return true;
        }
    }

    public class MovieDetailResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("title")]
        public string Title { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("original_title")]
        public string OriginalTitle { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("original_language")]
        public string OriginalLanguage { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("genres")]
        public List<GenreDto> Genres { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("keywords")]
        public KeywordsDto Keywords { get; set; }
    }

    public class GenreDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; }
    }

    public class KeywordsDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("keywords")]
        public List<GenreDto> Keywords { get; set; }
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