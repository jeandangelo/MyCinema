using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class HomeViewModel : ViewModelBase
    {
        private readonly IMovieService _movieService;
        private readonly IDatabaseService _databaseService;
        private readonly ILocalLibraryService _localLibraryService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IDialogService _dialog;

        public ObservableCollection<Movie> PopularMovies { get; } = new ObservableCollection<Movie>();
        public ObservableCollection<Movie> WatchlistMovies { get; } = new ObservableCollection<Movie>();
        public ObservableCollection<Movie> ContinueWatchingMovies { get; } = new ObservableCollection<Movie>();
        public ObservableCollection<Movie> SearchResults { get; } = new ObservableCollection<Movie>();

        private Movie _featuredMovie;
        public Movie FeaturedMovie { get => _featuredMovie; set => SetProperty(ref _featuredMovie, value); }

        private bool _isSearching;
        public bool IsSearching { get => _isSearching; set => SetProperty(ref _isSearching, value); }

        public RelayCommand SelectMovieCommand { get; }
        public RelayCommand AddToMyListCommand { get; }
        public RelayCommand RemoveFromContinueWatchingCommand { get; }
        public RelayCommand ResumeMovieCommand { get; }

        public HomeViewModel(
            IMovieService movieService,
            IDatabaseService databaseService,
            ILocalLibraryService localLibraryService,
            INavigationService navigation,
            MainViewModel mainViewModel,
            IDialogService dialog)
        {
            _movieService = movieService;
            _databaseService = databaseService;
            _localLibraryService = localLibraryService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _dialog = dialog;

            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));
            AddToMyListCommand = new RelayCommand(async o => await ToggleWatchlistAsync(o as Movie));
            RemoveFromContinueWatchingCommand = new RelayCommand(async o => await RemoveFromContinueWatchingAsync(o as Movie));
            ResumeMovieCommand = new RelayCommand(o => ResumeMovieAsync(o as Movie).SinEsperar("reanudar la película", _dialog));

            InitializeAsync().SinEsperar("cargar el inicio", _dialog);
        }

        private async Task InitializeAsync()
        {
            await Task.WhenAll(
                LoadPopularMoviesAsync(),
                LoadWatchlistAsync(),
                LoadContinueWatchingAsync(),
                LoadLocalLibraryAsync()
            );
        }

        // Se llama al volver al Home para reflejar cambios hechos en MovieDetail.
        public void RefreshLists()
        {
            // WhenAll junta las dos cargas en una sola tarea: si la base falla,
            // sale UN aviso y no dos ventanas seguidas con el mismo error.
            Task.WhenAll(LoadWatchlistAsync(), LoadContinueWatchingAsync())
                .SinEsperar("actualizar tus listas", _dialog);
        }

        public void ClearSearch()
        {
            IsSearching = false;
            SearchResults.Clear();
        }

        private void OnMovieSelected(Movie movie)
        {
            if (movie == null) return;
            _mainViewModel.SelectedMovie = movie;
            _navigation.NavigateTo<MovieDetailViewModel>();
        }

        // Tocar una película de "Continuar viendo" la reanuda al instante, como
        // en cualquier plataforma de streaming: sin pasar por la ficha.
        // Es la misma secuencia que MovieDetailViewModel.PlayFromSecondsAsync
        // (verificar archivo con timeout -> dejar los datos en MainViewModel ->
        // navegar al player); el player guarda el progreso contra SelectedMovie.
        private async Task ResumeMovieAsync(Movie movie)
        {
            if (movie == null) return;

            // Se relee de la BD: el progreso y la ruta pueden haber cambiado
            // desde que se cargó la fila (ej. se vio un rato en el servidor web).
            var local = await _databaseService.GetMovieByTmdbIdAsync(movie.Id);
            string ruta = local?.FilePath;

            // Sin archivo vinculado no hay nada que reproducir: a la ficha,
            // que es donde se vincula.
            if (string.IsNullOrEmpty(ruta))
            {
                OnMovieSelected(movie);
                return;
            }

            if (!await AccesoArchivos.AccesibleAsync(ruta))
            {
                _dialog.ShowMessage(
                    "No se pudo acceder al archivo de video.\n" +
                    "Verifica que la unidad X: (rclone/Drive) esté montada e inténtalo de nuevo.");
                return;
            }

            _mainViewModel.SelectedMovie = local.ToMovie();
            _mainViewModel.PlayingMoviePath = ruta;
            _mainViewModel.StartAtSeconds = local.ProgressSeconds;
            _mainViewModel.ModoEscena = false;   // es la película, sí cuenta el progreso
            _mainViewModel.IsHeaderVisible = false;

            _navigation.NavigateTo<PlayerViewModel>();
        }

        // Quitar de "Continuar viendo" = resetear el progreso guardado.
        // No toca IsWatched ni el rating: solo saca la película de la fila.
        private async Task RemoveFromContinueWatchingAsync(Movie movie)
        {
            if (movie == null) return;
            await _databaseService.SaveProgressAsync(movie.Id, 0);
            await LoadContinueWatchingAsync();
        }

        private async Task ToggleWatchlistAsync(Movie movie)
        {
            if (movie == null) return;
            bool isIn = await _databaseService.IsInWatchlistAsync(movie.Id);
            await _databaseService.SetWatchlistAsync(movie, !isIn);
            await LoadWatchlistAsync();
        }

        public async void PerformSearch(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                IsSearching = false;
                SearchResults.Clear();
                return;
            }

            IsSearching = true;
            var results = await _movieService.SearchMoviesAsync(query);
            SearchResults.Clear();
            foreach (var m in results) SearchResults.Add(m);
        }

        private async Task LoadPopularMoviesAsync()
        {
            var pop = await _movieService.GetPopularMoviesAsync();
            PopularMovies.Clear();
            foreach (var m in pop) PopularMovies.Add(m);
            if (PopularMovies.Any()) FeaturedMovie = PopularMovies[0];
        }

        private async Task LoadWatchlistAsync()
        {
            var rows = await _databaseService.GetWatchlistAsync();
            WatchlistMovies.Clear();
            foreach (var r in rows)
            {
                // Saltamos filas viejas sin metadata (stubs sin título/póster)
                if (string.IsNullOrWhiteSpace(r.Title) || string.IsNullOrWhiteSpace(r.ImageUrl))
                    continue;
                WatchlistMovies.Add(r.ToMovie());
            }
        }

        private async Task LoadContinueWatchingAsync()
        {
            var rows = await _databaseService.GetContinueWatchingAsync();
            ContinueWatchingMovies.Clear();
            foreach (var r in rows)
            {
                if (string.IsNullOrWhiteSpace(r.Title) || string.IsNullOrWhiteSpace(r.ImageUrl))
                    continue;
                ContinueWatchingMovies.Add(r.ToMovie());
            }
        }

        private async Task LoadLocalLibraryAsync()
        {
            try
            {
                var localFiles = await _localLibraryService.ScanFolderAsync();
                foreach (var file in localFiles)
                {
                    bool yaExiste = PopularMovies.Any(m => m.Title != null && m.Title.Equals(file.FileName, StringComparison.OrdinalIgnoreCase))
                                  || WatchlistMovies.Any(m => m.Title != null && m.Title.Equals(file.FileName, StringComparison.OrdinalIgnoreCase));
                    if (!yaExiste)
                    {
                        PopularMovies.Add(new Movie { Title = file.FileName, VideoUrl = file.FullPath });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error cargando librería local: {ex.Message}");
            }
        }
    }
}