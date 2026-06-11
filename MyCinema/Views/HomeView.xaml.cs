using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MyCinema.ViewModels; // Necesario si usas referencias directas, si no, System basta.

namespace MyCinema.Views
{
    public partial class HomeView : UserControl
    {
        public HomeView()
        {
            InitializeComponent();

        }

        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = sender as ScrollViewer;

            // CASO 1: Desplazamiento Horizontal (SHIFT presionado)
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                if (e.Delta > 0)
                    scrollViewer.LineLeft();
                else
                    scrollViewer.LineRight();

                e.Handled = true; // Decimos: "Ya lo usé, no hagas nada más"
            }
            // CASO 2: Desplazamiento Vertical (NORMAL)
            else
            {
                // TRUCO: Si el usuario quiere bajar (sin Shift), el ScrollViewer horizontal
                // tiende a bloquear el evento. Aquí creamos un nuevo evento y se lo
                // lanzamos al padre (la ventana principal) para que baje la página.

                e.Handled = true; // Bloqueamos el evento local

                var eventArg = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta);
                eventArg.RoutedEvent = UIElement.MouseWheelEvent;
                eventArg.Source = sender;

                // Buscamos el padre visual que sí puede hacer scroll vertical
                var parent = ((Control)sender).Parent as UIElement;
                parent?.RaiseEvent(eventArg);
            }
        }

        // Utilidad para abrir el menú
        private void BtnProfile_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn != null && btn.ContextMenu != null)
            {
                btn.ContextMenu.PlacementTarget = btn;
                btn.ContextMenu.IsOpen = true;
            }
        }
    }
}