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
    // Vista global "Banco de escenas": todas las escenas de todas las
    // películas, con filtro por tag y bandeja rápida de "sin etiquetar".
    public class SceneBankViewModel : ViewModelBase
    {
        public const string FiltroTodos = "(todos los tags)";
        public const string FiltroTodasFechas = "(todas las fechas)";
        public const string FiltroSinFecha = "(sin fecha)";

        private readonly ISceneBankService _sceneBank;
        private readonly IDatabaseService _databaseService;
        private readonly IDialogService _dialogService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        private List<SceneListItem> _todas = new();

        public ObservableCollection<SceneListItem> Escenas { get; } = new();
        public ObservableCollection<string> TagsDisponibles { get; } = new();
        public ObservableCollection<string> PeriodosDisponibles { get; } = new();

        private string _tagFiltro = FiltroTodos;
        public string TagFiltro
        {
            get => _tagFiltro;
            set { if (SetProperty(ref _tagFiltro, value)) AplicarFiltro(); }
        }

        // Filtro por mes de visualización de la PELÍCULA ("2026-08"). Es el
        // que arma el reel del mes: antes había que anotar cada escena con
        // una nota tipo "reel agosto" para poder reencontrarla.
        private string _periodoFiltro = FiltroTodasFechas;
        public string PeriodoFiltro
        {
            get => _periodoFiltro;
            set { if (SetProperty(ref _periodoFiltro, value)) AplicarFiltro(); }
        }

        private bool _soloSinEtiquetar;
        public bool SoloSinEtiquetar
        {
            get => _soloSinEtiquetar;
            set { if (SetProperty(ref _soloSinEtiquetar, value)) AplicarFiltro(); }
        }

        private string _resumen = "";
        public string Resumen { get => _resumen; set => SetProperty(ref _resumen, value); }

        public RelayCommand GoBackCommand { get; }
        public RelayCommand PlaySceneCommand { get; }
        public RelayCommand EditSceneCommand { get; }
        public RelayCommand DeleteSceneCommand { get; }

        public SceneBankViewModel(
            ISceneBankService sceneBank,
            IDatabaseService databaseService,
            IDialogService dialogService,
            INavigationService navigation,
            MainViewModel mainViewModel)
        {
            _sceneBank = sceneBank;
            _databaseService = databaseService;
            _dialogService = dialogService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));
            PlaySceneCommand = new RelayCommand(async o => await PlaySceneAsync(o as SceneListItem));
            EditSceneCommand = new RelayCommand(async o => await EditSceneAsync(o as SceneListItem));
            DeleteSceneCommand = new RelayCommand(async o => await DeleteSceneAsync(o as SceneListItem));

            LoadAsync().SinEsperar("cargar el banco de escenas", _dialogService);
        }

        private async Task LoadAsync()
        {
            try
            {
                var peliculas = await _sceneBank.GetAllMoviesWithScenesAsync();
                _todas = peliculas
                    .SelectMany(p => p.Scenes.Select(s => new SceneListItem
                    {
                        TmdbId = p.TmdbId,
                        MovieTitle = $"{p.Title} ({p.Year})",
                        FilePath = p.File,
                        WatchedAt = p.Watchings.Count > 0 ? p.Watchings[^1] : null,
                        Rating = p.Rating,
                        Scene = s,
                    }))
                    .ToList();

                // Meses realmente presentes en el banco, del más reciente al
                // más viejo. "(sin fecha)" solo aparece si hay escenas huérfanas
                // de fecha: es la bandeja de lo que falta sincronizar.
                var meses = _todas.Select(i => i.Periodo).Where(p => p != null)
                                  .Distinct().OrderByDescending(p => p).ToList();
                PeriodosDisponibles.Clear();
                PeriodosDisponibles.Add(FiltroTodasFechas);
                foreach (var m in meses) PeriodosDisponibles.Add(m);
                if (_todas.Any(i => i.Periodo == null)) PeriodosDisponibles.Add(FiltroSinFecha);
                if (!PeriodosDisponibles.Contains(PeriodoFiltro)) _periodoFiltro = FiltroTodasFechas;

                // El filtro ofrece los tags EN USO (no todo el vocabulario):
                // filtrar por un tag sin escenas daría siempre lista vacía.
                var enUso = _todas.SelectMany(i => i.Scene.Tags).Distinct().OrderBy(t => t);
                TagsDisponibles.Clear();
                TagsDisponibles.Add(FiltroTodos);
                foreach (var t in enUso) TagsDisponibles.Add(t);
                if (!TagsDisponibles.Contains(TagFiltro)) _tagFiltro = FiltroTodos;

                AplicarFiltro();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo leer el banco de escenas:\n{ex.Message}");
            }
        }

        private void AplicarFiltro()
        {
            Escenas.Clear();
            foreach (var item in _todas)
            {
                if (SoloSinEtiquetar && !item.SinEtiquetar) continue;
                if (TagFiltro != FiltroTodos && !item.Scene.Tags.Contains(TagFiltro)) continue;
                if (PeriodoFiltro == FiltroSinFecha && item.Periodo != null) continue;
                if (PeriodoFiltro != FiltroTodasFechas && PeriodoFiltro != FiltroSinFecha
                    && item.Periodo != PeriodoFiltro) continue;
                Escenas.Add(item);
            }

            int sinEtiquetar = _todas.Count(i => i.SinEtiquetar);
            int sinFecha = _todas.Count(i => i.Periodo == null);
            Resumen = $"{Escenas.Count} de {_todas.Count} escenas · {sinEtiquetar} sin etiquetar"
                    + (sinFecha > 0 ? $" · {sinFecha} sin fecha de visualización" : "");
        }

        // Reproducir la escena haciendo seek al in. La película se resuelve
        // desde la BD (para póster/progreso); la ruta del archivo, del banco.
        private async Task PlaySceneAsync(SceneListItem item)
        {
            if (item == null) return;
            if (!TimeSpan.TryParse(item.Scene.In, out var tsIn))
            {
                _dialogService.ShowMessage($"Timestamp inválido en la escena {item.Scene.Id}: {item.Scene.In}");
                return;
            }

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
                    "Verifica que la unidad X: (rclone/Drive) esté montada e inténtalo de nuevo.");
                return;
            }

            // El player guarda progreso contra MainViewModel.SelectedMovie.
            _mainViewModel.SelectedMovie = local?.ToMovie()
                ?? new Movie { Id = item.TmdbId, Title = item.MovieTitle, VideoUrl = ruta };
            _mainViewModel.PlayingMoviePath = ruta;
            _mainViewModel.StartAtSeconds = tsIn.TotalSeconds;
            // Desde el banco SIEMPRE se ve una escena, nunca la película: no
            // debe tocarse el progreso guardado.
            _mainViewModel.ModoEscena = true;
            _mainViewModel.IsHeaderVisible = false;

            _navigation.NavigateTo<PlayerViewModel>();
        }

        private async Task EditSceneAsync(SceneListItem item)
        {
            if (item == null) return;
            try
            {
                var edicion = _dialogService.EditScene(item.Scene, await _sceneBank.GetTagGroupsAsync());
                if (edicion == null) return;   // canceló: no se toca nada

                if (edicion.NuevoIn.HasValue && edicion.NuevoOut.HasValue)
                    await _sceneBank.UpdateSceneTimingAsync(item.TmdbId, item.Scene.Id,
                        edicion.NuevoIn.Value, edicion.NuevoOut.Value);
                await _sceneBank.UpdateSceneAsync(item.TmdbId, item.Scene.Id, edicion);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo actualizar la escena:\n{ex.Message}");
            }
        }

        private async Task DeleteSceneAsync(SceneListItem item)
        {
            if (item == null) return;
            if (!_dialogService.Confirm(
                $"¿Eliminar la escena {item.Scene.Id} de {item.MovieTitle} ({item.Rango})?\n" +
                "Las demás escenas conservan su id."))
                return;

            try
            {
                await _sceneBank.DeleteSceneAsync(item.TmdbId, item.Scene.Id);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo eliminar la escena:\n{ex.Message}");
            }
        }
    }
}
