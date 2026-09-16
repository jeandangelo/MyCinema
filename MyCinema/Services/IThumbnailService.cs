using System;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    // Genera (y cachea) un frame de una escena para el etiquetador por lotes.
    public interface IThumbnailService
    {
        // Devuelve la ruta local del thumbnail (jpg) del frame en `at` de
        // `filePath`, generándolo con ffmpeg si no está en caché. null si no se
        // pudo (archivo offline, ffmpeg ausente, etc.): la UI muestra placeholder.
        Task<string> GetThumbnailAsync(string filePath, TimeSpan at, string cacheKey);
    }
}
