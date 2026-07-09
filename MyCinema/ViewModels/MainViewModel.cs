using MyCinema.Core;
using MyCinema.Models;

namespace MyCinema.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private string _playingMoviePath;
        public string PlayingMoviePath
        {
            get => _playingMoviePath;
            set => SetProperty(ref _playingMoviePath, value);
        }

        private double _startAtSeconds;
        public double StartAtSeconds
        {
            get => _startAtSeconds;
            set => SetProperty(ref _startAtSeconds, value);
        }

        private string _searchText;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (!SetProperty(ref _searchText, value)) return;

                // Si el usuario empieza a escribir desde otra pantalla (ej. MovieDetail),
                // lo llevamos al Home para que la búsqueda tenga dónde mostrarse.
                if (!string.IsNullOrWhiteSpace(value) && Navigation.CurrentView is not HomeViewModel)
                {
                    IsHeaderVisible = true;
                    Navigation.NavigateTo<HomeViewModel>();
                }

                if (Navigation.CurrentView is HomeViewModel homeVM)
                    homeVM.PerformSearch(value);
            }
        }

        private Movie _selectedMovie;
        public Movie SelectedMovie
        {
            get => _selectedMovie;
            set => SetProperty(ref _selectedMovie, value);
        }

        private readonly ISessionService _session;

        private INavigationService _navigation;
        public INavigationService Navigation
        {
            get => _navigation;
            set => SetProperty(ref _navigation, value);
        }

        private bool _isHeaderVisible = true;
        public bool IsHeaderVisible
        {
            get => _isHeaderVisible;
            set => SetProperty(ref _isHeaderVisible, value);
        }

        public RelayCommand NavigateHomeCommand { get; }
        public RelayCommand SwitchProfileCommand { get; }
        public RelayCommand NavigateLibraryCommand { get; }
        public RelayCommand NavigateSceneBankCommand { get; }

        public MainViewModel(INavigationService nav, ISessionService session)
        {
            Navigation = nav;
            _session = session;

            NavigateHomeCommand = new RelayCommand(o =>
            {
                IsHeaderVisible = true;
                Navigation.NavigateTo<HomeViewModel>();   // 1) navegamos PRIMERO

                if (Navigation.CurrentView is HomeViewModel home)
                {
                    home.ClearSearch();   // 2) reseteamos el estado de búsqueda del Home
                    home.RefreshLists();  // 3) refrescamos listas
                }

                SearchText = string.Empty; // 4) limpiamos el TextBox del buscador
            });

            SwitchProfileCommand = new RelayCommand(o => {
                _session.CurrentProfile = null;   // cerramos sesión
                IsHeaderVisible = false;
                SearchText = string.Empty;
                Navigation.NavigateTo<ProfileSelectionViewModel>();
            });

            NavigateLibraryCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<LibraryViewModel>();
            });

            NavigateSceneBankCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<SceneBankViewModel>();
            });

            // NOTA: navegación inicial en App.xaml.cs -> OnStartup
            // para evitar dependencia circular con LoginViewModel.
        }
    }
}