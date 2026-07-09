using System.Collections.Generic;
using MyCinema.Models;

namespace MyCinema.Core
{
    // Abstrae MessageBox.Show para que los ViewModels no dependan
    // directamente de System.Windows (testabilidad / MVVM).
    public interface IDialogService
    {
        void ShowMessage(string message);

        // Confirmación sí/no (ej: eliminar una escena).
        bool Confirm(string message);

        // Abre SceneMarkerDialog en modo edición, precargado con los valores
        // actuales. Devuelve los campos editados, o null si el usuario cancela.
        SceneEdit EditScene(SceneBankScene escena, Dictionary<string, List<string>> gruposDeTags);
    }
}
