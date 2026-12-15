using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    // Lee la carpeta de películas para la vista "Agregar".
    //
    // Es el mismo enfoque que Biblioteca/ArchivosLocales en MyCinemaServer,
    // que ya se probó contra la unidad rclone real:
    //  - Recorrido carpeta por carpeta (no un EnumerateFiles recursivo): sobre
    //    el montaje, leer un directorio puede fallar de forma transitoria, y con
    //    la enumeración recursiva UN fallo tiraba el escaneo entero. Aquí cada
    //    carpeta se reintenta una vez y, si sigue fallando, se salta y se avisa.
    //  - Timeout global en un hilo de fondo: un montaje colgado no puede
    //    congelar la ventana (la misma regla que AccesoArchivos).
    public class LocalLibraryService : ILocalLibraryService
    {
        // Se consulta en cada escaneo (no se cachea) para no fijar el valor
        // antes de que AppConfig.Cargar corra.
        private static string RootFolder => Core.AppConfig.MoviesRoot;

        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

        // Las que LibVLC reproduce sin problema.
        private static readonly HashSet<string> Extensiones =
            new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".avi", ".m4v", ".mov", ".webm" };

        public async Task<ResultadoEscaneo> EscanearAsync()
        {
            string raiz = RootFolder;
            var archivos = new List<LocalVideoFile>();
            var conError = new List<string>();
            using var cts = new CancellationTokenSource(Timeout);

            var trabajo = Task.Run(() =>
            {
                var pendientes = new Queue<string>();
                pendientes.Enqueue(raiz);
                while (pendientes.Count > 0 && !cts.IsCancellationRequested)
                {
                    var dir = pendientes.Dequeue();
                    var (entradas, motivo) = LeerDirectorio(dir);
                    if (entradas == null)
                    {
                        if (dir == raiz)
                            return $"No se pudo leer {raiz} ({motivo}).\nRevisa que la unidad rclone esté montada.";
                        lock (archivos) conError.Add(Path.GetRelativePath(raiz, dir));
                        continue;
                    }
                    foreach (var info in entradas)
                    {
                        if (info is DirectoryInfo) { pendientes.Enqueue(info.FullName); continue; }
                        if (!Extensiones.Contains(info.Extension)) continue;
                        // lock: si vence el timeout, se lee la lista mientras
                        // este hilo todavía puede estar agregando.
                        lock (archivos)
                            archivos.Add(new LocalVideoFile
                            {
                                FileName = Path.GetFileNameWithoutExtension(info.Name),
                                FullPath = info.FullName,
                                RelativePath = Path.GetRelativePath(raiz, info.FullName),
                                Bytes = info is FileInfo f ? Largo(f) : 0,
                            });
                    }
                }
                return cts.IsCancellationRequested
                    ? $"La carpeta tardó más de {Timeout.TotalSeconds:0} s en responder; se muestra lo que alcanzó a leer."
                    : null;
            });

            string error;
            try { error = await trabajo.WaitAsync(Timeout + TimeSpan.FromSeconds(2)); }
            catch (TimeoutException) { error = $"{raiz} no respondió en {Timeout.TotalSeconds:0} s."; }

            lock (archivos)
            {
                var copia = archivos.OrderBy(a => a.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();
                var saltadas = conError.ToList();
                // Si se leyó algo, el error de tiempo pasa a ser un aviso: la lista parcial sirve.
                if (error != null && copia.Count > 0) saltadas.Add("(tiempo agotado: lista incompleta)");
                return new ResultadoEscaneo
                {
                    Archivos = copia,
                    CarpetasConError = saltadas,
                    Error = copia.Count == 0 ? error : null,
                };
            }
        }

        // null = no se pudo leer ni al segundo intento. DirectoryInfo trae
        // tipo y tamaño en la misma lectura (sin una consulta extra por archivo
        // sobre la unidad de red).
        private static (List<FileSystemInfo> Entradas, string Motivo) LeerDirectorio(string dir)
        {
            string motivo = null;
            for (int intento = 1; intento <= 2; intento++)
            {
                try
                {
                    return (new DirectoryInfo(dir)
                        .EnumerateFileSystemInfos("*", new EnumerationOptions { IgnoreInaccessible = true })
                        .ToList(), null);
                }
                catch (Exception e)
                {
                    motivo = $"{e.GetType().Name}: {e.Message}";
                    if (intento == 1) Thread.Sleep(500);
                }
            }
            return (null, motivo);
        }

        private static long Largo(FileInfo f)
        {
            try { return f.Length; } catch { return 0; }
        }
    }
}
