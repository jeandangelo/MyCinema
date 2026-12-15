using MyCinema.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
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

        public async Task<List<Movie>> SearchMoviesAsync(string query, int? year = null)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<Movie>();
            try
            {
                // EscapeDataString: sin esto, un título con "&" o "#" ("Fast & Furious")
                // cortaba la URL y TMDB buscaba otra cosa.
                string url = $"{BaseUrl}/search/movie?api_key={ApiKey}&language=es-ES"
                             + $"&query={Uri.EscapeDataString(query.Trim())}";
                if (year is >= 1888 and <= 2100) url += $"&year={year}";
                var stream = await _httpClient.GetStreamAsync(url);
                var result = await JsonSerializer.DeserializeAsync<MovieResponse>(stream, _options);
                return result?.Results ?? new List<Movie>();
            }
            catch { return new List<Movie>(); }
        }

        // ── Ficha: fondo, reparto, tráiler y "si te gusta, mira también" ─────
        // Caché en memoria (el servicio es singleton): volver a una ficha ya
        // vista no vuelve a pedirla. Solo se guardan los aciertos, para que un
        // fallo de red no quede pegado.
        private readonly ConcurrentDictionary<int, FichaPelicula> _fichas = new();

        public async Task<FichaPelicula> GetFichaAsync(int movieId)
        {
            if (_fichas.TryGetValue(movieId, out var guardada)) return guardada;
            try
            {
                // UNA llamada en vez de cuatro. include_video_language: TMDB
                // filtra los videos por el idioma pedido; sin "en" casi nunca
                // hay tráiler.
                string url = $"{BaseUrl}/movie/{movieId}?api_key={ApiKey}&language=es-ES"
                             + "&append_to_response=credits,videos,recommendations"
                             + "&include_video_language=es,en";
                var stream = await _httpClient.GetStreamAsync(url);
                var d = await JsonSerializer.DeserializeAsync<FichaResponse>(stream, _options);
                if (d == null) return null;

                var ficha = new FichaPelicula
                {
                    BackdropUrl = Imagen("w1280", d.BackdropPath),
                    Tagline = string.IsNullOrWhiteSpace(d.Tagline) ? null : d.Tagline,
                    Meta = ArmarMeta(d),
                    Direccion = ArmarDireccion(d.Credits?.Crew),
                    TrailerUrl = ElegirTrailer(d.Videos?.Results),
                    Reparto = (d.Credits?.Cast ?? new())
                        .OrderBy(c => c.Order).Take(12)
                        .Select(c => new Persona
                        {
                            Nombre = c.Name,
                            Personaje = c.Character,
                            FotoUrl = Imagen("w185", c.ProfilePath),
                        }).ToList(),
                    // Sin póster la tarjeta queda vacía: mejor no mostrarla.
                    Recomendaciones = (d.Recommendations?.Results ?? new())
                        .Where(m => !string.IsNullOrEmpty(m.PosterPath))
                        .Take(12).ToList(),
                };
                _fichas[movieId] = ficha;
                return ficha;
            }
            catch { return null; }
        }

        private static string Imagen(string tamano, string ruta) =>
            string.IsNullOrEmpty(ruta) ? null : $"https://image.tmdb.org/t/p/{tamano}{ruta}";

        private static string ArmarMeta(FichaResponse d)
        {
            var partes = new List<string>();
            if (d.Runtime is > 0)
            {
                int h = d.Runtime.Value / 60, m = d.Runtime.Value % 60;
                partes.Add(h > 0 ? $"{h} h {m} min" : $"{m} min");
            }
            var generos = (d.Genres ?? new()).Select(g => g.Name).Where(n => !string.IsNullOrEmpty(n));
            if (generos.Any()) partes.Add(string.Join(", ", generos));
            if (!string.IsNullOrEmpty(d.OriginalTitle) && d.OriginalTitle != d.Title)
                partes.Insert(0, d.OriginalTitle);
            return string.Join(" · ", partes);
        }

        private static string ArmarDireccion(List<CrewMember> crew)
        {
            var directores = (crew ?? new()).Where(c => c.Job == "Director")
                                            .Select(c => c.Name).Distinct().ToList();
            return directores.Count > 0 ? $"Dirección: {string.Join(", ", directores)}" : null;
        }

        // Tráiler de YouTube, prefiriendo el doblado/subtitulado en español.
        private static string ElegirTrailer(List<VideoDto> videos)
        {
            var key = (videos ?? new())
                .Where(v => v.Site == "YouTube" && v.Type == "Trailer" && !string.IsNullOrEmpty(v.Key))
                .OrderByDescending(v => v.Iso639 == "es")
                .Select(v => v.Key)
                .FirstOrDefault();
            return key == null ? null : $"https://www.youtube.com/watch?v={Uri.EscapeDataString(key)}";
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
        [System.Text.Json.Serialization.JsonPropertyName("cast")]
        public List<CastMember> Cast { get; set; }
    }

    public class CastMember
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("character")]
        public string Character { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("profile_path")]
        public string ProfilePath { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("order")]
        public int Order { get; set; }
    }

    // /movie/{id}?append_to_response=credits,videos,recommendations
    public class FichaResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("title")]
        public string Title { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("original_title")]
        public string OriginalTitle { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("backdrop_path")]
        public string BackdropPath { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("tagline")]
        public string Tagline { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("runtime")]
        public int? Runtime { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("genres")]
        public List<GenreDto> Genres { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("credits")]
        public CreditsResponse Credits { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("videos")]
        public VideosDto Videos { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("recommendations")]
        public MovieResponse Recommendations { get; set; }
    }

    public class VideosDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("results")]
        public List<VideoDto> Results { get; set; }
    }

    public class VideoDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("key")]
        public string Key { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("site")]
        public string Site { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("type")]
        public string Type { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("iso_639_1")]
        public string Iso639 { get; set; }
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