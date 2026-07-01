using SQLite;

namespace MyCinema.Models
{
    // Marcadores de escenas favoritas/memorables, con timestamp.
    // Pensado para alimentar el script externo de generación de reels.
    public class SceneMarker
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public int TmdbId { get; set; }

        public double TimestampSeconds { get; set; }

        public string Label { get; set; }   // ej: "Frase memorable"
        public string Tag { get; set; }     // ej: "favorita", "reel" - para filtrar luego
    }
}