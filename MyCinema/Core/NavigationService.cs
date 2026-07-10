using MyCinema.ViewModels;
using System;
using System.Collections.Generic;

namespace MyCinema.Core
{
    public class NavigationService : ObservableObject, INavigationService
    {
        private readonly Func<Type, ViewModelBase> _viewModelFactory;
        private ViewModelBase _currentView;

        // Historial de tipos de vista (no instancias: al volver se crea un
        // ViewModel fresco que recarga sus listas; el contexto compartido,
        // como SelectedMovie, vive en MainViewModel y sobrevive el viaje).
        private readonly List<Type> _historial = new();
        private const int MaxHistorial = 20;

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
            // La vista actual pasa al historial (salvo repetir la misma vista).
            var destino = typeof(TViewModel);
            if (CurrentView != null && CurrentView.GetType() != destino)
            {
                _historial.Add(CurrentView.GetType());
                if (_historial.Count > MaxHistorial)
                    _historial.RemoveAt(0);
            }
            CurrentView = _viewModelFactory.Invoke(destino);
        }

        // Vuelve a la vista anterior (la X del reproductor regresa al Banco de
        // Escenas o al MovieDetail desde donde se abrió, no siempre al Home).
        public void GoBack()
        {
            if (_historial.Count == 0)
            {
                CurrentView = _viewModelFactory.Invoke(typeof(HomeViewModel));
                return;
            }
            var anterior = _historial[^1];
            _historial.RemoveAt(_historial.Count - 1);
            CurrentView = _viewModelFactory.Invoke(anterior);  // sin re-apilar
        }
    }
}
