using MyCinema.Models;

namespace MyCinema.Core
{
    // Único lugar donde se traduce LocalMovie (BD) -> Movie (UI).
    // Evita el bug de la URL anidada y mantiene consistente el mapeo.
    public static class MovieMapper
    {
        public static Movie ToMovie(this LocalMovie l)
        {
            double.TryParse(l.Rating, out double vote);

            var m = new Movie
            {
                Id = l.TmdbId,
                Title = l.Title,
                Overview = l.Overview,
                VideoUrl = l.FilePath,               // ruta local (rclone)
                VoteAverage = vote,
                ReleaseDate = string.IsNullOrEmpty(l.Year) ? null : $"{l.Year}-01-01"
            };

            m.SetImageUrl(l.ImageUrl);               // URL de póster ya guardada
            return m;
        }
    }
}