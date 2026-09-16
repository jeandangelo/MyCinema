using MyCinema.Models;

namespace MyCinema.ViewModels
{
    // Fila de escena para los paneles (sección Escenas de MovieDetail y
    // vista global del banco). Solo presentación: las acciones viven en
    // el ViewModel dueño de la lista (commands con CommandParameter).
    public class SceneListItem
    {
        public int TmdbId { get; init; }
        public string MovieTitle { get; init; }   // visible solo en la vista global
        public string FilePath { get; init; }     // ruta del archivo según el banco
        public SceneBankScene Scene { get; init; }

        // Metadata de la PELÍCULA dueña de la escena: la vista global filtra
        // por ella ("las que vi en agosto") sin anotar cada escena a mano.
        public string WatchedAt { get; init; }    // "yyyy-MM-dd" o null
        public double Rating { get; init; }

        // "yyyy-MM" para agrupar por mes de visualización; null si no hay fecha.
        public string Periodo => WatchedAt != null && WatchedAt.Length >= 7
            ? WatchedAt.Substring(0, 7) : null;
        public string FechaDisplay => string.IsNullOrEmpty(WatchedAt) ? "sin fecha" : WatchedAt;
        public string RatingDisplay => Rating > 0 ? $"★ {Rating:0.#}" : "";

        public string Rango => $"{Scene.In} → {Scene.Out}";
        public bool SinEtiquetar => Scene.Tags.Count == 0;
        public string TagsDisplay => string.Join("  ·  ", Scene.Tags);
        public string MoodDisplay => Scene.Mood ?? "";
        public string IntensidadDisplay => $"🔥 {Scene.Intensity}";
        public string NotaDisplay => Scene.Note ?? "";
        public bool EsIntro => Scene.IntroCandidate;
    }
}
