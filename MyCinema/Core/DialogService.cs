using System.Collections.Generic;
using System.Windows;
using MyCinema.Models;
using MyCinema.Views;

namespace MyCinema.Core
{
    public class DialogService : IDialogService
    {
        public void ShowMessage(string message)
        {
            MessageBox.Show(message);
        }

        public bool Confirm(string message) =>
            MessageBox.Show(message, "MyCinema", MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;

        public SceneEdit EditScene(SceneBankScene escena, Dictionary<string, List<string>> gruposDeTags)
        {
            var dialog = new SceneMarkerDialog(escena, gruposDeTags)
            {
                Owner = Application.Current.MainWindow,
            };

            if (dialog.ShowDialog() != true) return null;

            return new SceneEdit
            {
                Tags = dialog.TagsSeleccionados,
                Mood = dialog.Mood,
                Intensity = dialog.Intensidad,
                Note = dialog.Nota,
                IntroCandidate = dialog.CandidataIntro,
                LookOverride = dialog.LookOverride,
                NuevoIn = dialog.TiemposCambiados ? dialog.InEditado : null,
                NuevoOut = dialog.TiemposCambiados ? dialog.OutEditado : null,
            };
        }
    }
}
