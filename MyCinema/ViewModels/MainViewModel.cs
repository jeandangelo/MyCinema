using MyCinema.Core;
using MyCinema.Models;
using System;
using System.ComponentModel;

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

        // ¿Esta reproducción es una ESCENA del banco, y no la película?
        //
        // El player guarda progreso contra SelectedMovie, así que abrir una
        // escena del minuto 45 y cerrarla dejaba el progreso de la película en
        // el minuto 45 y se perdía el punto real donde ibas. Ver una escena es
        // CONSULTAR, no avanzar en la película.
        //
        // Se enciende en cada punto que reproduce una escena y se apaga en la
        // reproducción normal, para que no quede pegado de una vez anterior.
        private bool _modoEscena;
        public bool ModoEscena
        {
            get => _modoEscena;
            set => SetProperty(ref _modoEscena, value);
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
        private readonly ISesionRecordada _sesionRecordada;

        private INavigationService _navigation;
        public INavigationService Navigation
        {
            get => _navigation;
            set => SetProperty(ref _navigation, value);
        }

        // ── Menú: qué sección está activa ────────────────────────────────────
        // El menú subraya la sección en la que estás. Se DERIVA de la vista
        // actual (no se guarda aparte), así no puede quedar desincronizado:
        // da igual si llegaste por el menú, por "atrás" o desde una ficha.
        // Pantallas que no son secciones (ficha, reproductor) no marcan nada.
        public bool SeccionInicio => Navigation?.CurrentView is HomeViewModel;
        public bool SeccionBiblioteca => Navigation?.CurrentView is LibraryViewModel;
        public bool SeccionVistas => Navigation?.CurrentView is VistasViewModel;
        public bool SeccionAgregar => Navigation?.CurrentView is AgregarViewModel;
        public bool SeccionEscenas => Navigation?.CurrentView is SceneBankViewModel or EtiquetadorViewModel;

        private void AlCambiarVista(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(INavigationService.CurrentView)) return;
            OnPropertyChanged(nameof(SeccionInicio));
            OnPropertyChanged(nameof(SeccionBiblioteca));
            OnPropertyChanged(nameof(SeccionVistas));
            OnPropertyChanged(nameof(SeccionAgregar));
            OnPropertyChanged(nameof(SeccionEscenas));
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
        public RelayCommand NavigateVistasCommand { get; }
        public RelayCommand NavigateSceneBankCommand { get; }
        public RelayCommand NavigateEtiquetadorCommand { get; }
        public RelayCommand NavigateAgregarCommand { get; }

        public MainViewModel(INavigationService nav, ISessionService session, ISesionRecordada sesionRecordada)
        {
            Navigation = nav;
            _session = session;
            _sesionRecordada = sesionRecordada;

            if (nav is INotifyPropertyChanged observable)
                observable.PropertyChanged += AlCambiarVista;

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
                _sesionRecordada.Olvidar();       // y la olvidamos: el próximo arranque pide perfil
                IsHeaderVisible = false;
                SearchText = string.Empty;
                Navigation.NavigateTo<ProfileSelectionViewModel>();
            });

            NavigateLibraryCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<LibraryViewModel>();
            });

            NavigateVistasCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<VistasViewModel>();
            });

            NavigateSceneBankCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<SceneBankViewModel>();
            });

            NavigateEtiquetadorCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<EtiquetadorViewModel>();
            });

            NavigateAgregarCommand = new RelayCommand(o => {
                IsHeaderVisible = true;
                SearchText = string.Empty;
                Navigation.NavigateTo<AgregarViewModel>();
            });

            // NOTA: navegación inicial en App.xaml.cs -> OnStartup
            // para evitar dependencia circular con LoginViewModel.
        }
    }
}