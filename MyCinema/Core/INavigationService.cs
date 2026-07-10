using MyCinema.ViewModels;

namespace MyCinema.Core
{
    public interface INavigationService
    {
        ViewModelBase CurrentView { get; }
        void NavigateTo<TViewModel>() where TViewModel : ViewModelBase;

        // Vuelve a la vista anterior (Home si el historial está vacío).
        void GoBack();
    }
}