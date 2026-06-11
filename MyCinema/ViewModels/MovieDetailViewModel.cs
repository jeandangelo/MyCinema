using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class MovieDetailViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IGoogleDriveService _driveService;
        private readonly IDatabaseService _databaseService;

        public Movie SelectedMovie => _mainViewModel.SelectedMovie;

        private bool _isFileLinked;
        public bool IsFileLinked
        {
            get => _isFileLinked;
            set => SetProperty(ref _isFileLinked, value);
        }

        private bool _isSelectorVisible;
        public bool IsSelectorVisible
        {
            get => _isSelectorVisible;
            set => SetProperty(ref _isSelectorVisible, value);
        }

        public ObservableCollection<Google.Apis.Drive.v3.Data.File> AvailableDriveFiles { get; } = new ObservableCollection<Google.Apis.Drive.v3.Data.File>();

        // Comandos
        public RelayCommand PlayMovieCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand LinkFileCommand { get; }
        public RelayCommand SelectDriveFileCommand { get; }
        public RelayCommand CancelSelectionCommand { get; }
        public RelayCommand UnlinkFileCommand { get; }

        public MovieDetailViewModel(INavigationService navigation, MainViewModel mainViewModel, IGoogleDriveService driveService, IDatabaseService databaseService)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _driveService = driveService;
            _databaseService = databaseService;

            // --- INICIALIZACIÓN DE COMANDOS ---

            GoBackCommand = new RelayCommand(o => _navigation.NavigateTo<HomeViewModel>());

            PlayMovieCommand = new RelayCommand(o => {
                if (IsFileLinked && !string.IsNullOrEmpty(SelectedMovie.VideoUrl))
                {
                    _mainViewModel.PlayingMoviePath = SelectedMovie.VideoUrl;
                    _mainViewModel.IsHeaderVisible = false;
                    _navigation.NavigateTo<PlayerViewModel>();
                }
                else
                {
                    System.Windows.MessageBox.Show("Debes vincular un archivo de video primero.");
                }
            });

            LinkFileCommand = new RelayCommand(async o => await OpenFileSelector());

            // CORRECCIÓN: Ahora es un comando asíncrono para poder pedir el token a Google
            SelectDriveFileCommand = new RelayCommand(async param => await OnFileSelected(param));

            CancelSelectionCommand = new RelayCommand(o => IsSelectorVisible = false);

            _ = LoadSavedLinkAsync();

            UnlinkFileCommand = new RelayCommand(async o => {
                // 1. Limpiamos la memoria temporal
                SelectedMovie.VideoUrl = string.Empty;
                IsFileLinked = false;

                // 2. Limpiamos la base de datos (pasamos textos vacíos)
                await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, string.Empty, string.Empty);
            });
        }

        private async Task LoadSavedLinkAsync()
        {
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            if (savedMovie != null && !string.IsNullOrEmpty(savedMovie.FilePath))
            {
                SelectedMovie.VideoUrl = savedMovie.FilePath;
                IsFileLinked = true;
            }
        }

        private async Task OpenFileSelector()
        {
            // Abrimos el explorador nativo de Windows
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Archivos de Video|*.mp4;*.mkv;*.avi",
                Title = "Selecciona la película en tu PC"
            };

            if (dialog.ShowDialog() == true)
            {
                string localFilePath = dialog.FileName;

                // Guardamos la ruta local (Ej: C:\Videos\Pelicula.mp4)
                SelectedMovie.VideoUrl = localFilePath;
                IsFileLinked = true;
                IsSelectorVisible = false;

                // Lo guardamos en SQLite
                await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, "LOCAL", localFilePath);
            }
        }

        // CORRECCIÓN: Transformamos esto en una Tarea asíncrona (Task)
        private async Task OnFileSelected(object parameter)
        {
            if (parameter is Google.Apis.Drive.v3.Data.File selectedDriveFile)
            {
                // === AQUI ESTÁ LA CONEXIÓN CORRECTA ===
                // Llamamos a nuestro servicio que genera el token seguro de acceso directo
                string urlParaReproducir = await _driveService.GetDirectStreamLinkAsync(selectedDriveFile.Id);

                SelectedMovie.VideoUrl = urlParaReproducir;
                IsFileLinked = true;
                IsSelectorVisible = false;

                // Guardamos en la base de datos local
                _ = _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, selectedDriveFile.Id, urlParaReproducir);
            }
        }
    }
}