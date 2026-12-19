namespace MyCinema.Core
{
    public class FileDialogService : IFileDialogService
    {
        public string OpenImageFileDialog()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
                Title = "Selecciona una foto de perfil"
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}