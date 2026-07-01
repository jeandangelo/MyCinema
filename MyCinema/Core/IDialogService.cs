namespace MyCinema.Core
{
    // Abstrae MessageBox.Show para que los ViewModels no dependan
    // directamente de System.Windows (testabilidad / MVVM).
    public interface IDialogService
    {
        void ShowMessage(string message);
    }
}