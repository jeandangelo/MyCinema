using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;

namespace MyCinema.Views
{
    public partial class PlayerView : UserControl
    {
        private LibVLC _libVLC;
        private MediaPlayer _mediaPlayer;
        private DispatcherTimer _activityTimer;
        private DispatcherTimer _uiSyncTimer;
        private bool _isDraggingSlider = false;

        // VARIABLES PARA PANTALLA COMPLETA REAL
        private WindowState _previousWindowState;
        private WindowStyle _previousWindowStyle;
        private ResizeMode _previousResizeMode;

        public PlayerView()
        {
            InitializeComponent();
            LibVLCSharp.Shared.Core.Initialize();

            _libVLC = new LibVLC("--avcodec-hw=any");
            _mediaPlayer = new MediaPlayer(_libVLC);
            VlcVideoView.MediaPlayer = _mediaPlayer;

            _activityTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _activityTimer.Tick += (s, e) => OcultarControles();

            _uiSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _uiSyncTimer.Tick += UiSyncTimer_Tick;

            this.Loaded += PlayerView_Loaded;
            this.Unloaded += PlayerView_Unloaded;

            _mediaPlayer.EncounteredError += MediaPlayer_EncounteredError;
        }

        private void PlayerView_Loaded(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MyCinema.ViewModels.PlayerViewModel vm)
            {
                if (string.IsNullOrWhiteSpace(vm.MovieUrl)) return;

                try
                {
                    var options = new[]
                    {
                        ":network-caching=5000",
                        ":file-caching=5000",
                        ":no-video-title-show"
                    };

                    Media media;
                    string path = vm.MovieUrl.Trim();

                    // Usamos FromLocation para que VLC se trague el link gigante de Drive sin problemas
                    if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        media = new Media(_libVLC, path, FromType.FromLocation, options);
                    }
                    else
                    {
                        media = new Media(_libVLC, path, FromType.FromPath, options);
                    }

                    _mediaPlayer.Media = media;
                    _mediaPlayer.Play();
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Error al cargar el video: {ex.Message}");
                }
            }
        }

        // Si Google Drive bloquea a VLC, este mensaje saltará en pantalla
        private void MediaPlayer_EncounteredError(object sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                System.Windows.MessageBox.Show("VLC no pudo reproducir el video.\n\nEl enlace de Google Drive fue rechazado o el formato no es compatible.", "Error de Streaming", MessageBoxButton.OK, MessageBoxImage.Error);
                CerrarReproductor(); // Te devuelve al Home automáticamente
            });
        }

        private void PlayerView_Unloaded(object sender, RoutedEventArgs e)
        {
            _uiSyncTimer.Stop();
            _activityTimer.Stop();

            _mediaPlayer?.Stop();
            _mediaPlayer?.Dispose();
            _libVLC?.Dispose();
        }

        private void UiSyncTimer_Tick(object sender, EventArgs e)
        {
            if (!_isDraggingSlider && _mediaPlayer != null && _mediaPlayer.IsPlaying)
            {
                TimeSlider.Value = _mediaPlayer.Position;
                LblCurrentTime.Text = TimeSpan.FromMilliseconds(_mediaPlayer.Time).ToString(@"mm\:ss");
                LblTotalTime.Text = TimeSpan.FromMilliseconds(_mediaPlayer.Length).ToString(@"mm\:ss");
            }
        }

        private void BtnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_mediaPlayer.IsPlaying)
            {
                _mediaPlayer.Pause();
                IconPlayPause.Kind = MaterialDesignThemes.Wpf.PackIconKind.Play;
            }
            else
            {
                _mediaPlayer.Play();
                IconPlayPause.Kind = MaterialDesignThemes.Wpf.PackIconKind.Pause;
            }
        }

        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_mediaPlayer != null) _mediaPlayer.Volume = (int)VolumeSlider.Value;
        }

        private void TimeSlider_DragStarted(object sender, MouseButtonEventArgs e) => _isDraggingSlider = true;

        private void TimeSlider_DragCompleted(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = false;
            if (_mediaPlayer != null) _mediaPlayer.Position = (float)TimeSlider.Value;
        }

        private void UserControl_MouseMove(object sender, MouseEventArgs e)
        {
            Mouse.OverrideCursor = null;
            ControlsOverlay.Visibility = Visibility.Visible;
            _activityTimer.Stop();
            _activityTimer.Start();
        }

        private void OcultarControles()
        {
            Mouse.OverrideCursor = Cursors.None;
            ControlsOverlay.Visibility = Visibility.Collapsed;
        }

        // Función para cerrar el reproductor y volver al catálogo
        private void CerrarReproductor()
        {
            // Detenemos los timers antes de salir
            _uiSyncTimer?.Stop();
            _activityTimer?.Stop();

            var window = Window.GetWindow(this);
            if (window?.DataContext is MyCinema.ViewModels.MainViewModel mainVm)
            {
                // Limpiamos la búsqueda y volvemos al inicio
                mainVm.SearchText = string.Empty;
                mainVm.NavigateHomeCommand.Execute(null);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => CerrarReproductor();

        // NUEVA FUNCIÓN DE PANTALLA COMPLETA (Reemplaza a MouseDoubleClick)
        private void UserControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Solo entra aquí si realmente fue un DOBLE CLIC
            if (e.ClickCount == 2)
            {
                var window = Window.GetWindow(this);
                if (window != null)
                {
                    // Si NO estamos en pantalla completa...
                    if (window.WindowStyle != WindowStyle.None)
                    {
                        // Guardamos como estaba antes
                        _previousWindowState = window.WindowState;
                        _previousWindowStyle = window.WindowStyle;
                        _previousResizeMode = window.ResizeMode;

                        // Aplicamos modo Pantalla Completa Real
                        window.WindowStyle = WindowStyle.None;
                        window.ResizeMode = ResizeMode.NoResize; // Oculta la barra de tareas de Windows
                        window.WindowState = WindowState.Maximized;
                    }
                    else
                    {
                        // Volvemos a la normalidad
                        window.WindowStyle = _previousWindowStyle;
                        window.ResizeMode = _previousResizeMode;
                        window.WindowState = _previousWindowState;
                    }
                }
            }
        }
    }
}