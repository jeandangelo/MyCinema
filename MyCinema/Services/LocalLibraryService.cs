using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public class LocalLibraryService : ILocalLibraryService
    {
        // La ruta vive en appsettings.local.json ("movies_root"), leída por
        // AppConfig al arrancar. Se consulta en cada escaneo (no se cachea en
        // un campo) para no fijar el valor antes de que AppConfig.Cargar corra.
        private static string RootFolder => Core.AppConfig.MoviesRoot;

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