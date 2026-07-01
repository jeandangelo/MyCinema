using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface ILocalLibraryService
    {
        // Escanea la carpeta sincronizada (rclone) y devuelve los videos encontrados.
        Task<List<LocalVideoFile>> ScanFolderAsync();
    }
}