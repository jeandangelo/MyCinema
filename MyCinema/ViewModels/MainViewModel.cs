using MyCinema.Core;
using MyCinema.Models;
using System;

namespace MyCinema.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        // --- PROPIEDADES DE ESTADO DEL REPRODUCTOR ---

        // Propiedad vital para solucionar el error CS1061
        // Aquí guardaremos el Link de Google Drive o la ruta local
        private string _playingMoviePath;
        public string PlayingMoviePath
        {
            get => _playingMoviePath;
            set => SetProperty(ref _playingMoviePath, value);
        }

        // Determina en qué segundo debe empezar el video al abrirse
        private double _startAtSeconds;
        public double StartAtSeconds
        {
            get => _startAtSeconds;
            set => SetProperty(ref _startAtSeconds, value);
        }

        // --- PROPIEDADES DE BÚSQUEDA Y NAVEGACIÓN ---
        private string _searchText;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    if (Navigation.CurrentView is HomeViewModel homeVM)
                    {
                        homeVM.PerformSearch(value);
                    }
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

        // --- COMANDOS ---
        public RelayCommand NavigateHomeCommand { get; }
        public RelayCommand NavigateLoginCommand { get; }
        public RelayCommand ClosePlayerCommand { get; set; }

        public MainViewModel(INavigationService nav)
        {
            Navigation = nav;

            // Inicialización de comandos de navegación
            NavigateHomeCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty; // <-- ESTO LIMPIA EL BUSCADOR
                Navigation.NavigateTo<HomeViewModel>();
            });

            NavigateLoginCommand = new RelayCommand(o => {
                IsHeaderVisible = false;
                SearchText = string.Empty;
                Navigation.NavigateTo<LoginViewModel>();
            });

            // Lógica para cerrar el reproductor
            // En el futuro, aquí podrás guardar 'o' (que son los segundos) en tu base de datos
            // para guardar el progreso "Continuar viendo".
            ClosePlayerCommand = new RelayCommand(o => {
                if (o is double currentSeconds)
                {
                    // Lógica para guardar progreso de la película...
                    Console.WriteLine($"El usuario cerró en el segundo: {currentSeconds}");
                }

                IsHeaderVisible = true;
                Navigation.NavigateTo<HomeViewModel>();
            });

            // Inicio por defecto de la aplicación
            IsHeaderVisible = false;
            Navigation.NavigateTo<LoginViewModel>();
        }
    }
}