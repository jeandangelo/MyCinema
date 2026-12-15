using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    // ETIQUETADOR POR LOTES (C4): grilla con TODAS las escenas sin etiquetar
    // del banco, para etiquetarlas juntas. Capturar y etiquetar son actos
    // separados (C3): acá se enriquece lo que [O] guardó sin interrumpir la peli.
    public class EtiquetadorViewModel : ViewModelBase
    {
        private readonly ISceneBankService _sceneBank;
        private readonly IThumbnailService _thumbs;
        private readonly IDatabaseService _databaseService;
        private readonly IDialogService _dialogService;
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;

        public const string FiltroTodasPeliculas = "(todas las películas)";
        public const string FiltroTodasFechas = "(todas las fechas)";
        public const string FiltroSinFecha = "(sin fecha)";

        // _todas = todo lo que falta etiquetar. Pendientes = lo que se ve
        // (después de aplicar los filtros). Se separan para que filtrar nunca
        // "pierda" escenas: solo cambia qué tarjetas se muestran.
        private List<EscenaSinEtiquetarItem> _todas = new();
        public ObservableCollection<EscenaSinEtiquetarItem> Pendientes { get; } = new();

        public ObservableCollection<string> PeliculasDisponibles { get; } = new();
        public ObservableCollection<string> PeriodosDisponibles { get; } = new();

        // Búsqueda por texto: título de la película, sin importar mayúsculas
        // ni acentos ("dia" encuentra "El día de la revelación").
        private string _busqueda = "";
        public string Busqueda
        {
            get => _busqueda;
            set { if (SetProperty(ref _busqueda, value ?? "")) AplicarFiltro(); }
        }

        // Mientras se rellenan los desplegables, WPF "deselecciona" el
        // ComboBox (le pasa null). Esta bandera ignora ese ruido para no
        // perder el filtro elegido.
        private bool _reconstruyendo;

        private string _peliculaFiltro = FiltroTodasPeliculas;
        public string PeliculaFiltro
        {
            get => _peliculaFiltro;
            set
            {
                if (_reconstruyendo) return;   // el ComboBox manda null al vaciar su lista
                if (SetProperty(ref _peliculaFiltro, value ?? FiltroTodasPeliculas)) AplicarFiltro();
            }
        }

        // Mes en que se vio la película: sirve para etiquetar justo lo que
        // va al reel de ese mes.
        private string _periodoFiltro = FiltroTodasFechas;
        public string PeriodoFiltro
        {
            get => _periodoFiltro;
            set
            {
                if (_reconstruyendo) return;   // el ComboBox manda null al vaciar su lista
                if (SetProperty(ref _periodoFiltro, value ?? FiltroTodasFechas)) AplicarFiltro();
            }
        }

        private string _resumen = "";
        public string Resumen { get => _resumen; set => SetProperty(ref _resumen, value); }

        // Texto del estado vacío: no es lo mismo "terminaste" que "tu filtro
        // no encontró nada".
        private string _mensajeVacio = "No hay escenas sin etiquetar";
        public string MensajeVacio { get => _mensajeVacio; set => SetProperty(ref _mensajeVacio, value); }

        private bool _hayFiltros;
        public bool HayFiltros { get => _hayFiltros; set => SetProperty(ref _hayFiltros, value); }

        public RelayCommand LimpiarFiltrosCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand GuardarCommand { get; }
        public RelayCommand PreviewCommand { get; }

        public EtiquetadorViewModel(
            ISceneBankService sceneBank,
            IThumbnailService thumbs,
            IDatabaseService databaseService,
            IDialogService dialogService,
            INavigationService navigation,
            MainViewModel mainViewModel)
        {
            _sceneBank = sceneBank;
            _thumbs = thumbs;
            _databaseService = databaseService;
            _dialogService = dialogService;
            _navigation = navigation;
            _mainViewModel = mainViewModel;

            GoBackCommand = new RelayCommand(o => _mainViewModel.NavigateHomeCommand.Execute(null));
            GuardarCommand = new RelayCommand(async o => await GuardarAsync(o as EscenaSinEtiquetarItem));
            PreviewCommand = new RelayCommand(async o => await PreviewAsync(o as EscenaSinEtiquetarItem));
            LimpiarFiltrosCommand = new RelayCommand(_ => LimpiarFiltros());

            LoadAsync().SinEsperar("cargar las escenas sin etiquetar", _dialogService);
        }

        private async Task LoadAsync()
        {
            try
            {
                var vocab = await _sceneBank.GetCanonicalTagsAsync();
                var peliculas = await _sceneBank.GetAllMoviesWithScenesAsync();

                // Sin etiquetar = tags vacíos. Más recientes primero (por la
                // última fecha de visualización de la película).
                var items = peliculas
                    .SelectMany(p => p.Scenes
                        .Where(s => s.Tags == null || s.Tags.Count == 0)
                        .Select(s => new { p, s }))
                    .OrderByDescending(x => x.p.Watchings.LastOrDefault() ?? "")
                    .ToList();

                _todas = new List<EscenaSinEtiquetarItem>();
                foreach (var x in items)
                {
                    TimeSpan.TryParse(x.s.In, out var tin);
                    var ultima = x.p.Watchings.LastOrDefault();
                    _todas.Add(new EscenaSinEtiquetarItem(vocab)
                    {
                        TmdbId = x.p.TmdbId,
                        SceneId = x.s.Id,
                        MovieTitle = $"{x.p.Title} ({x.p.Year})",
                        FilePath = x.p.File,
                        InTime = tin,
                        Rango = $"{x.s.In} → {x.s.Out}",
                        Periodo = ultima != null && ultima.Length >= 7 ? ultima.Substring(0, 7) : null,
                    });
                }

                ReconstruirOpciones();
                AplicarFiltro();
                GenerarThumbnailsAsync().SinEsperar("generar miniaturas");   // en segundo plano; no bloquea la grilla
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo cargar el etiquetador:\n{ex.Message}");
            }
        }

        // Los thumbnails se generan uno por uno en segundo plano: la grilla ya
        // está visible con placeholders y se va llenando.
        private async Task GenerarThumbnailsAsync()
        {
            foreach (var item in _todas.ToList())
            {
                var ruta = await _thumbs.GetThumbnailAsync(item.FilePath, item.InTime, item.SceneId);
                if (ruta != null) item.ThumbnailPath = ruta;
            }
        }

        private async Task GuardarAsync(EscenaSinEtiquetarItem item)
        {
            if (item == null) return;
            if (!item.TieneTags)
            {
                _dialogService.ShowMessage("Agregá al menos un tag antes de guardar "
                    + "(o dejá la escena para después).");
                return;
            }
            try
            {
                await _sceneBank.UpdateSceneAsync(item.TmdbId, item.SceneId, new SceneEdit
                {
                    Tags = item.Tags.ToList(),
                    Mood = item.Mood,
                    Intensity = item.Intensidad,
                    Note = item.Nota,
                    IntroCandidate = item.CandidataIntro,
                    LookOverride = null,
                });
                // Etiquetada: sale de la bandeja (de la lista completa y de la
                // visible). Si era la última de esa película o mes, el filtro
                // se reinicia solo para no quedar apuntando a algo vacío.
                _todas.Remove(item);
                Pendientes.Remove(item);
                ReconstruirOpciones();
                AplicarFiltro();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"No se pudo guardar la escena:\n{ex.Message}");
            }
        }

        // Previsualiza la escena en el player (seek al in), sin tocar el
        // progreso de la película (ModoEscena). Mismo patrón que el Banco.
        private async Task PreviewAsync(EscenaSinEtiquetarItem item)
        {
            if (item == null) return;

            var local = await _databaseService.GetMovieByTmdbIdAsync(item.TmdbId);
            string ruta = !string.IsNullOrEmpty(local?.FilePath) ? local.FilePath : item.FilePath;
            if (string.IsNullOrEmpty(ruta))
            {
                _dialogService.ShowMessage("Esta película no tiene archivo vinculado.");
                return;
            }
            if (!await AccesoArchivos.AccesibleAsync(ruta))
            {
                _dialogService.ShowMessage(
                    "No se pudo acceder al archivo de video.\n" +
                    "Verificá que la unidad X: (rclone/Drive) esté montada.");
                return;
            }

            _mainViewModel.SelectedMovie = local?.ToMovie()
                ?? new Movie { Id = item.TmdbId, Title = item.MovieTitle, VideoUrl = ruta };
            _mainViewModel.PlayingMoviePath = ruta;
            _mainViewModel.StartAtSeconds = item.InTime.TotalSeconds;
            _mainViewModel.ModoEscena = true;      // no toca el progreso guardado
            _mainViewModel.IsHeaderVisible = false;
            _navigation.NavigateTo<PlayerViewModel>();
        }

        // Llena los desplegables con lo que REALMENTE hay pendiente: una
        // película o un mes sin escenas por etiquetar daría siempre lista vacía.
        private void ReconstruirOpciones()
        {
            _reconstruyendo = true;
            var titulos = _todas.Select(i => i.MovieTitle).Distinct()
                                .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();
            PeliculasDisponibles.Clear();
            PeliculasDisponibles.Add(FiltroTodasPeliculas);
            foreach (var t in titulos) PeliculasDisponibles.Add(t);
            if (!PeliculasDisponibles.Contains(PeliculaFiltro)) _peliculaFiltro = FiltroTodasPeliculas;

            var meses = _todas.Select(i => i.Periodo).Where(p => p != null)
                              .Distinct().OrderByDescending(p => p).ToList();
            PeriodosDisponibles.Clear();
            PeriodosDisponibles.Add(FiltroTodasFechas);
            foreach (var m in meses) PeriodosDisponibles.Add(m);
            if (_todas.Any(i => i.Periodo == null)) PeriodosDisponibles.Add(FiltroSinFecha);
            if (!PeriodosDisponibles.Contains(PeriodoFiltro)) _periodoFiltro = FiltroTodasFechas;

            _reconstruyendo = false;
            OnPropertyChanged(nameof(PeliculaFiltro));
            OnPropertyChanged(nameof(PeriodoFiltro));
        }

        private void AplicarFiltro()
        {
            var texto = SinAcentos(Busqueda.Trim());

            Pendientes.Clear();
            foreach (var item in _todas)
            {
                if (texto.Length > 0 && !SinAcentos(item.MovieTitle).Contains(texto)) continue;
                if (PeliculaFiltro != FiltroTodasPeliculas && item.MovieTitle != PeliculaFiltro) continue;
                if (PeriodoFiltro == FiltroSinFecha && item.Periodo != null) continue;
                if (PeriodoFiltro != FiltroTodasFechas && PeriodoFiltro != FiltroSinFecha
                    && item.Periodo != PeriodoFiltro) continue;
                Pendientes.Add(item);
            }

            HayFiltros = texto.Length > 0
                || PeliculaFiltro != FiltroTodasPeliculas
                || PeriodoFiltro != FiltroTodasFechas;

            if (_todas.Count == 0)
            {
                Resumen = "No hay escenas sin etiquetar 🎉";
                MensajeVacio = "No hay escenas sin etiquetar";
            }
            else
            {
                Resumen = HayFiltros
                    ? $"{Pendientes.Count} de {_todas.Count} escenas sin etiquetar"
                    : $"{_todas.Count} escenas sin etiquetar";
                MensajeVacio = "Ninguna escena coincide con los filtros";
            }
        }

        private void LimpiarFiltros()
        {
            // Se asignan los campos y se filtra UNA vez (con las propiedades
            // se filtraría tres veces seguidas).
            _busqueda = "";
            _peliculaFiltro = FiltroTodasPeliculas;
            _periodoFiltro = FiltroTodasFechas;
            OnPropertyChanged(nameof(Busqueda));
            OnPropertyChanged(nameof(PeliculaFiltro));
            OnPropertyChanged(nameof(PeriodoFiltro));
            AplicarFiltro();
        }

        // "Día" → "dia": quita tildes y pasa a minúsculas para comparar.
        private static string SinAcentos(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var c in (s ?? "").Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }
}
