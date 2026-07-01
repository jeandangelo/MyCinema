namespace MyCinema.Core
{
    public class FileDialogService : IFileDialogService
    {
        public string OpenVideoFileDialog()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Archivos de Video|*.mp4;*.mkv;*.avi",
                Title = "Selecciona la película en tu PC"
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
