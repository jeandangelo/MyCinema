using MyCinema.ViewModels;
using System;

namespace MyCinema.Core
{
    public class NavigationService : ObservableObject, INavigationService
    {
        private readonly Func<Type, ViewModelBase> _viewModelFactory;
        private ViewModelBase _currentView;

        // Esta es la propiedad que bindearemos en el MainView para el ContentControl
        public ViewModelBase CurrentView
        {
            get => _currentView;
            private set => SetProperty(ref _currentView, value);
        }

        // El constructor recibe la "fábrica" desde el contenedor de dependencias
        public NavigationService(Func<Type, ViewModelBase> viewModelFactory)
        {
            _viewModelFactory = viewModelFactory;
        }

        // Método genérico para navegar: NavigateTo<HomeViewModel>()
        public void NavigateTo<TViewModel>() where TViewModel : ViewModelBase
        {
            // Invocamos la fábrica para obtener la instancia del ViewModel desde el DI
            var viewModel = _viewModelFactory.Invoke(typeof(TViewModel));
            CurrentView = viewModel;
        }
    }
}