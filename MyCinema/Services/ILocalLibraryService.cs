using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface ILocalLibraryService
    {
        // Escanea la carpeta de películas (unidad rclone) con timeout.
        // Nunca lanza: los problemas vuelven en ResultadoEscaneo.Error.
        Task<ResultadoEscaneo> EscanearAsync();
    }
}
