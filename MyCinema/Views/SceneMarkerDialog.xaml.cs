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

        // Modo creación: recién marcada con [I]/[O], campos vacíos.
        public SceneMarkerDialog(TimeSpan tsIn, TimeSpan tsOut,
            IReadOnlyDictionary<string, List<string>> gruposDeTags)
        {
            InitializeComponent();
            _grupos = ConstruirGrupos(gruposDeTags, seleccionados: null);
            _tagOptions = _grupos.SelectMany(g => g.Tags).ToList();
            Inicializar($"{Formatear(tsIn)}  →  {Formatear(tsOut)}");
        }

        // Modo edición: precargado con los valores actuales de la escena.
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

            Inicializar($"{escena.In}  →  {escena.Out}");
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

        private void Inicializar(string rango)
        {
            LblRango.Text = rango;
            TagsControl.ItemsSource = _grupos;

            // Foco directo al primer campo de texto: llegar tecleando desde
            // el reproductor no debe requerir un clic extra.
            Loaded += (s, e) => TxtTagsNuevos.Focus();
        }

        private static string Formatear(TimeSpan t) =>
            $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";

        private void SliderIntensidad_ValueChanged(object sender,
            RoutedPropertyChangedEventArgs<double> e)
        {
            if (LblIntensidad != null)
                LblIntensidad.Text = ((int)e.NewValue).ToString();
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e) => DialogResult = true;
        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
