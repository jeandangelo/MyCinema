using SQLite;
using System;

namespace MyCinema.Models
{
    public class LocalMovie
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public int TmdbId { get; set; } // ID de la peli en internet

        public string Title { get; set; }
        public string ImageUrl { get; set; }
        public string Genre { get; set; }
        public string Year { get; set; }
        public string Rating { get; set; }
        public string Overview { get; set; }

        // ESTADOS
        public bool IsWatchlist { get; set; }
        public bool IsWatched { get; set; }
        public bool IsFavorite { get; set; }

        // ARCHIVO Y PROGRESO
        public bool IsDownloaded { get; set; }
        public string FilePath { get; set; }

        // ⭐️ AQUÍ GUARDAMOS EL MINUTO
        public double ProgressSeconds { get; set; }

        public DateTime AddedAt { get; set; }

        // Última vez que se REPRODUJO. Ni AddedAt (cuándo se agregó a la
        // biblioteca) ni WatchEntry (diario de películas terminadas) responden
        // "¿cuál toqué hace un rato?", que es lo que debe ordenar "Continuar
        // viendo". La columna la comparte MyCinemaServer (SCHEMA_DB.md, v2).
        public DateTime? LastPlayedAt { get; set; }

        // --- MODO LETTERBOXD ---
        public double? UserRating { get; set; }   // 0.5 - 5.0
        public string ReviewText { get; set; }
    }
}