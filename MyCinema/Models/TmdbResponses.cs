using System.Collections.Generic;
using System.Text.Json.Serialization; // Necesario para entender el JSON de la API

namespace MyCinema.Models
{
    // 1. La "Caja Grande" que trae la lista de resultados
    public class TmdbMovieResponse
    {
        [JsonPropertyName("results")]
        public List<TmdbMovieResult> Results { get; set; }
    }

    // 2. El molde de CADA película tal cual viene de la API
    public class TmdbMovieResult
    {
        [JsonPropertyName("id")] // <--- ESTO ES NUEVO
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }

        [JsonPropertyName("poster_path")]
        public string PosterPath { get; set; }

        [JsonPropertyName("release_date")]
        public string ReleaseDate { get; set; }

        [JsonPropertyName("vote_average")]
        public double VoteAverage { get; set; }

        [JsonPropertyName("overview")]
        public string Overview { get; set; }
    }
}