using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MyCinema.Models
{
    // ============================================================
    // Espejo C# del contrato de datos SCHEMA.md (CineReel ⇄ MyCinema).
    // schema_version 1. Cualquier cambio aquí sube la versión y se
    // refleja en cinereel/models.py y en SCHEMA.md de ambos repos.
    // ============================================================

    // scenes/<tmdb_id>.json — lo escribe MyCinema, lo lee CineReel.
    public class SceneBankFile
    {
        [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 1;
        [JsonPropertyName("tmdb_id")] public int TmdbId { get; set; }
        [JsonPropertyName("title")] public string Title { get; set; }
        [JsonPropertyName("director")] public string Director { get; set; }
        [JsonPropertyName("year")] public int Year { get; set; }
        [JsonPropertyName("file")] public string File { get; set; }          // ruta absoluta con "/"
        [JsonPropertyName("rating")] public double Rating { get; set; }      // 0.0–5.0 en pasos de 0.5
        [JsonPropertyName("watched_at")] public string WatchedAt { get; set; } // "yyyy-MM-dd" o null
        [JsonPropertyName("scenes")] public List<SceneBankScene> Scenes { get; set; } = new();
    }

    public class SceneBankScene
    {
        [JsonPropertyName("id")] public string Id { get; set; }              // "<tmdb>-NN", estable
        [JsonPropertyName("in")] public string In { get; set; }              // HH:MM:SS.mmm
        [JsonPropertyName("out")] public string Out { get; set; }
        [JsonPropertyName("tags")] public List<string> Tags { get; set; } = new();
        [JsonPropertyName("mood")] public string Mood { get; set; }
        [JsonPropertyName("intensity")] public int Intensity { get; set; } = 3;
        [JsonPropertyName("note")] public string Note { get; set; }
        [JsonPropertyName("intro_candidate")] public bool IntroCandidate { get; set; }
        [JsonPropertyName("look_override")] public string LookOverride { get; set; }
        [JsonPropertyName("audio_peak")] public bool AudioPeak { get; set; }
    }

    // movies.json — índice regenerado en cada escritura.
    public class MoviesIndexFile
    {
        [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 1;
        [JsonPropertyName("movies")] public List<MoviesIndexEntry> Movies { get; set; } = new();
    }

    public class MoviesIndexEntry
    {
        [JsonPropertyName("tmdb_id")] public int TmdbId { get; set; }
        [JsonPropertyName("title")] public string Title { get; set; }
        [JsonPropertyName("year")] public int Year { get; set; }
        [JsonPropertyName("director")] public string Director { get; set; }
        [JsonPropertyName("rating")] public double Rating { get; set; }
        [JsonPropertyName("watched_at")] public string WatchedAt { get; set; }
        [JsonPropertyName("scene_count")] public int SceneCount { get; set; }
        [JsonPropertyName("file")] public string File { get; set; }
    }

    // tags.json — vocabulario canónico compartido, agrupado desde
    // schema_version 2 (funcion / contenido / estetica). Los grupos son
    // información real: reducen la fricción de categorizar. Los tags dentro
    // de las escenas siguen siendo una lista plana; solo cambia el vocabulario.
    public class TagsFile
    {
        [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 2;

        [JsonPropertyName("groups")]
        public Dictionary<string, List<string>> Groups { get; set; } = new();

        // Solo para LEER archivos v1 (lista plana) y migrarlos; nunca se escribe.
        [JsonPropertyName("tags")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string> TagsV1 { get; set; }
    }

    // Campos editables de una escena existente (Panel de Escenas / diálogo
    // en modo edición). DTO interno de la app, no es contrato del banco.
    // UpdateSceneAsync solo aplica el enriquecimiento; si el diálogo ajustó
    // el rango, NuevoIn/NuevoOut viajan aparte hacia UpdateSceneTimingAsync.
    public class SceneEdit
    {
        public List<string> Tags { get; set; } = new();
        public string Mood { get; set; }
        public int Intensity { get; set; } = 3;
        public string Note { get; set; }
        public bool IntroCandidate { get; set; }
        public string LookOverride { get; set; }
        public TimeSpan? NuevoIn { get; set; }
        public TimeSpan? NuevoOut { get; set; }
    }

    // Borrador que el diálogo del reproductor entrega al servicio.
    public class SceneDraft
    {
        public int TmdbId { get; set; }
        public string Title { get; set; }
        public string Director { get; set; }
        public int Year { get; set; }
        public string FilePath { get; set; }
        public double Rating { get; set; }
        public DateTime? WatchedAt { get; set; }
        public TimeSpan In { get; set; }
        public TimeSpan Out { get; set; }
        public List<string> Tags { get; set; } = new();
        public string Mood { get; set; }
        public int Intensity { get; set; } = 3;
        public string Note { get; set; }
        public bool IntroCandidate { get; set; }
    }
}
