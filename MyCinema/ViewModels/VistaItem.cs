using System;
using System.Globalization;

namespace MyCinema.ViewModels
{
    // Una fila del diario en la ficha: "La viste el 13 dic 2026".
    // Guarda el Id del WatchEntry para poder borrarla si se cargó por error.
    public class VistaItem
    {
        private static readonly CultureInfo _es = new CultureInfo("es-ES");

        public int Id { get; init; }
        public DateTime Fecha { get; init; }

        public string FechaDisplay => "Vista el " + Fecha.ToString("d MMM yyyy", _es);
    }
}
