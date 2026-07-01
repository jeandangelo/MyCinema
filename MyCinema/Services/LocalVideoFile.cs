namespace MyCinema.Services
{
    // Representa un archivo de video encontrado en la carpeta sincronizada por rclone.
    public class LocalVideoFile
    {
        public string FileName { get; set; }
        public string FullPath { get; set; }
    }
}
