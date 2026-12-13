using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    // VISTAS / DIARIO (C1): "lo que VI" — historial de películas marcadas como
    // vistas (IsWatched), con o sin archivo. Es una de las tres pantallas que
    // el contrato separa: Biblioteca (tengo) / Vistas (vi) / Mi Lista (quiero).
    public class VistasViewModel : ViewModelBase
    {
        private readonly IDatabaseService _databaseService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IDialogService _dialog;

        public ObservableCollection<Movie> WatchedMovies { get; } = new ObservableCollection<Movie>();

        public RelayCommand GoBackCommand { get; }
        public RelayCommand SelectMovieCommand { get; }

        public VistasViewModel(IDatabaseService databaseService, INavigationService navigation, MainViewModel mainViewModel,
            IDialogService dialog)
        {
            _databaseService = databaseService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _dialog = dialog;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));
            SelectMovieCommand = new RelayCommand(o => OnMovieSelected(o as Movie));

            LoadAsync().SinEsperar("cargar tus vistas", _dialog);
        }

        private async Task LoadAsync()
        {
            var rows = await _databaseService.GetWatchedAsync();
            // Orden de diario: la vista más reciente primero. Las que no tienen
            // fecha (marcadas como vistas desde la web) quedan al final.
            var ultimas = await _databaseService.GetLastWatchDatesAsync();
            rows = rows.OrderByDescending(r => ultimas.TryGetValue(r.TmdbId, out var f) ? f : DateTime.MinValue)
                       .ToList();
            WatchedMovies.Clear();
            foreach (var r in rows) WatchedMovies.Add(r.ToMovie());
        }

        private void OnMovieSelected(Movie movie)
        {
            if (movie == null) return;
            _mainViewModel.SelectedMovie = movie;
            _navigation.NavigateTo<MovieDetailViewModel>();
        }
    }
}
