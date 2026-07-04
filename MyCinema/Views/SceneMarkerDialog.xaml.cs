using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MyCinema.Views
{
    // Popup ligero del marcador de escenas: se abre al pulsar [O] en el
    // reproductor. Devuelve tags/mood/intensidad/nota/candidata-a-intro.
    public partial class SceneMarkerDialog : Window
    {
        public class TagOption
        {
            public string Name { get; set; }
            public bool IsSelected { get; set; }
        }

        private readonly List<TagOption> _tagOptions;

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

        public SceneMarkerDialog(TimeSpan tsIn, TimeSpan tsOut, IEnumerable<string> tagsCanonicos)
        {
            InitializeComponent();

            LblRango.Text = $"{Formatear(tsIn)}  →  {Formatear(tsOut)}";
            _tagOptions = tagsCanonicos.Select(t => new TagOption { Name = t }).ToList();
            TagsControl.ItemsSource = _tagOptions;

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
