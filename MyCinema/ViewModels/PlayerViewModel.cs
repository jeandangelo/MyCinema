using MyCinema.Core;

namespace MyCinema.ViewModels
{
    public class PlayerViewModel : ViewModelBase
    {
        private readonly MainViewModel _mainViewModel;

        // Esta es la propiedad que el reproductor buscará
        public string MovieUrl => _mainViewModel.PlayingMoviePath;

        public PlayerViewModel(MainViewModel mainViewModel)
        {
            _mainViewModel = mainViewModel;
        }
    }
}