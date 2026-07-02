using System.Windows;
using System.Windows.Controls;

namespace MyCinema.Core
{
    // Puente entre PasswordBox.Password (no bindeable) y una propiedad del ViewModel.
    // Uso en XAML:
    //   <PasswordBox core:PasswordBoxAssistant.BoundPassword="{Binding Password, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}" />
    public static class PasswordBoxAssistant
    {
        public static readonly DependencyProperty BoundPassword =
            DependencyProperty.RegisterAttached(
                "BoundPassword", typeof(string), typeof(PasswordBoxAssistant),
                new FrameworkPropertyMetadata(string.Empty, OnBoundPasswordChanged));

        private static readonly DependencyProperty UpdatingProperty =
            DependencyProperty.RegisterAttached(
                "Updating", typeof(bool), typeof(PasswordBoxAssistant),
                new PropertyMetadata(false));

        public static string GetBoundPassword(DependencyObject d) => (string)d.GetValue(BoundPassword);
        public static void SetBoundPassword(DependencyObject d, string value) => d.SetValue(BoundPassword, value);

        private static bool GetUpdating(DependencyObject d) => (bool)d.GetValue(UpdatingProperty);
        private static void SetUpdating(DependencyObject d, bool value) => d.SetValue(UpdatingProperty, value);

        private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not PasswordBox box) return;

            box.PasswordChanged -= HandlePasswordChanged;

            // Solo pisamos el texto del box si el cambio NO vino del propio box
            // (evita que el cursor "salte" mientras el usuario escribe).
            if (!GetUpdating(box))
                box.Password = (string)e.NewValue ?? string.Empty;

            box.PasswordChanged += HandlePasswordChanged;
        }

        private static void HandlePasswordChanged(object sender, RoutedEventArgs e)
        {
            var box = (PasswordBox)sender;
            SetUpdating(box, true);
            SetBoundPassword(box, box.Password);
            SetUpdating(box, false);
        }
    }
}