using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class MovieDetailViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IDatabaseService _databaseService;
        private readonly IDialogService _dialogService;
        private readonly ISceneBankService _sceneBank;
        private readonly IMovieService _movieService;
        private readonly IEnlacesExternos _enlaces;

        public Movie SelectedMovie => _mainViewModel.SelectedMovie;

        // "Reproducir" solo aparece con archivo vinculado: sin archivo no hay
        // nada que reproducir, y un botón que solo sirve para mostrar un error
        // confunde. El vínculo se hace en la vista Agregar.
        private bool _isFileLinked;
        public bool IsFileLinked
        {
            get => _isFileLinked;
            set => SetProperty(ref _isFileLinked, value);
        }

        // ── Ficha completa de TMDB (fondo, reparto, tráiler, recomendaciones) ──
        // Llega después de abrir la pantalla (es una llamada a internet): hasta
        // entonces se ve lo que ya traía la película y el fondo usa el póster.
        private FichaPelicula _ficha;
        public FichaPelicula Ficha
        {
            get => _ficha;
            private set
            {
                if (!SetProperty(ref _ficha, value)) return;
                OnPropertyChanged(nameof(FondoUrl));
                OnPropertyChanged(nameof(HayTrailer));
                OnPropertyChanged(nameof(HayReparto));
                OnPropertyChanged(nameof(HayRecomendaciones));
            }
        }

        // Fondo: la imagen horizontal (backdrop) de la película. Si todavía no
        // llegó la ficha, la que ya traía la tarjeta; si no hay, el póster.
        public string FondoUrl => Ficha?.BackdropUrl ?? SelectedMovie?.BackdropUrl;

        public bool HayTrailer => !string.IsNullOrEmpty(Ficha?.TrailerUrl);
        public bool HayReparto => Ficha?.Reparto.Count > 0;
        public bool HayRecomendaciones => Ficha?.Recomendaciones.Count > 0;

        private bool _isInWatchlist;
        public bool IsInWatchlist { get => _isInWatchlist; set => SetProperty(ref _isInWatchlist, value); }

        // Rating propio estilo Letterboxd (0.5–5.0 en pasos de 0.5; 0 = sin rating).
        // Se persiste en la BD y viaja al JSON del banco de escenas al marcar escenas.
        private double _userRating;
        public double UserRating
        {
            get => _userRating;
            set
            {
                if (!SetProperty(ref _userRating, value)) return;
                OnPropertyChanged(nameof(UserRatingDisplay));
                GuardarRatingAsync(value).SinEsperar("guardar la nota", _dialogService);
            }
        }

        public string UserRatingDisplay => _userRating > 0
            ? $"★ {_userRating:0.#}" : "Sin calificar";

        // ── Reseña (modo Letterboxd) ─────────────────────────────────────────
        // Se escribe libre y se guarda con un botón (no en cada tecla).
        private string _reviewText = "";
        public string ReviewText
        {
            get => _reviewText;
            set
            {
                if (!SetProperty(ref _reviewText, value)) return;
                ReviewEstado = "";   // hay cambios sin guardar: se borra el "Guardada"
            }
        }

        private string _reviewEstado = "";
        public string ReviewEstado { get => _reviewEstado; set => SetProperty(ref _reviewEstado, value); }

        // Sección "Escenas": las escenas de esta película en el banco.
        public ObservableCollection<SceneListItem> Scenes { get; } = new();

        private bool _hasScenes;
        public bool HasScenes { get => _hasScenes; set => SetProperty(ref _hasScenes, value); }

        // Comandos
        public RelayCommand PlayMovieCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand VerTrailerCommand { get; }
        public RelayCommand AbrirRecomendacionCommand { get; }
        public RelayCommand IrAAgregarCommand { get; }
        public RelayCommand AddToWatchlistCommand { get; }
        public RelayCommand PlaySceneCommand { get; }
        public RelayCommand EditSceneCommand { get; }
        public RelayCommand DeleteSceneCommand { get; }
        public RelayCommand GuardarResenaCommand { get; }


        public MovieDetailViewModel(
            INavigationService navigation,
            MainViewModel mainViewModel,
            IDatabaseService databaseService,
            IDialogService dialogService,
            ISceneBankService sceneBank,
            IMovieService movieService,
            IEnlacesExternos enlaces)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _databaseService = databaseService;
            _dialogService = dialogService;
            _sceneBank = sceneBank;
            _movieService = movieService;
            _enlaces = enlaces;

            // Atrás vuelve a la vista ANTERIOR, no al Home.
            //
            // Antes ejecutaba NavigateHomeCommand, que además de ir al Home
            // limpia la búsqueda a propósito. Efecto: buscabas una película,
            // entrabas al detalle, volvías... y tenías que escribir la búsqueda
            // otra vez. El botón decía "atrás" pero hacía "inicio".
            GoBackCommand = new RelayCommand(o => _navigation.GoBack());

            PlayMovieCommand = new RelayCommand(async o => await PlayMovieAsync());

            // El tráiler se abre en el navegador (YouTube). Cómo se abre una
            // URL es cosa de Windows: lo resuelve IEnlacesExternos, no el VM.
            VerTrailerCommand = new RelayCommand(o => _enlaces.Abrir(Ficha?.TrailerUrl),
                                                 o => HayTrailer);

            // "Si te gusta, mira también": abre la ficha de esa película.
            AbrirRecomendacionCommand = new RelayCommand(o =>
            {
                if (o is not Movie m) return;
                _mainViewModel.SelectedMovie = m;
                _navigation.NavigateTo<MovieDetailViewModel>();
            });

            // Sin archivo: el camino es la vista Agregar (no un explorador de
            // archivos desde la ficha, como antes).
            IrAAgregarCommand = new RelayCommand(o => _mainViewModel.NavigateAgregarCommand.Execute(null));

            LoadFichaAsync().SinEsperar("cargar el reparto y las recomendaciones");

            LoadSavedLinkAsync().SinEsperar("leer el archivo vinculado", _dialogService);
            LoadRatingAsync().SinEsperar("leer tu nota");

            AddToWatchlistCommand = new RelayCommand(async o => await ToggleWatchlistAsync());
            LoadWatchlistStateAsync().SinEsperar("leer el estado de Mi Lista");

            PlaySceneCommand = new RelayCommand(async o => await PlaySceneAsync(o as SceneListItem));
            EditSceneCommand = new RelayCommand(async o => await EditSceneAsync(o as SceneListItem));
            DeleteSceneCommand = new RelayCommand(async o => await DeleteSceneAsync(o as SceneListItem));
            LoadScenesAsync().SinEsperar("cargar las escenas");

            GuardarResenaCommand = new RelayCommand(async o => await GuardarResenaAsync());
            LoadResenaAsync().SinEsperar("leer tu reseña");
        }

        private async Task PlayMovieAsync()
        {
            // Reanuda desde el progreso guardado ("continuar viendo").
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            await PlayFromSecondsAsync(savedMovie?.ProgressSeconds ?? 0);
        }

        // Ruta común de reproducción: valida vínculo y acceso al archivo y
        // abre el player en el segundo pedido (0 = desde el principio).
        // esEscena distingue "seguir viendo la película" de "echar un vistazo a
        // una escena del banco": lo segundo NO debe alterar el progreso.
        private async Task PlayFromSecondsAsync(double startAtSeconds, bool esEscena = false)
        {
            await _databaseService.SaveMovieMetadataAsync(SelectedMovie);
            if (!IsFileLinked || string.IsNullOrEmpty(SelectedMovie.VideoUrl))
            {
                _dialogService.ShowMessage("Esta película no tiene un archivo vinculado.\n" +
                                           "Vincúlalo desde Agregar.");
                return;
            }

            // La existencia del archivo se verifica AQUÍ (no al cargar el detalle):
            // en segundo plano, con timeout y despertando la unidad rclone si hace falta.
            if (!await AccesoArchivos.AccesibleAsync(SelectedMovie.VideoUrl))
            {
                _dialogService.ShowMessage(
                    "No se pudo acceder al archivo de video.\n" +
                    "Verifica que la unidad X: (rclone/Drive) esté montada e inténtalo de nuevo,\n" +
                    "o vuelve a vincularlo en Agregar si lo moviste.");
                return;
            }

            // Lo dejamos en MainViewModel para que PlayerViewModel lo lea
            _mainViewModel.PlayingMoviePath = SelectedMovie.VideoUrl;
            _mainViewModel.StartAtSeconds = startAtSeconds;
            _mainViewModel.ModoEscena = esEscena;   // se fija siempre, para no heredar el valor anterior
            _mainViewModel.IsHeaderVisible = false;

            _navigation.NavigateTo<PlayerViewModel>();
        }

        // ── Sección "Escenas" (banco de escenas de CineReel) ─────────────────

        private async Task LoadScenesAsync()
        {
            try
            {
                var banco = await _sceneBank.GetMovieScenesAsync(SelectedMovie.Id);
                Scenes.Clear();
                if (banco != null)
                    foreach (var s in banco.Scenes)
                        Scenes.Add(new SceneListItem
                        {
                            TmdbId = banco.TmdbId,
                            MovieTitle = banco.Title,
                            FilePath = banco.File,
                            WatchedAt = banco.Watchings.Count > 0 ? banco.Watchings[^1] : null,
                            Rating = banco.Rating,
                            Scene = s,
                        });
                HasScenes = Scenes.Count > 0;
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudieron leer las escenas del banco:\n{ex.Message}");
            }
        }

        // Reproducir desde el in de la escena (de regalo: bookmarks del player).
        private async Task PlaySceneAsync(SceneListItem item)
        {
            if (item == null) return;
            if (!TimeSpan.TryParse(item.Scene.In, out var tsIn))
            {
                _dialogService.ShowMessage($"Timestamp inválido en la escena {item.Scene.Id}: {item.Scene.In}");
                return;
            }
            await PlayFromSecondsAsync(tsIn.TotalSeconds, esEscena: true);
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
                await LoadScenesAsync();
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
                $"¿Eliminar la escena {item.Scene.Id} ({item.Rango})?\n" +
                "Las demás escenas conservan su id."))
                return;

            try
            {
                await _sceneBank.DeleteSceneAsync(item.TmdbId, item.Scene.Id);
                await LoadScenesAsync();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo eliminar la escena:\n{ex.Message}");
            }
        }

        private async Task LoadSavedLinkAsync()
        {
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);

            // Confiamos en la ruta guardada SIN tocar el disco: File.Exists sobre
            // una unidad rclone fría devuelve falso negativo (o bloquea la UI) y
            // obligaba a revincular archivos que estaban perfectamente bien.
            if (savedMovie != null && !string.IsNullOrEmpty(savedMovie.FilePath))
            {
                SelectedMovie.VideoUrl = savedMovie.FilePath;
                IsFileLinked = true;
            }
            else
            {
                IsFileLinked = false;
            }
        }

        // La BD es la autoridad del rating; el banco de escenas es un espejo.
        // Empujarlo aquí evita escribir la nota a mano en el JSON: se puntúa
        // DESPUÉS de ver la película, cuando las escenas ya quedaron marcadas
        // con rating 0.
        private async Task GuardarRatingAsync(double valor)
        {
            double? rating = valor > 0 ? valor : (double?)null;
            await _databaseService.SetRatingAsync(SelectedMovie.Id, rating);
            try
            {
                // Empuja rating + todas las fechas de visualización (WatchEntry).
                // El Sync además completa metadatos de TMDB si faltan.
                var hist = await _databaseService.GetWatchHistoryAsync(SelectedMovie.Id);
                var watchings = hist.ConvertAll(h => h.WatchedAt);
                await _sceneBank.SyncMovieMetadataAsync(SelectedMovie.Id, rating ?? 0, watchings);
            }
            catch { /* banco inaccesible: la BD ya guardó; se sincroniza al próximo cambio */ }
        }

        // Carga inicial del rating sin disparar el guardado (setter directo al campo).
        private async Task LoadRatingAsync()
        {
            var saved = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            _userRating = saved?.UserRating ?? 0;
            OnPropertyChanged(nameof(UserRating));
            OnPropertyChanged(nameof(UserRatingDisplay));
        }

        // Sin TMDB (sin internet) la ficha queda como antes: título, póster,
        // sinopsis y botones. Por eso sin aviso: no es un error que bloquee.
        private async Task LoadFichaAsync()
        {
            if (SelectedMovie == null || SelectedMovie.Id == 0) return;
            Ficha = await _movieService.GetFichaAsync(SelectedMovie.Id);
        }

        private async Task LoadWatchlistStateAsync()
        {
            IsInWatchlist = await _databaseService.IsInWatchlistAsync(SelectedMovie.Id);
        }

        private async Task ToggleWatchlistAsync()
        {
            await _databaseService.SetWatchlistAsync(SelectedMovie, !IsInWatchlist);
            IsInWatchlist = !IsInWatchlist;
        }

        // ── Reseña ───────────────────────────────────────────────────────────
        // Es la misma ReviewText que escribe la web (MyCinemaServer, contrato v5).

        private async Task LoadResenaAsync()
        {
            var saved = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            // Campo directo: cargar no es "editar", no debe borrar el estado.
            _reviewText = saved?.ReviewText ?? "";
            OnPropertyChanged(nameof(ReviewText));
        }

        private async Task GuardarResenaAsync()
        {
            await _databaseService.SaveMovieMetadataAsync(SelectedMovie);
            await _databaseService.SetReviewAsync(SelectedMovie.Id, ReviewText);
            ReviewEstado = string.IsNullOrWhiteSpace(ReviewText) ? "Reseña borrada" : "Guardada ✓";
        }
    }
}
