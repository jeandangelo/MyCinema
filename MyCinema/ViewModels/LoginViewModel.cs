using MyCinema.Core;

namespace MyCinema.ViewModels
{
    public class LoginViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        public RelayCommand LoginCommand { get; }

        public LoginViewModel(INavigationService navigation)
        {
            _navigation = navigation;

            // Al loguear, le pedimos al MainViewModel que cambie a Home a través de su comando
            // O usamos el servicio de navegación directamente
            LoginCommand = new RelayCommand(o => {
                // Buscamos el MainViewModel para activar el header
                if (System.Windows.Application.Current.MainWindow.DataContext is MainViewModel mainVM)
                {
                    mainVM.IsHeaderVisible = true;
                }
                _navigation.NavigateTo<HomeViewModel>();
            });
        }
    }
}