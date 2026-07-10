using MyCinema.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MyCinema.Views
{
    // Popup ligero del marcador de escenas: se abre al pulsar [O] en el
    // reproductor (modo creación) o desde el Panel de Escenas precargado
    // con los valores actuales (modo edición). Devuelve tags/mood/
    // intensidad/nota/candidata-a-intro/look.
    public partial class SceneMarkerDialog : Window
    {
        public class TagOption
        {
            public string Name { get; set; }
            public bool IsSelected { get; set; }
        }

        // Sección del selector: un grupo del vocabulario (tags.json v2).
        public class TagGroup
        {
            public string Titulo { get; set; }
            public List<TagOption> Tags { get; set; }
        }

        private readonly List<TagGroup> _grupos;
        private readonly List<TagOption> _tagOptions;   // aplanado, para TagsSeleccionados

        // Rango del corte, editable dentro del diálogo.
        private long _inMs, _outMs;
        private long _inOriginalMs, _outOriginalMs;
        private readonly Func<long> _tiempoActual;          // tiempo del player (null sin player)
        private readonly Action<long, long> _previsualizar; // reproduce in→out en el player

        public List<string> TagsSeleccionados =>
            _tagOptions.Where(t => t.IsSelected).Select(t => t.Name)
                .Concat((TxtTagsNuevos.Text ?? "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim()))
                .Where(t => t.Length > 0)
                .ToList();

        public string Mood => TxtMood.Text;
        public int Intensidad => (int)SliderIntensidad.Value;
        public string Nota => TxtNota.Text;
        public bool CandidataIntro => ChkIntro.IsChecked == true;

        // "" (look del tema) se traduce a null, que es lo que espera el contrato.
        public string LookOverride =>
            (CmbLook.SelectedItem as ComboBoxItem)?.Tag is string t && t.Length > 0 ? t : null;

        // Tiempos resultantes (pueden diferir de los originales si se ajustaron).
        public TimeSpan InEditado => TimeSpan.FromMilliseconds(_inMs);
        public TimeSpan OutEditado => TimeSpan.FromMilliseconds(_outMs);
        public bool TiemposCambiados => _inMs != _inOriginalMs || _outMs != _outOriginalMs;

        // Modo creación: recién marcada con [I]/[O], campos vacíos. Los
        // callbacks conectan con el reproductor (tiempo actual / previsualizar).
        public SceneMarkerDialog(TimeSpan tsIn, TimeSpan tsOut,
            IReadOnlyDictionary<string, List<string>> gruposDeTags,
            Func<long> tiempoActual = null, Action<long, long> previsualizar = null)
        {
            InitializeComponent();
            _tiempoActual = tiempoActual;
            _previsualizar = previsualizar;
            _grupos = ConstruirGrupos(gruposDeTags, seleccionados: null);
            _tagOptions = _grupos.SelectMany(g => g.Tags).ToList();

            // En creación, cancelar DESCARTA el corte: que el botón lo diga.
            BtnCancelar.Content = "DESCARTAR CORTE";

            InicializarTiempos((long)tsIn.TotalMilliseconds, (long)tsOut.TotalMilliseconds);
            Inicializar();
        }

        // Modo edición: precargado con los valores actuales de la escena.
        // Sin player a mano (Panel de Escenas): los tiempos se ajustan a ciegas
        // pero con la misma precisión; previsualizar queda oculto.
        public SceneMarkerDialog(SceneBankScene escena,
            IReadOnlyDictionary<string, List<string>> gruposDeTags)
        {
            InitializeComponent();
            Title = $"Editar escena {escena.Id}";

            _grupos = ConstruirGrupos(gruposDeTags, escena.Tags);
            _tagOptions = _grupos.SelectMany(g => g.Tags).ToList();

            // Tags de la escena que ya no están en el vocabulario: al campo
            // de texto, para que la edición no los pierda en silencio.
            var canonicos = _tagOptions.Select(t => t.Name).ToHashSet();
            TxtTagsNuevos.Text = string.Join(", ", escena.Tags.Where(t => !canonicos.Contains(t)));

            TxtMood.Text = escena.Mood ?? "";
            SliderIntensidad.Value = Math.Clamp(escena.Intensity, 1, 5);
            TxtNota.Text = escena.Note ?? "";
            ChkIntro.IsChecked = escena.IntroCandidate;

            foreach (ComboBoxItem item in CmbLook.Items)
                if ((string)item.Tag == (escena.LookOverride ?? ""))
                    CmbLook.SelectedItem = item;

            TimeSpan.TryParse(escena.In, out var tsIn);
            TimeSpan.TryParse(escena.Out, out var tsOut);
            InicializarTiempos((long)tsIn.TotalMilliseconds, (long)tsOut.TotalMilliseconds);

            BtnProbar.Visibility = Visibility.Collapsed;
            BtnAhoraIn.Visibility = Visibility.Collapsed;
            BtnAhoraOut.Visibility = Visibility.Collapsed;

            Inicializar();
        }

        private bool _actualizandoTiempos;  // evita el eco TextChanged ↔ Actualizar

        private void InicializarTiempos(long inMs, long outMs)
        {
            _inMs = _inOriginalMs = inMs;
            _outMs = _outOriginalMs = outMs;
            ActualizarTiempos();
        }

        private void ActualizarTiempos()
        {
            _actualizandoTiempos = true;
            TxtIn.Text = Formatear(TimeSpan.FromMilliseconds(_inMs));
            TxtOut.Text = Formatear(TimeSpan.FromMilliseconds(_outMs));
            _actualizandoTiempos = false;
            ActualizarDuracion();
        }

        private void ActualizarDuracion()
        {
            double dur = (_outMs - _inMs) / 1000.0;
            LblDuracion.Text = dur > 0 ? $"{dur:0.0}s de escena" : "⚠ el fin debe ser posterior al inicio";
            LblDuracion.Foreground = dur > 0
                ? System.Windows.Media.Brushes.Gray
                : System.Windows.Media.Brushes.OrangeRed;
        }

        // Los tiempos también se pueden escribir a mano (HH:MM:SS.mmm).
        // Mientras se teclea, el último valor válido manda; la duración
        // se recalcula en vivo y avisa en rojo si el rango es inválido.
        private void TiempoTexto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_actualizandoTiempos) return;

            bool inOk = TimeSpan.TryParse(TxtIn.Text, out var tsIn);
            bool outOk = TimeSpan.TryParse(TxtOut.Text, out var tsOut);
            if (inOk) _inMs = (long)tsIn.TotalMilliseconds;
            if (outOk) _outMs = (long)tsOut.TotalMilliseconds;

            if (inOk && outOk)
            {
                ActualizarDuracion();
            }
            else
            {
                LblDuracion.Text = "⚠ formato: HH:MM:SS.mmm";
                LblDuracion.Foreground = System.Windows.Media.Brushes.OrangeRed;
            }
        }

        private static List<TagGroup> ConstruirGrupos(
            IReadOnlyDictionary<string, List<string>> grupos, ICollection<string> seleccionados)
            => grupos.Select(g => new TagGroup
            {
                Titulo = TituloGrupo(g.Key),
                Tags = g.Value.Select(t => new TagOption
                {
                    Name = t,
                    IsSelected = seleccionados?.Contains(t) == true,
                }).ToList(),
            }).ToList();

        private static string TituloGrupo(string clave) => clave switch
        {
            "funcion" => "Función",
            "contenido" => "Contenido",
            "estetica" => "Estética",
            _ => char.ToUpperInvariant(clave[0]) + clave[1..],
        };

        private void Inicializar()
        {
            TagsControl.ItemsSource = _grupos;

            // Foco directo al primer campo de texto: llegar tecleando desde
            // el reproductor no debe requerir un clic extra.
            Loaded += (s, e) => TxtTagsNuevos.Focus();
        }

        private static string Formatear(TimeSpan t) =>
            $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";

        // ── Ajuste fino del rango ────────────────────────────────────────────

        private static long DeltaDe(object sender) =>
            long.TryParse((sender as FrameworkElement)?.Tag as string, out long d) ? d : 0;

        private void NudgeIn_Click(object sender, RoutedEventArgs e)
        {
            _inMs = Math.Max(0, _inMs + DeltaDe(sender));
            ActualizarTiempos();
        }

        private void NudgeOut_Click(object sender, RoutedEventArgs e)
        {
            _outMs = Math.Max(0, _outMs + DeltaDe(sender));
            ActualizarTiempos();
        }

        private void AhoraIn_Click(object sender, RoutedEventArgs e)
        {
            if (_tiempoActual == null) return;
            _inMs = Math.Max(0, _tiempoActual());
            ActualizarTiempos();
        }

        private void AhoraOut_Click(object sender, RoutedEventArgs e)
        {
            if (_tiempoActual == null) return;
            _outMs = Math.Max(0, _tiempoActual());
            ActualizarTiempos();
        }

        private void BtnProbar_Click(object sender, RoutedEventArgs e)
        {
            if (_outMs > _inMs)
                _previsualizar?.Invoke(_inMs, _outMs);
        }

        private void SliderIntensidad_ValueChanged(object sender,
            RoutedPropertyChangedEventArgs<double> e)
        {
            if (LblIntensidad != null)
                LblIntensidad.Text = ((int)e.NewValue).ToString();
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // Validación final sobre lo ESCRITO (no sobre el último valor
            // válido): si el texto quedó mal formado, no se guarda a ciegas.
            if (!TimeSpan.TryParse(TxtIn.Text, out var tsIn)
                || !TimeSpan.TryParse(TxtOut.Text, out var tsOut))
            {
                LblDuracion.Text = "⚠ formato: HH:MM:SS.mmm";
                LblDuracion.Foreground = System.Windows.Media.Brushes.OrangeRed;
                return;
            }
            _inMs = (long)tsIn.TotalMilliseconds;
            _outMs = (long)tsOut.TotalMilliseconds;

            if (_outMs <= _inMs)
            {
                ActualizarDuracion();  // muestra la advertencia en rojo
                return;
            }
            DialogResult = true;
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
