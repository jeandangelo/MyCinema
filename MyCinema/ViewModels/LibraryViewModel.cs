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
        private readonly IDialogService _dialog;

        public ObservableCollection<Movie> LibraryMovies { get; } = new ObservableCollection<Movie>();

        public RelayCommand GoBackCommand { get; }
        public RelayCommand SelectMovieCommand { get; }

        public LibraryViewModel(IDatabaseService databaseService, INavigationService navigation, MainViewModel mainViewModel,
            IDialogService dialog)
        {
            _databaseService = databaseService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _dialog = dialog;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));    

            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));

            LoadAsync().SinEsperar("cargar la biblioteca", _dialog);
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