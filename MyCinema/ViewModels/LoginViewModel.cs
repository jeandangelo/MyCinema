using MyCinema.Core;

namespace MyCinema.ViewModels
{
    public class LoginViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        public RelayCommand LoginCommand { get; }

        public LoginViewModel(INavigationService navigation, MainViewModel mainViewModel)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            LoginCommand = new RelayCommand(o =>
            {
                _mainViewModel.IsHeaderVisible = true;
                _navigation.NavigateTo<HomeViewModel>();
            });
        }
    }
}