using LibVLCSharp.Shared;
using MyCinema.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MyCinema.Views
{
    public partial class PlayerView : UserControl
    {
        private LibVLC _libVLC;
        private MediaPlayer _mediaPlayer;
        private DispatcherTimer _activityTimer;
        private DispatcherTimer _uiSyncTimer;
        private bool _isDraggingSlider = false;
        private long _totalLengthMs = 0;
        private long _pendingSeekMs = 0;
        private bool _seekApplied = false;
        private bool _isCerrando = false;
        private string _movieUrlPendiente;

        private Window _parentWindow;

        private WindowState _previousWindowState;
        private WindowStyle _previousWindowStyle;
        private ResizeMode _previousResizeMode;



        public PlayerView()
        {
            InitializeComponent();

            try
            {
                LibVLCSharp.Shared.Core.Initialize();

                _libVLC = new LibVLC(
                    "--avcodec-hw=none",
                    "--no-video-title-show",
                    "--verbose=0"
                );

                _mediaPlayer = new MediaPlayer(_libVLC);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al inicializar VLC: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            _activityTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _activityTimer.Tick += (s, e) => OcultarControles();

            _uiSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _uiSyncTimer.Tick += UiSyncTimer_Tick;

            _mediaPlayer.EncounteredError += MediaPlayer_EncounteredError;
            _mediaPlayer.LengthChanged += MediaPlayer_LengthChanged;
            _mediaPlayer.Buffering += MediaPlayer_Buffering;

            this.Loaded += PlayerView_Loaded;
            this.Unloaded += PlayerView_Unloaded;
        }

        private void PlayerView_Loaded(object sender, RoutedEventArgs e)
        {
            if (_mediaPlayer == null) return;

            _parentWindow = Window.GetWindow(this);
            if (_parentWindow != null)
            {
                _parentWindow.LocationChanged += ParentWindow_LocationOrSizeChanged;
                _parentWindow.SizeChanged += ParentWindow_LocationOrSizeChanged;
                _parentWindow.StateChanged += ParentWindow_LocationOrSizeChanged;
                _parentWindow.Activated += ParentWindow_Activated;
                _parentWindow.Deactivated += ParentWindow_Deactivated;
            }

            RootGrid.SizeChanged += (s, args) => RepositionPopup();

            _activityTimer.Start();
            _uiSyncTimer.Start();

            this.Focus();
            Keyboard.Focus(this);

            if (DataContext is MyCinema.ViewModels.PlayerViewModel vm)
            {
                if (string.IsNullOrWhiteSpace(vm.MovieUrl)) return;

                if (vm.StartAtSeconds > 5)
                    _pendingSeekMs = (long)(vm.StartAtSeconds * 1000);

                _movieUrlPendiente = vm.MovieUrl;

                // NO iniciamos todavía: esperamos a que el VideoView tenga lista
                // su superficie nativa. Si ya está cargado, arrancamos; si no,
                // nos suscribimos a su Loaded.
                if (VlcVideoView.IsLoaded)
                    IniciarReproduccion(_movieUrlPendiente);
                else
                    VlcVideoView.Loaded += VlcVideoView_Loaded;
            }
        }

        private void VlcVideoView_Loaded(object sender, RoutedEventArgs e)
        {
            // Ya no lo necesitamos más de una vez.
            VlcVideoView.Loaded -= VlcVideoView_Loaded;

            if (!string.IsNullOrWhiteSpace(_movieUrlPendiente))
                IniciarReproduccion(_movieUrlPendiente);
        }

        private void IniciarReproduccion(string movieUrl)
        {
            try
            {
                // Asignamos el MediaPlayer al VideoView aquí, cuando el HWND
                // nativo ya está garantizado por el DispatcherPriority.Loaded.
                VlcVideoView.MediaPlayer = _mediaPlayer;

                var options = new[]
                {
                    ":file-caching=500",
                    ":no-video-title-show"
                };

                string path = movieUrl.Trim();

                Media media = path.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? new Media(_libVLC, path, FromType.FromLocation, options)
                    : new Media(_libVLC, path, FromType.FromPath, options);

                _mediaPlayer.Media = media;
                media.Dispose();

                _mediaPlayer.Play();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar el video: {ex.Message}");
            }
        }

        // ── Alt+Tab fix ───────────────────────────────────────────────────────

        private void ParentWindow_Activated(object sender, EventArgs e)
        {
            ControlsPopup.IsOpen = true;
            this.Focus();
            Keyboard.Focus(this);
        }

        private void ParentWindow_Deactivated(object sender, EventArgs e)
        {
            ControlsPopup.IsOpen = false;
        }

        // ── Popup reposicionamiento ───────────────────────────────────────────

        private void RepositionPopup()
        {
            if (ControlsPopup == null) return;
            double offset = ControlsPopup.HorizontalOffset;
            ControlsPopup.HorizontalOffset = offset + 1;
            ControlsPopup.HorizontalOffset = offset;
        }

        private void ParentWindow_LocationOrSizeChanged(object sender, EventArgs e)
            => RepositionPopup();

        // ── VLC eventos ──────────────────────────────────────────────────────

        private void MediaPlayer_LengthChanged(object sender, MediaPlayerLengthChangedEventArgs e)
        {
            if (e.Length <= 0 || e.Length <= _totalLengthMs) return;
            _totalLengthMs = e.Length;

            Dispatcher.Invoke(() =>
            {
                LblTotalTime.Text = TimeSpan.FromMilliseconds(_totalLengthMs).ToString(@"hh\:mm\:ss");

                if (!_seekApplied && _pendingSeekMs > 0 && _pendingSeekMs < _totalLengthMs)
                {
                    _seekApplied = true;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _mediaPlayer.Time = _pendingSeekMs;
                    }), DispatcherPriority.Background);
                }
            });
        }

        private void MediaPlayer_Buffering(object sender, MediaPlayerBufferingEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                LoadingOverlay.Visibility = e.Cache < 100 ? Visibility.Visible : Visibility.Collapsed;
            });
        }

        private void MediaPlayer_EncounteredError(object sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                MessageBox.Show(
                    "VLC no pudo reproducir el video.\nVerifica que el archivo no esté dañado y el formato sea compatible (mp4, mkv, avi).",
                    "Error de Reproducción", MessageBoxButton.OK, MessageBoxImage.Error);
                CerrarReproductor();
            });
        }

        private void PlayerView_Unloaded(object sender, RoutedEventArgs e)
        {
            _uiSyncTimer?.Stop();
            _activityTimer?.Stop();

            if (_parentWindow != null)
            {
                _parentWindow.LocationChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.SizeChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.StateChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.Activated -= ParentWindow_Activated;
                _parentWindow.Deactivated -= ParentWindow_Deactivated;
            }

            _mediaPlayer?.Stop();
            _mediaPlayer?.Dispose();
            _libVLC?.Dispose();
        }

        private void UiSyncTimer_Tick(object sender, EventArgs e)
        {
            if (_mediaPlayer == null) return;

            if (!_isDraggingSlider && _mediaPlayer.IsPlaying)
            {
                TimeSlider.Value = _mediaPlayer.Position;
                LblCurrentTime.Text = TimeSpan.FromMilliseconds(_mediaPlayer.Time).ToString(@"hh\:mm\:ss");
                if (_totalLengthMs > 0)
                    LblTotalTime.Text = TimeSpan.FromMilliseconds(_totalLengthMs).ToString(@"hh\:mm\:ss");
            }
        }

        // ── Teclado ──────────────────────────────────────────────────────────

        private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_mediaPlayer == null) return;

            switch (e.Key)
            {
                case Key.Space:
                    BtnPlayPause_Click(this, null);
                    e.Handled = true;
                    break;
                case Key.Right:
                    _mediaPlayer.Time += 10000;
                    e.Handled = true;
                    break;
                case Key.Left:
                    _mediaPlayer.Time = Math.Max(0, _mediaPlayer.Time - 10000);
                    e.Handled = true;
                    break;
                case Key.Up:
                    VolumeSlider.Value = Math.Min(100, VolumeSlider.Value + 5);
                    e.Handled = true;
                    break;
                case Key.Down:
                    VolumeSlider.Value = Math.Max(0, VolumeSlider.Value - 5);
                    e.Handled = true;
                    break;
            }

            UserControl_MouseMove(sender, null);
        }

        // ── Controles UI ─────────────────────────────────────────────────────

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

        private void BtnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_mediaPlayer == null) return;

            // Si el clic vino de la barra de progreso / volumen o de un botón,
            // NO togglear play/pausa: ese control ya maneja el clic por su cuenta.
            // (e es MouseButtonEventArgs SOLO cuando el clic viene del overlay de pantalla;
            //  desde el botón de play o desde el teclado, e no lo es, y ahí sí queremos togglear.)
            if (e is MouseButtonEventArgs && ClickVieneDeControl(e.OriginalSource as DependencyObject))
                return;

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

        // Sube por el árbol visual desde donde se hizo clic. Si encuentra un Slider
        // o un botón, el clic fue sobre un control interactivo (barra, volumen, etc.),
        // no sobre el área "vacía" del video.
        private static bool ClickVieneDeControl(DependencyObject origen)
        {
            while (origen != null)
            {
                if (origen is Slider || origen is System.Windows.Controls.Primitives.ButtonBase)
                    return true;
                origen = System.Windows.Media.VisualTreeHelper.GetParent(origen);
            }
            return false;
        }

        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_mediaPlayer != null) _mediaPlayer.Volume = (int)VolumeSlider.Value;
        }

        private void TimeSlider_DragStarted(object sender, MouseButtonEventArgs e)
            => _isDraggingSlider = true;

        private void TimeSlider_DragCompleted(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = false;
            if (_mediaPlayer != null) _mediaPlayer.Position = (float)TimeSlider.Value;
        }

        // ── Cerrar ───────────────────────────────────────────────────────────

        private async void CerrarReproductor()
        {
            if (_isCerrando) return;
            _isCerrando = true;

            _uiSyncTimer?.Stop();
            _activityTimer?.Stop();

            double currentSeconds = (_mediaPlayer != null && _mediaPlayer.Time > 0)
                ? _mediaPlayer.Time / 1000.0
                : 0;

            await System.Threading.Tasks.Task.Run(() => _mediaPlayer?.Stop());

            var window = Window.GetWindow(this);
            if (window?.DataContext is MyCinema.ViewModels.MainViewModel mainVm)
            {
                if (mainVm.SelectedMovie != null && currentSeconds > 5)
                {
                    var dbService = ((App)Application.Current).GetService<MyCinema.Services.IDatabaseService>();
                    if (dbService != null)
                    {
                        bool terminada = _totalLengthMs > 0 && currentSeconds * 1000 >= _totalLengthMs * 0.9;
                        if (terminada)
                        {
                            await dbService.MarkAsWatchedAsync(mainVm.SelectedMovie.Id);
                            await dbService.SaveProgressAsync(mainVm.SelectedMovie.Id, 0); // sale de "Continuar viendo"
                        }
                        else
                        {
                            await dbService.SaveProgressAsync(mainVm.SelectedMovie.Id, currentSeconds);
                        }
                    }
                }

                mainVm.IsHeaderVisible = true;
                mainVm.Navigation.NavigateTo<HomeViewModel>();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => CerrarReproductor();

        // ── Pantalla completa ─────────────────────────────────────────────────

        private void UserControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;

            var window = Window.GetWindow(this);
            if (window == null) return;

            if (window.WindowStyle != WindowStyle.None)
            {
                _previousWindowState = window.WindowState;
                _previousWindowStyle = window.WindowStyle;
                _previousResizeMode = window.ResizeMode;
                window.WindowStyle = WindowStyle.None;
                window.ResizeMode = ResizeMode.NoResize;
                window.WindowState = WindowState.Maximized;
            }
            else
            {
                window.WindowStyle = _previousWindowStyle;
                window.ResizeMode = _previousResizeMode;
                window.WindowState = _previousWindowState;
            }

            Dispatcher.BeginInvoke(new Action(RepositionPopup), DispatcherPriority.Loaded);
        }
    }
}