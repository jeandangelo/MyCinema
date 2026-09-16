using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    // Extrae un frame con ffmpeg y lo cachea en %LOCALAPPDATA%\MyCinema\thumbs.
    // Un solo frame por escena: el -ss ANTES del -i hace input-seek (lee poco),
    // barato incluso sobre la unidad rclone. Falla en silencio -> placeholder.
    public class ThumbnailService : IThumbnailService
    {
        private readonly string _cacheDir;
        private readonly string _ffmpeg;

        public ThumbnailService()
        {
            var baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyCinema");
            _cacheDir = Path.Combine(baseDir, "thumbs");
            Directory.CreateDirectory(_cacheDir);
            _ffmpeg = ResolverFfmpeg(baseDir);
        }

        // Orden: settings.json ("ffmpeg") > C:\ffmpeg\bin > "ffmpeg" en PATH.
        private static string ResolverFfmpeg(string baseDir)
        {
            try
            {
                var settings = Path.Combine(baseDir, "settings.json");
                if (File.Exists(settings))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(settings));
                    if (doc.RootElement.TryGetProperty("ffmpeg", out var p)
                        && !string.IsNullOrWhiteSpace(p.GetString()))
                        return p.GetString();
                }
            }
            catch { /* config corrupta: seguimos con los defaults */ }

            const string conocido = @"C:\ffmpeg\bin\ffmpeg.exe";
            return File.Exists(conocido) ? conocido : "ffmpeg";
        }

        public async Task<string> GetThumbnailAsync(string filePath, TimeSpan at, string cacheKey)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;

            var safe = string.Join("_", cacheKey.Split(Path.GetInvalidFileNameChars()));
            var dest = Path.Combine(_cacheDir, safe + ".jpg");
            if (File.Exists(dest) && new FileInfo(dest).Length > 0) return dest;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _ffmpeg,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };
                psi.ArgumentList.Add("-y");
                psi.ArgumentList.Add("-ss"); psi.ArgumentList.Add(at.TotalSeconds.ToString("0.000",
                    System.Globalization.CultureInfo.InvariantCulture));
                psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(filePath.Replace('\\', '/'));
                psi.ArgumentList.Add("-frames:v"); psi.ArgumentList.Add("1");
                psi.ArgumentList.Add("-vf"); psi.ArgumentList.Add("scale=320:-1");
                psi.ArgumentList.Add(dest);

                using var proc = Process.Start(psi);
                if (proc == null) return null;

                // Un frame no debería tardar; si la unidad no responde, cortamos.
                using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(25));
                try { await proc.WaitForExitAsync(cts.Token); }
                catch (OperationCanceledException) { try { proc.Kill(true); } catch { } return null; }

                return (File.Exists(dest) && new FileInfo(dest).Length > 0) ? dest : null;
            }
            catch { return null; }
        }
    }
}
