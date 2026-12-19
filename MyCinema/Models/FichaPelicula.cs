using System.Collections.Generic;

namespace MyCinema.Models
{
    // Lo que muestra la ficha de una película además de lo que ya trae Movie:
    // fondo, reparto, tráiler y recomendaciones. Sale de UNA llamada a TMDB
    // (append_to_response=credits,videos,recommendations), igual que la ficha
    // de MyCinemaServer (Catalogo/Tmdb.FichaAsync).
    //
    // Es un modelo "slim" pensado para la UI: ya trae las URLs armadas y
    // textos listos, para que el XAML solo bindee y no tenga lógica.
    public class FichaPelicula
    {
        public string BackdropUrl { get; set; }       // null si TMDB no tiene
        public string Tagline { get; set; }
        public string Meta { get; set; }              // "2003 · 2 h 0 min · Drama, Thriller"
        public string Direccion { get; set; }         // "Dirección: Park Chan-wook"
        public string TrailerUrl { get; set; }        // YouTube, o null
        public List<Persona> Reparto { get; set; } = new();
        public List<Movie> Recomendaciones { get; set; } = new();
    }

    public class Persona
    {
        public string Nombre { get; set; }
        public string Personaje { get; set; }
        public string FotoUrl { get; set; }           // null => se muestra la inicial
        public string Inicial => string.IsNullOrEmpty(Nombre) ? "?" : Nombre[..1].ToUpperInvariant();
    }
}
