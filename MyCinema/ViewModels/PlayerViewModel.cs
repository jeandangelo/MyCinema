using MyCinema.Core;

namespace MyCinema.ViewModels
{
    public class PlayerViewModel : ViewModelBase
    {
        private readonly MainViewModel _mainViewModel;

        // URL o ruta local del video a reproducir
        public string MovieUrl => _mainViewModel.PlayingMoviePath;

        // Segundo exacto desde el que debe arrancar (0 = desde el principio)
        public double StartAtSeconds => _mainViewModel.StartAtSeconds;

        public PlayerViewModel(MainViewModel mainViewModel)
        {
            _mainViewModel = mainViewModel;
        }
    }
}