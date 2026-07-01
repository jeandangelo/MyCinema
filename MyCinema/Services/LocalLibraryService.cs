using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public class LocalLibraryService : ILocalLibraryService
    {
        // TODO: Ajusta esta ruta a tu carpeta sincronizada por rclone.
        // Más adelante se puede mover a appsettings.json o a configuración de usuario.
        private const string RootFolder = @"X:\Peliculas";

        private static readonly string[] VideoExtensions = { ".mp4", ".mkv", ".avi" };

        public Task<List<LocalVideoFile>> ScanFolderAsync()
        {
            if (!Directory.Exists(RootFolder))
                return Task.FromResult(new List<LocalVideoFile>());

            var files = Directory.EnumerateFiles(RootFolder, "*.*", SearchOption.AllDirectories)
                .Where(f => VideoExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Select(f => new LocalVideoFile
                {
                    FileName = Path.GetFileNameWithoutExtension(f),
                    FullPath = f
                })
                .ToList();

            return Task.FromResult(files);
        }
    }
}