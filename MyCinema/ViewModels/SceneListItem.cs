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

        public string Rango => $"{Scene.In} → {Scene.Out}";
        public bool SinEtiquetar => Scene.Tags.Count == 0;
        public string TagsDisplay => string.Join("  ·  ", Scene.Tags);
        public string MoodDisplay => Scene.Mood ?? "";
        public string IntensidadDisplay => $"🔥 {Scene.Intensity}";
        public string NotaDisplay => Scene.Note ?? "";
        public bool EsIntro => Scene.IntroCandidate;
    }
}
