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
        private readonly IGoogleDriveService _driveService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        // Colecciones para la UI
        public ObservableCollection<Movie> PopularMovies { get; } = new ObservableCollection<Movie>();
        public ObservableCollection<Movie> LibraryMovies { get; } = new ObservableCollection<Movie>();
        public ObservableCollection<Movie> SearchResults { get; } = new ObservableCollection<Movie>();

        private Movie _featuredMovie;
        public Movie FeaturedMovie { get => _featuredMovie; set => SetProperty(ref _featuredMovie, value); }

        private bool _isSearching;
        public bool IsSearching { get => _isSearching; set => SetProperty(ref _isSearching, value); }

        // Comando para seleccionar película
        public RelayCommand SelectMovieCommand { get; }

        public HomeViewModel(
            IMovieService movieService,
            IDatabaseService databaseService,
            IGoogleDriveService driveService,
            INavigationService navigation,
            MainViewModel mainViewModel)
        {
            _movieService = movieService;
            _databaseService = databaseService;
            _driveService = driveService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            // Inicializamos el comando de selección
            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));

            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            // Ejecutamos las cargas en paralelo para mayor velocidad
            await Task.WhenAll(
                LoadPopularMoviesAsync(),
                LoadLibraryAsync(),
                LoadDriveMoviesAsync()
            );
        }

        private void OnMovieSelected(Movie movie)
        {
            if (movie == null) return;

            // 1. Guardamos la selección en el MainViewModel (puente hacia el Detalle)
            _mainViewModel.SelectedMovie = movie;

            // 2. Navegamos a la vista de detalles que ya tienes creada
            _navigation.NavigateTo<MovieDetailViewModel>();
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

        private async Task LoadLibraryAsync()
        {
            var local = await _databaseService.GetWatchlistAsync();
            LibraryMovies.Clear();
            foreach (var l in local)
            {
                // Intentamos convertir el string a double. Si falla, usamos 0.0.
                double.TryParse(l.Rating, out double ratingValue);

                LibraryMovies.Add(new Movie
                {
                    Id = l.TmdbId,
                    Title = l.Title,
                    PosterPath = l.ImageUrl,
                    Overview = l.Overview,
                    VoteAverage = ratingValue // <-- Ahora los tipos coinciden
                });
            }
        }

        private async Task LoadDriveMoviesAsync()
        {
            try
            {
                var driveFiles = await _driveService.GetVideosAsync();

                foreach (var file in driveFiles)
                {
                    // Evitamos duplicados si la película ya vino de TMDB
                    if (!PopularMovies.Any(m => m.Title.Equals(file.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        PopularMovies.Add(new Movie
                        {
                            Title = file.Name,
                            PosterPath = file.ThumbnailLink, // Usamos la miniatura de Drive
                            VideoUrl = file.WebContentLink   // Guardamos el link para el reproductor
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                // Como PM, te sugiero manejar el error silenciosamente o loguearlo
                System.Diagnostics.Debug.WriteLine($"Error cargando Drive: {ex.Message}");
            }
        }
    }
}