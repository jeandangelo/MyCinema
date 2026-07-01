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
            ILocalLibraryService localLibraryService,
            INavigationService navigation,
            MainViewModel mainViewModel)
        {
            _movieService = movieService;
            _databaseService = databaseService;
            _localLibraryService = localLibraryService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));

            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            await Task.WhenAll(
                LoadPopularMoviesAsync(),
                LoadLibraryAsync(),
                LoadLocalLibraryAsync()
            );
        }

        private void OnMovieSelected(Movie movie)
        {
            if (movie == null) return;

            _mainViewModel.SelectedMovie = movie;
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
                double.TryParse(l.Rating, out double ratingValue);

                LibraryMovies.Add(new Movie
                {
                    Id = l.TmdbId,
                    Title = l.Title,
                    PosterPath = l.ImageUrl,
                    Overview = l.Overview,
                    VoteAverage = ratingValue
                });
            }
        }

        // Escanea la carpeta sincronizada por rclone y agrega los archivos
        // que no correspondan a ninguna película ya cargada desde TMDB.
        private async Task LoadLocalLibraryAsync()
        {
            try
            {
                var localFiles = await _localLibraryService.ScanFolderAsync();

                foreach (var file in localFiles)
                {
                    bool yaExiste = PopularMovies.Any(m => m.Title.Equals(file.FileName, StringComparison.OrdinalIgnoreCase))
                                  || LibraryMovies.Any(m => m.Title.Equals(file.FileName, StringComparison.OrdinalIgnoreCase));

                    if (!yaExiste)
                    {
                        PopularMovies.Add(new Movie
                        {
                            Title = file.FileName,
                            VideoUrl = file.FullPath
                        });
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