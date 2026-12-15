using System.Text.RegularExpressions;

namespace MyCinema.Core
{
    // Adivina qué película es un archivo a partir de su nombre, para que la
    // vista "Agregar" arranque la búsqueda en TMDB ya escrita.
    //
    //   "Oldboy.2003.1080p.BluRay.x264-YIFY" → ("Oldboy", "2003")
    //   "Amores Perros (2000) [720p]"         → ("Amores Perros", "2000")
    //   "1917.2019.1080p"                     → ("1917", "2019")
    //
    // Es el mismo algoritmo que Biblioteca/ArchivosLocales.Sugerencia en
    // MyCinemaServer. Duplicación deliberada (como AccesoArchivos): son dos
    // repos que no comparten código, y la regla es chica y estable.
    // Es una clase estática y pura (sin disco, sin UI): se puede probar sola.
    public static class NombreArchivo
    {
        private static readonly Regex Anio =
            new(@"[\[\(]?\b(19[2-9]\d|20[0-4]\d)\b[\]\)]?", RegexOptions.Compiled);

        // A partir de la primera marca técnica, lo que sigue es ruido de release.
        private static readonly Regex Tecnico = new(
            @"\b(2160p|1080p|720p|480p|4k|uhd|hdr|bluray|blu-ray|brrip|bdrip|webrip|web-dl|web|dvdrip|hdrip|x264|x265|h264|h265|hevc|aac|ac3|dts|remux|proper|repack|extended|unrated|subs?|dual|latino|castellano|vose?)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Espacios = new(@"\s{2,}", RegexOptions.Compiled);
        private static readonly Regex Parentesis = new(@"[\[\]\(\)\{\}]", RegexOptions.Compiled);

        public static (string Texto, int? Anio) Sugerencia(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return ("", null);

            var t = nombre.Replace('.', ' ').Replace('_', ' ');
            int? anio = null;

            var m = Anio.Match(t);
            // El año solo corta si no es lo primero (hay películas llamadas "1917").
            if (m.Success && m.Index > 0)
            {
                anio = int.Parse(m.Groups[1].Value);
                t = t[..m.Index];
            }

            var tec = Tecnico.Match(t);
            if (tec.Success && tec.Index > 0) t = t[..tec.Index];

            t = Parentesis.Replace(t, " ");
            t = Espacios.Replace(t, " ").Trim(' ', '-');
            return (t.Length > 0 ? t : nombre, anio);
        }
    }
}
