using MyCinema.Core;
using MyCinema.Services;

namespace MyCinema.ViewModels
{
    // Una fila de la vista "Agregar": un archivo de la carpeta de películas
    // y, si ya está vinculado, a qué película.
    //
    // Envuelve a LocalVideoFile (dato puro del escaneo) y le suma lo que la
    // pantalla necesita: textos listos y el estado de vínculo, que cambia
    // mientras la vista está abierta (por eso notifica).
    public class ArchivoItem : ObservableObject
    {
        public LocalVideoFile Archivo { get; }

        public string Nombre => Archivo.FileName;

        public string Detalle => Archivo.Bytes > 0
            ? $"{Archivo.RelativePath} · {FormatearTamano(Archivo.Bytes)}"
            : Archivo.RelativePath;

        // Lo que se deduce del nombre ("Oldboy.2003.1080p" → "Oldboy", 2003).
        public string Sugerencia { get; }
        public int? AnioSugerido { get; }

        private int? _linkedTmdbId;
        public int? LinkedTmdbId
        {
            get => _linkedTmdbId;
            set
            {
                if (!SetProperty(ref _linkedTmdbId, value)) return;
                OnPropertyChanged(nameof(EstaVinculado));
            }
        }

        private string _linkedTitle;
        public string LinkedTitle
        {
            get => _linkedTitle;
            set
            {
                if (!SetProperty(ref _linkedTitle, value)) return;
                OnPropertyChanged(nameof(VinculadoTexto));
            }
        }

        public bool EstaVinculado => LinkedTmdbId.HasValue;
        public string VinculadoTexto => $"✓ {LinkedTitle ?? "Vinculado"}";

        public ArchivoItem(LocalVideoFile archivo)
        {
            Archivo = archivo;
            (Sugerencia, AnioSugerido) = NombreArchivo.Sugerencia(archivo.FileName);
        }

        private static string FormatearTamano(long bytes)
        {
            double gb = bytes / (1024.0 * 1024 * 1024);
            return gb >= 1 ? $"{gb:0.0} GB" : $"{bytes / (1024 * 1024)} MB";
        }
    }
}
