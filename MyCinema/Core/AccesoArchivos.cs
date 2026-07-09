using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.Core
{
    // Única autoridad del chequeo "¿el archivo de video responde?" sobre la
    // unidad rclone (X:). Corre en segundo plano, con timeout, y si la
    // primera consulta falla enumera el directorio para despertar el montaje
    // antes de reintentar. Sin el timeout, un montaje colgado congela la UI.
    public static class AccesoArchivos
    {
        public static async Task<bool> AccesibleAsync(string path,
            TimeSpan? timeout = null)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                var chequeo = Task.Run(() =>
                {
                    if (File.Exists(path)) return true;
                    try
                    {
                        var dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir))
                            Directory.EnumerateFiles(dir).FirstOrDefault();
                    }
                    catch { /* el directorio tampoco responde; cae al reintento */ }
                    return File.Exists(path);
                });
                return await chequeo.WaitAsync(timeout ?? TimeSpan.FromSeconds(8));
            }
            catch (TimeoutException)
            {
                return false;
            }
        }
    }
}
