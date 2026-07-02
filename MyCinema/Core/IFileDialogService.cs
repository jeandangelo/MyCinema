namespace MyCinema.Core
{
    // Abstrae el OpenFileDialog de Windows para que los ViewModels
    // no dependan directamente de Microsoft.Win32 (testabilidad / MVVM).
    public interface IFileDialogService
    {
        /// <summary>
        /// Muestra el diálogo nativo para elegir un archivo de video.
        /// Devuelve la ruta completa o null si el usuario cancela.
        /// </summary>
        string OpenVideoFileDialog();
        /// <summary>
        /// Muestra el diálogo nativo para elegir una imagen (avatar).
        /// Devuelve la ruta completa o null si el usuario cancela.
        /// </summary>
        string OpenImageFileDialog();
    }
}
