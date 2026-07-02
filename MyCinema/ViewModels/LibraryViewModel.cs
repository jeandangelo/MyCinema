using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class LibraryViewModel : ViewModelBase
    {
        private readonly IDatabaseService _databaseService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        public ObservableCollection<Movie> LibraryMovies { get; } = new ObservableCollection<Movie>();

        public RelayCommand GoBackCommand { get; }
        public RelayCommand SelectMovieCommand { get; }

        public LibraryViewModel(IDatabaseService databaseService, INavigationService navigation, MainViewModel mainViewModel)
        {
            _databaseService = databaseService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            GoBackCommand = new RelayCommand(o =>
            {
                _mainViewModel.IsHeaderVisible = true;
                _navigation.NavigateTo<HomeViewModel>();
            });

            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));

            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            var rows = await _databaseService.GetLibraryAsync();
            LibraryMovies.Clear();
            foreach (var r in rows) LibraryMovies.Add(r.ToMovie());
        }

        private void OnMovieSelected(Movie movie)
        {
            if (movie == null) return;
            _mainViewModel.SelectedMovie = movie;
            _navigation.NavigateTo<MovieDetailViewModel>();
        }
    }
}