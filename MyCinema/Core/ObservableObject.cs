using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MyCinema.Core
{
    // Esta clase permite que tus propiedades "notifiquen" cambios a la Vista (XAML)
    public class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        // El atributo [CallerMemberName] hace que no necesites escribir el nombre 
        // de la propiedad cada vez; C# lo detecta automáticamente.
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // Método de utilidad para simplificar la actualización de propiedades
        protected bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(storage, value)) return false;
            storage = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}