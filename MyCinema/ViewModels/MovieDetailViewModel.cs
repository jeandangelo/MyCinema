using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class MovieDetailViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IDatabaseService _databaseService;
        private readonly IFileDialogService _fileDialogService;
        private readonly IDialogService _dialogService;

        public Movie SelectedMovie => _mainViewModel.SelectedMovie;

        private bool _isFileLinked;
        public bool IsFileLinked
        {
            get => _isFileLinked;
            set => SetProperty(ref _isFileLinked, value);
        }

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
                _ = _databaseService.SetRatingAsync(
                        SelectedMovie.Id, value > 0 ? value : (double?)null);
            }
        }

        public string UserRatingDisplay => _userRating > 0
            ? $"★ {_userRating:0.#}" : "Sin calificar";

        


        // Comandos
        public RelayCommand PlayMovieCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand LinkFileCommand { get; }
        public RelayCommand UnlinkFileCommand { get; }
        public RelayCommand AddToWatchlistCommand { get; }


        public MovieDetailViewModel(
            INavigationService navigation,
            MainViewModel mainViewModel,
            IDatabaseService databaseService,
            IFileDialogService fileDialogService,
            IDialogService dialogService)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _databaseService = databaseService;
            _fileDialogService = fileDialogService;
            _dialogService = dialogService;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));

            PlayMovieCommand = new RelayCommand(async o => await PlayMovieAsync());

            LinkFileCommand = new RelayCommand(async o => await OpenFileSelector());

            UnlinkFileCommand = new RelayCommand(async o =>
            {
                SelectedMovie.VideoUrl = string.Empty;
                IsFileLinked = false;
                await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, string.Empty);
            });

            _ = LoadSavedLinkAsync();
            _ = LoadRatingAsync();

            AddToWatchlistCommand = new RelayCommand(async o => await ToggleWatchlistAsync());
            _ = LoadWatchlistStateAsync();
        }

        private async Task PlayMovieAsync()
        {
            await _databaseService.SaveMovieMetadataAsync(SelectedMovie);
            if (!IsFileLinked || string.IsNullOrEmpty(SelectedMovie.VideoUrl))
            {
                _dialogService.ShowMessage("Debes vincular un archivo de video primero.");
                return;
            }

            // La existencia del archivo se verifica AQUÍ (no al cargar el detalle):
            // en segundo plano, con timeout y despertando la unidad rclone si hace falta.
            if (!await ArchivoAccesibleAsync(SelectedMovie.VideoUrl))
            {
                _dialogService.ShowMessage(
                    "No se pudo acceder al archivo de video.\n" +
                    "Verifica que la unidad X: (rclone/Drive) esté montada e inténtalo de nuevo,\n" +
                    "o revincula el archivo si lo moviste.");
                return;
            }

            // Cargamos el progreso guardado para esta película
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            double startAt = savedMovie?.ProgressSeconds ?? 0;

            // Lo dejamos en MainViewModel para que PlayerViewModel lo lea
            _mainViewModel.PlayingMoviePath = SelectedMovie.VideoUrl;
            _mainViewModel.StartAtSeconds = startAt;
            _mainViewModel.IsHeaderVisible = false;

            _navigation.NavigateTo<PlayerViewModel>();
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

        // Carga inicial del rating sin disparar el guardado (setter directo al campo).
        private async Task LoadRatingAsync()
        {
            var saved = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            _userRating = saved?.UserRating ?? 0;
            OnPropertyChanged(nameof(UserRating));
            OnPropertyChanged(nameof(UserRatingDisplay));
        }

        // Chequeo de acceso en segundo plano: si la primera consulta falla,
        // enumera el directorio para despertar el montaje rclone y reintenta.
        // El timeout evita que un montaje colgado congele la app.
        private static async Task<bool> ArchivoAccesibleAsync(string path)
        {
            try
            {
                var chequeo = Task.Run(() =>
                {
                    if (File.Exists(path)) return true;
                    try
                    {
                        var dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir))
                            Directory.EnumerateFiles(dir).FirstOrDefault();
                    }
                    catch { /* el directorio tampoco responde; cae al reintento */ }
                    return File.Exists(path);
                });
                return await chequeo.WaitAsync(TimeSpan.FromSeconds(8));
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        private async Task OpenFileSelector()
        {
            string localFilePath = _fileDialogService.OpenVideoFileDialog();

            if (string.IsNullOrEmpty(localFilePath))
                return;

            SelectedMovie.VideoUrl = localFilePath;
            IsFileLinked = true;

            await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, localFilePath);
            await _databaseService.SaveMovieMetadataAsync(SelectedMovie);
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
    }
}