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
                if (SetProperty(ref _searchText, value))
                {
                    if (Navigation.CurrentView is HomeViewModel homeVM)
                        homeVM.PerformSearch(value);
                }
            }
        }

        private Movie _selectedMovie;
        public Movie SelectedMovie
        {
            get => _selectedMovie;
            set => SetProperty(ref _selectedMovie, value);
        }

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
        public RelayCommand NavigateLoginCommand { get; }
        public RelayCommand NavigateLibraryCommand { get; }

        public MainViewModel(INavigationService nav)
        {
            Navigation = nav;

            NavigateHomeCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<HomeViewModel>();
                (Navigation.CurrentView as HomeViewModel)?.RefreshLists();

            });

            NavigateLoginCommand = new RelayCommand(o => {
                IsHeaderVisible = false;
                SearchText = string.Empty;
                Navigation.NavigateTo<LoginViewModel>();
            });

            NavigateLibraryCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<LibraryViewModel>();
            });

            // NOTA: navegación inicial en App.xaml.cs -> OnStartup
            // para evitar dependencia circular con LoginViewModel.
        }
    }
}