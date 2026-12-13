using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    // ETIQUETADOR POR LOTES (C4): grilla con TODAS las escenas sin etiquetar
    // del banco, para etiquetarlas juntas. Capturar y etiquetar son actos
    // separados (C3): acá se enriquece lo que [O] guardó sin interrumpir la peli.
    public class EtiquetadorViewModel : ViewModelBase
    {
        private readonly ISceneBankService _sceneBank;
        private readonly IThumbnailService _thumbs;
        private readonly IDatabaseService _databaseService;
        private readonly IDialogService _dialogService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        public ObservableCollection<EscenaSinEtiquetarItem> Pendientes { get; } = new();

        private string _resumen = "";
        public string Resumen { get => _resumen; set => SetProperty(ref _resumen, value); }

        public RelayCommand GoBackCommand { get; }
        public RelayCommand GuardarCommand { get; }
        public RelayCommand PreviewCommand { get; }

        public EtiquetadorViewModel(
            ISceneBankService sceneBank,
            IThumbnailService thumbs,
            IDatabaseService databaseService,
            IDialogService dialogService,
            INavigationService navigation,
            MainViewModel mainViewModel)
        {
            _sceneBank = sceneBank;
            _thumbs = thumbs;
            _databaseService = databaseService;
            _dialogService = dialogService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));
            GuardarCommand = new RelayCommand(async o => await GuardarAsync(o as EscenaSinEtiquetarItem));
            PreviewCommand = new RelayCommand(async o => await PreviewAsync(o as EscenaSinEtiquetarItem));

            LoadAsync().SinEsperar("cargar las escenas sin etiquetar", _dialogService);
        }

        private async Task LoadAsync()
        {
            try
            {
                var vocab = await _sceneBank.GetCanonicalTagsAsync();
                var peliculas = await _sceneBank.GetAllMoviesWithScenesAsync();

                // Sin etiquetar = tags vacíos. Más recientes primero (por la
                // última fecha de visualización de la película).
                var items = peliculas
                    .SelectMany(p => p.Scenes
                        .Where(s => s.Tags == null || s.Tags.Count == 0)
                        .Select(s => new { p, s }))
                    .OrderByDescending(x => x.p.Watchings.LastOrDefault() ?? "")
                    .ToList();

                Pendientes.Clear();
                foreach (var x in items)
                {
                    TimeSpan.TryParse(x.s.In, out var tin);
                    Pendientes.Add(new EscenaSinEtiquetarItem(vocab)
                    {
                        TmdbId = x.p.TmdbId,
                        SceneId = x.s.Id,
                        MovieTitle = $"{x.p.Title} ({x.p.Year})",
                        FilePath = x.p.File,
                        InTime = tin,
                        Rango = $"{x.s.In} → {x.s.Out}",
                    });
                }

                ActualizarResumen();
                GenerarThumbnailsAsync().SinEsperar("generar miniaturas");   // en segundo plano; no bloquea la grilla
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo cargar el etiquetador:\n{ex.Message}");
            }
        }

        // Los thumbnails se generan uno por uno en segundo plano: la grilla ya
        // está visible con placeholders y se va llenando.
        private async Task GenerarThumbnailsAsync()
        {
            foreach (var item in Pendientes.ToList())
            {
                var ruta = await _thumbs.GetThumbnailAsync(item.FilePath, item.InTime, item.SceneId);
                if (ruta != null) item.ThumbnailPath = ruta;
            }
        }

        private async Task GuardarAsync(EscenaSinEtiquetarItem item)
        {
            if (item == null) return;
            if (!item.TieneTags)
            {
                _dialogService.ShowMessage("Agregá al menos un tag antes de guardar "
                    + "(o dejá la escena para después).");
                return;
            }
            try
            {
                await _sceneBank.UpdateSceneAsync(item.TmdbId, item.SceneId, new SceneEdit
                {
                    Tags = item.Tags.ToList(),
                    Mood = item.Mood,
                    Intensity = item.Intensidad,
                    Note = item.Nota,
                    IntroCandidate = item.CandidataIntro,
                    LookOverride = null,
                });
                Pendientes.Remove(item);   // etiquetada: sale de la bandeja
                ActualizarResumen();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo guardar la escena:\n{ex.Message}");
            }
        }

        // Previsualiza la escena en el player (seek al in), sin tocar el
        // progreso de la película (ModoEscena). Mismo patrón que el Banco.
        private async Task PreviewAsync(EscenaSinEtiquetarItem item)
        {
            if (item == null) return;

            var local = await _databaseService.GetMovieByTmdbIdAsync(item.TmdbId);
            string ruta = !string.IsNullOrEmpty(local?.FilePath) ? local.FilePath : item.FilePath;
            if (string.IsNullOrEmpty(ruta))
            {
                _dialogService.ShowMessage("Esta película no tiene archivo vinculado.");
                return;
            }
            if (!await AccesoArchivos.AccesibleAsync(ruta))
            {
                _dialogService.ShowMessage(
                    "No se pudo acceder al archivo de video.\n" +
                    "Verificá que la unidad X: (rclone/Drive) esté montada.");
                return;
            }

            _mainViewModel.SelectedMovie = local?.ToMovie()
                ?? new Movie { Id = item.TmdbId, Title = item.MovieTitle, VideoUrl = ruta };
            _mainViewModel.PlayingMoviePath = ruta;
            _mainViewModel.StartAtSeconds = item.InTime.TotalSeconds;
            _mainViewModel.ModoEscena = true;      // no toca el progreso guardado
            _mainViewModel.IsHeaderVisible = false;
            _navigation.NavigateTo<PlayerViewModel>();
        }

        private void ActualizarResumen()
            => Resumen = Pendientes.Count == 0
                ? "No hay escenas sin etiquetar 🎉"
                : $"{Pendientes.Count} escenas sin etiquetar";
    }
}
