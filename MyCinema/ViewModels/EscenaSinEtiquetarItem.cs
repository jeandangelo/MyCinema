using MyCinema.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MyCinema.ViewModels
{
    // Tarjeta editable de una escena sin etiquetar (C4). Los cinco campos que
    // define el contrato: tags, mood, intensidad 1-5, nota, intro_candidate.
    public class EscenaSinEtiquetarItem : ViewModelBase
    {
        public int TmdbId { get; init; }
        public string SceneId { get; init; }
        public string MovieTitle { get; init; }
        public string FilePath { get; init; }
        public System.TimeSpan InTime { get; init; }
        public string Rango { get; init; }

        // Mes en que se vio la película ("2026-08") o null si no tiene fecha.
        // Lo usa el filtro "Vistas en" del Etiquetador, igual que el Banco.
        public string Periodo { get; init; }

        // Vocabulario CERRADO (A6): la fuente del autocomplete; nunca texto libre.
        private readonly HashSet<string> _vocabulario;
        public IReadOnlyList<string> Vocabulario { get; }

        public ObservableCollection<string> Tags { get; } = new();

        private string _thumbnailPath;
        public string ThumbnailPath { get => _thumbnailPath; set => SetProperty(ref _thumbnailPath, value); }

        private string _nuevoTag = "";
        public string NuevoTag { get => _nuevoTag; set => SetProperty(ref _nuevoTag, value); }

        private string _mood = "";
        public string Mood { get => _mood; set => SetProperty(ref _mood, value); }

        private int _intensidad = 3;
        public int Intensidad { get => _intensidad; set => SetProperty(ref _intensidad, value); }

        private string _nota = "";
        public string Nota { get => _nota; set => SetProperty(ref _nota, value); }

        private bool _candidataIntro;
        public bool CandidataIntro { get => _candidataIntro; set => SetProperty(ref _candidataIntro, value); }

        public RelayCommand AgregarTagCommand { get; }
        public RelayCommand QuitarTagCommand { get; }

        public EscenaSinEtiquetarItem(IReadOnlyList<string> vocabulario)
        {
            Vocabulario = vocabulario ?? new List<string>();
            _vocabulario = new HashSet<string>(Vocabulario);

            AgregarTagCommand = new RelayCommand(_ => AgregarTag(NuevoTag));
            QuitarTagCommand = new RelayCommand(t => { if (t is string s) Tags.Remove(s); });
        }

        // Solo agrega tags del vocabulario (kebab-case, sin acentos). Un tag
        // fuera del vocabulario se ignora: A6 dice que ninguna herramienta lo
        // inventa; ampliar el vocabulario es una decisión humana en tags.json.
        private void AgregarTag(string tag)
        {
            var t = (tag ?? "").Trim().ToLowerInvariant();
            if (t.Length == 0) return;
            if (_vocabulario.Contains(t) && !Tags.Contains(t)) Tags.Add(t);
            NuevoTag = "";
        }

        public bool TieneTags => Tags.Count > 0;

        // Para el selector de intensidad 1-5 de la tarjeta.
        public int[] Intensidades { get; } = { 1, 2, 3, 4, 5 };
    }
}
