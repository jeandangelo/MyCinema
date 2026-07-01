using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System.IO;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class MovieDetailViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly IDatabaseService _databaseService;
        private readonly IFileDialogService _fileDialogService;
        private readonly IDialogService _dialogService;

        public Movie SelectedMovie => _mainViewModel.SelectedMovie;

        private bool _isFileLinked;
        public bool IsFileLinked
        {
            get => _isFileLinked;
            set => SetProperty(ref _isFileLinked, value);
        }

        // Comandos
        public RelayCommand PlayMovieCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand LinkFileCommand { get; }
        public RelayCommand UnlinkFileCommand { get; }

        public MovieDetailViewModel(
            INavigationService navigation,
            MainViewModel mainViewModel,
            IDatabaseService databaseService,
            IFileDialogService fileDialogService,
            IDialogService dialogService)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _databaseService = databaseService;
            _fileDialogService = fileDialogService;
            _dialogService = dialogService;

            GoBackCommand = new RelayCommand(o => _navigation.NavigateTo<HomeViewModel>());

            PlayMovieCommand = new RelayCommand(async o => await PlayMovieAsync());

            LinkFileCommand = new RelayCommand(async o => await OpenFileSelector());

            UnlinkFileCommand = new RelayCommand(async o =>
            {
                SelectedMovie.VideoUrl = string.Empty;
                IsFileLinked = false;
                await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, string.Empty);
            });

            _ = LoadSavedLinkAsync();
        }

        private async Task PlayMovieAsync()
        {
            if (!IsFileLinked || string.IsNullOrEmpty(SelectedMovie.VideoUrl))
            {
                _dialogService.ShowMessage("Debes vincular un archivo de video primero.");
                return;
            }

            // Cargamos el progreso guardado para esta película
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);
            double startAt = savedMovie?.ProgressSeconds ?? 0;

            // Lo dejamos en MainViewModel para que PlayerViewModel lo lea
            _mainViewModel.PlayingMoviePath = SelectedMovie.VideoUrl;
            _mainViewModel.StartAtSeconds = startAt;
            _mainViewModel.IsHeaderVisible = false;

            _navigation.NavigateTo<PlayerViewModel>();
        }

        private async Task LoadSavedLinkAsync()
        {
            var savedMovie = await _databaseService.GetMovieByTmdbIdAsync(SelectedMovie.Id);

            if (savedMovie != null
                && !string.IsNullOrEmpty(savedMovie.FilePath)
                && File.Exists(savedMovie.FilePath))
            {
                SelectedMovie.VideoUrl = savedMovie.FilePath;
                IsFileLinked = true;
            }
            else
            {
                IsFileLinked = false;
            }
        }

        private async Task OpenFileSelector()
        {
            string localFilePath = _fileDialogService.OpenVideoFileDialog();

            if (string.IsNullOrEmpty(localFilePath))
                return;

            SelectedMovie.VideoUrl = localFilePath;
            IsFileLinked = true;

            await _databaseService.UpdateMovieLinkAsync(SelectedMovie.Id, localFilePath);
        }
    }
}