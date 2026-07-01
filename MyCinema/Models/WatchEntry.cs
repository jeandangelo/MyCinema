using SQLite;
using System;

namespace MyCinema.Models
{
    // Cada vez que el usuario "marca como vista" una película, se crea un registro.
    // Permite llevar un diario de visualizaciones (una película puede verse varias veces).
    public class WatchEntry
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public int TmdbId { get; set; }

        public DateTime WatchedAt { get; set; }
    }
}