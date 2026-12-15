using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    // Vista "Agregar película": la forma principal de vincular un archivo.
    //
    // Mismo flujo que la pestaña Agregar de MyCinemaServer, pero al revés que
    // el viejo botón de carpeta de la ficha:
    //   ANTES: elegías la película → abrías un explorador de archivos → buscabas
    //          el video a mano entre carpetas.
    //   AHORA: la app lista los videos que hay en la carpeta (y cuáles faltan
    //          por vincular) → eliges uno → la búsqueda en TMDB ya viene escrita
    //          con lo que se deduce del nombre → tocas la película correcta.
    // Se parte de lo que de verdad tienes en el disco, y no se puede vincular
    // un archivo que no esté dentro de la carpeta de películas.
    public class AgregarViewModel : ViewModelBase
    {
        private readonly ILocalLibraryService _biblioteca;
        private readonly IDatabaseService _db;
        private readonly IMovieService _tmdb;
        private readonly IDialogService _dialog;

        // Todo lo escaneado; la lista visible es un filtro de esto.
        private List<ArchivoItem> _todos = new();
        private List<string> _carpetasSaltadas = new();

        public ObservableCollection<ArchivoItem> Archivos { get; } = new();

        // ── Estado de la lista ───────────────────────────────────────────────
        private bool _cargando;
        public bool Cargando { get => _cargando; set => SetProperty(ref _cargando, value); }

        private string _aviso = "";
        public string Aviso
        {
            get => _aviso;
            set { if (SetProperty(ref _aviso, value)) OnPropertyChanged(nameof(HayAviso)); }
        }
        public bool HayAviso => !string.IsNullOrEmpty(Aviso);

        private string _resumen = "";
        public string Resumen { get => _resumen; set => SetProperty(ref _resumen, value); }

        // Por defecto solo se ven los que FALTAN: es la lista de tareas.
        private bool _verVinculados;
        public bool VerVinculados
        {
            get => _verVinculados;
            set { if (SetProperty(ref _verVinculados, value)) Pintar(); }
        }

        // ── Panel "¿Qué película es?" ────────────────────────────────────────
        private ArchivoItem _archivoElegido;
        public ArchivoItem ArchivoElegido
        {
            get => _archivoElegido;
            set { if (SetProperty(ref _archivoElegido, value)) OnPropertyChanged(nameof(PanelAbierto)); }
        }
        public bool PanelAbierto => ArchivoElegido != null;

        public ObservableCollection<Movie> Resultados { get; } = new();

        private string _estadoBusqueda = "";
        public string EstadoBusqueda { get => _estadoBusqueda; set => SetProperty(ref _estadoBusqueda, value); }

        // Al escribir se busca solo, esperando a que deje de teclear (350 ms)
        // para no consultar TMDB en cada letra.
        private string _textoBusqueda = "";
        public string TextoBusqueda
        {
            get => _textoBusqueda;
            set
            {
                if (!SetProperty(ref _textoBusqueda, value)) return;
                BuscarConPausaAsync(value).SinEsperar("buscar en TMDB");
            }
        }

        public RelayCommand RecargarCommand { get; }
        public RelayCommand AbrirPanelCommand { get; }
        public RelayCommand CerrarPanelCommand { get; }
        public RelayCommand ElegirPeliculaCommand { get; }
        public RelayCommand DesvincularCommand { get; }

        public AgregarViewModel(
            ILocalLibraryService biblioteca,
            IDatabaseService db,
            IMovieService tmdb,
            IDialogService dialog)
        {
            _biblioteca = biblioteca;
            _db = db;
            _tmdb = tmdb;
            _dialog = dialog;

            RecargarCommand = new RelayCommand(o => CargarAsync().SinEsperar("leer la carpeta de películas", _dialog),
                                               o => !Cargando);
            AbrirPanelCommand = new RelayCommand(o => AbrirPanel(o as ArchivoItem));
            CerrarPanelCommand = new RelayCommand(o => CerrarPanel());
            ElegirPeliculaCommand = new RelayCommand(o =>
                VincularAsync(o as Movie).SinEsperar("vincular el archivo", _dialog));
            DesvincularCommand = new RelayCommand(o =>
                DesvincularAsync(o as ArchivoItem).SinEsperar("desvincular el archivo", _dialog));

            CargarAsync().SinEsperar("leer la carpeta de películas", _dialog);
        }

        // ── Lista de archivos ────────────────────────────────────────────────

        private async Task CargarAsync()
        {
            Cargando = true;
            Aviso = "Leyendo la carpeta de películas…";
            Archivos.Clear();
            try
            {
                // Escaneo y vínculos existentes en paralelo: son independientes.
                var escaneoTask = _biblioteca.EscanearAsync();
                var bibliotecaTask = _db.GetLibraryAsync();
                await Task.WhenAll(escaneoTask, bibliotecaTask);

                var escaneo = escaneoTask.Result;
                if (escaneo.Error != null)
                {
                    _todos = new();
                    Aviso = escaneo.Error;
                    Resumen = "";
                    return;
                }

                // Ruta → película ya vinculada. Ignora mayúsculas: en Windows
                // X:\Peliculas y x:\peliculas son el mismo archivo.
                var vinculos = new Dictionary<string, LocalMovie>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in bibliotecaTask.Result)
                    vinculos[m.FilePath] = m;

                _todos = escaneo.Archivos.Select(a =>
                {
                    var item = new ArchivoItem(a);
                    if (vinculos.TryGetValue(a.FullPath, out var peli))
                    {
                        item.LinkedTmdbId = peli.TmdbId;
                        item.LinkedTitle = peli.Title;
                    }
                    return item;
                }).ToList();
                _carpetasSaltadas = escaneo.CarpetasConError;
                Pintar();
            }
            finally
            {
                Cargando = false;
            }
        }

        // Aplica el filtro "ver vinculados" y arma los textos de estado.
        private void Pintar()
        {
            var visibles = _todos.Where(a => VerVinculados || !a.EstaVinculado).ToList();
            Archivos.Clear();
            foreach (var a in visibles) Archivos.Add(a);

            int pendientes = _todos.Count(a => !a.EstaVinculado);
            Resumen = pendientes switch
            {
                0 => "Todo vinculado",
                1 => "1 archivo sin vincular",
                _ => $"{pendientes} archivos sin vincular",
            };

            var textos = new List<string>();
            if (visibles.Count == 0)
                textos.Add(_todos.Count == 0
                    ? $"La carpeta de películas ({AppConfig.MoviesRoot}) está vacía."
                    : "Todos los archivos ya están vinculados. Sube uno nuevo a la carpeta y aparecerá aquí.");
            if (_carpetasSaltadas.Count > 0)
                textos.Add("No se pudieron leer estas carpetas (reintenta en un rato): "
                           + string.Join(", ", _carpetasSaltadas));
            Aviso = string.Join("\n", textos);
        }

        // ── Panel de búsqueda ────────────────────────────────────────────────

        private void AbrirPanel(ArchivoItem item)
        {
            if (item == null) return;
            ArchivoElegido = item;
            Resultados.Clear();
            // Campo directo + búsqueda inmediata (con el año del nombre):
            // pasar por el setter esperaría los 350 ms y buscaría sin año.
            _textoBusqueda = item.Sugerencia;
            OnPropertyChanged(nameof(TextoBusqueda));
            BuscarAsync(item.Sugerencia, item.AnioSugerido).SinEsperar("buscar en TMDB");
        }

        private void CerrarPanel()
        {
            _busquedaCts?.Cancel();
            ArchivoElegido = null;
            Resultados.Clear();
            EstadoBusqueda = "";
        }

        private CancellationTokenSource _busquedaCts;
        private int _busquedaActual;

        private async Task BuscarConPausaAsync(string texto)
        {
            _busquedaCts?.Cancel();
            var cts = _busquedaCts = new CancellationTokenSource();
            try { await Task.Delay(350, cts.Token); }
            catch (TaskCanceledException) { return; }   // siguió escribiendo
            await BuscarAsync(texto, null);
        }

        private async Task BuscarAsync(string texto, int? anio)
        {
            // Si llegan dos respuestas en desorden, solo vale la última búsqueda.
            int id = ++_busquedaActual;
            Resultados.Clear();
            var q = (texto ?? "").Trim();
            if (q.Length == 0) { EstadoBusqueda = ""; return; }

            EstadoBusqueda = "Buscando en TMDB…";
            var items = await _tmdb.SearchMoviesAsync(q, anio);
            if (id != _busquedaActual) return;

            // Con el año del nombre a veces no hay nada (TMDB usa la fecha de
            // estreno del país de origen): se reintenta sin año antes de rendirse.
            if (items.Count == 0 && anio.HasValue)
            {
                await BuscarAsync(texto, null);
                return;
            }

            foreach (var m in items) Resultados.Add(m);
            EstadoBusqueda = items.Count > 0
                ? "Elige la película correcta para vincularla."
                : "Sin resultados. Prueba con otro título (el original suele funcionar).";
        }

        // ── Vincular / desvincular ───────────────────────────────────────────

        private async Task VincularAsync(Movie movie)
        {
            var item = ArchivoElegido;
            if (movie == null || item == null) return;

            // Si esa película ya tenía OTRO archivo, se avisa antes de pisarlo
            // (una película = un archivo en LocalMovie.FilePath).
            var existente = await _db.GetMovieByTmdbIdAsync(movie.Id);
            if (!string.IsNullOrEmpty(existente?.FilePath)
                && !string.Equals(existente.FilePath, item.Archivo.FullPath, StringComparison.OrdinalIgnoreCase)
                && !_dialog.Confirm($"\"{movie.Title}\" ya tenía vinculado:\n{existente.FilePath}\n\n" +
                                    "¿Reemplazarlo por este archivo? (no se borra ningún archivo)"))
                return;

            EstadoBusqueda = $"Vinculando con \"{movie.Title}\"…";

            // Primero la metadata (título, póster, sinopsis) y después la ruta:
            // así la película aparece completa en Mi biblioteca y en la web.
            await _db.SaveMovieMetadataAsync(movie);
            await _db.UpdateMovieLinkAsync(movie.Id, item.Archivo.FullPath);

            // El archivo que antes tenía esta película vuelve a "sin vincular".
            foreach (var otro in _todos.Where(a => a.LinkedTmdbId == movie.Id && a != item))
            {
                otro.LinkedTmdbId = null;
                otro.LinkedTitle = null;
            }

            item.LinkedTmdbId = movie.Id;
            item.LinkedTitle = movie.Title;
            CerrarPanel();
            Pintar();
            Aviso = $"\"{movie.Title}\" ya está en tu biblioteca.";
        }

        private async Task DesvincularAsync(ArchivoItem item)
        {
            if (item?.LinkedTmdbId == null) return;
            // Sin confirmación: desvincular no borra nada y se deshace
            // vinculando de nuevo (mismo criterio que la web).
            await _db.UpdateMovieLinkAsync(item.LinkedTmdbId.Value, string.Empty);
            var titulo = item.LinkedTitle;
            item.LinkedTmdbId = null;
            item.LinkedTitle = null;
            Pintar();
            Aviso = $"\"{titulo}\" quedó sin archivo. El archivo no se borró.";
        }
    }
}
