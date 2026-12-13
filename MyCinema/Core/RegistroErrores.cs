using System;
using System.IO;

namespace MyCinema.Core
{
    // ÚNICO lugar que escribe en %LOCALAPPDATA%\MyCinema\logs\crash.log.
    //
    // Vive en Core (y no en App) para que cualquier capa pueda registrar un
    // error sin depender de la clase App: los ViewModels no deberían saber
    // nada de la aplicación WPF que los aloja.
    public static class RegistroErrores
    {
        public static string RutaLog => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCinema", "logs", "crash.log");

        public static void Registrar(string origen, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RutaLog));
                File.AppendAllText(RutaLog,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {origen}: {ex}\n\n");
            }
            catch { /* el log nunca debe tirar la app */ }
        }
    }
}
