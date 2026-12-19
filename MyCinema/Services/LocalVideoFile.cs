namespace MyCinema.Services
{
    // Un archivo de video encontrado en la carpeta de películas (rclone).
    public class LocalVideoFile
    {
        public string FileName { get; set; }       // nombre sin extensión
        public string FullPath { get; set; }       // lo que se guarda en LocalMovie.FilePath
        public string RelativePath { get; set; }   // lo que se muestra (más corto)
        public long Bytes { get; set; }
    }

    // Resultado de escanear la carpeta. Error != null => no se pudo leer la
    // RAÍZ (no hay nada que mostrar). CarpetasConError = subcarpetas que
    // fallaron y se saltaron: el resto de la lista sigue sirviendo.
    public class ResultadoEscaneo
    {
        public List<LocalVideoFile> Archivos { get; init; } = new();
        public List<string> CarpetasConError { get; init; } = new();
        public string Error { get; init; }
    }
}
