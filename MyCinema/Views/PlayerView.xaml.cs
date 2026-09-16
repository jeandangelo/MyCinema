using LibVLCSharp.Shared;
using MyCinema.ViewModels;
using System;
using System.IO;
using System.Linq;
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
        private DispatcherTimer _seekTimer;
        private bool _isDraggingSlider = false;
        private long _totalLengthMs = 0;
        private long _pendingSeekMs = 0;
        private bool _seekApplied = false;
        // Reanudación robusta: setear Time una sola vez (en LengthChanged) a
        // veces se pierde si VLC todavía no era "seekable" con el buffer de 8s
        // de rclone -> la película arrancaba en 0. Verificamos que el salto
        // haya caído y lo reintentamos hasta confirmarlo.
        private bool _seekConfirmed = false;
        private int _seekRetries = 0;
        private bool _isCerrando = false;
        private string _movieUrlPendiente;

        // Robustez sobre unidad rclone: seeks acumulados + watchdog anti-cuelgue.
        private long _seekDeltaMs = 0;
        private long _lastTimeMs = -1;
        private int _stallTicks = 0;
        private int _autosaveTicks = 0;
        private bool _expectedPlaying = false;
        private bool _recuperando = false;
        private int _recuperacionesSeguidas = 0;

        // Marcador de escenas ([I] = in, [O] = out + popup).
        private long _sceneInMs = -1;
        private DispatcherTimer _toastTimer;

        // Previsualización de un corte (in→out) desde el diálogo de escenas.
        private DispatcherTimer _previewTimer;
        private long _previewOutMs;

        // Subtítulos externos (archivos junto a la película).
        private string[] _subtitulosExternos = Array.Empty<string>();
        private bool _subtitulosAgregados;

        // ── Autoridad única del cursor ────────────────────────────────────────
        // Mouse.OverrideCursor es GLOBAL a la aplicación y el _activityTimer
        // sigue corriendo durante un ShowDialog modal (bucle de dispatcher
        // anidado). Antes, cualquier handler podía tocar el override y el tick
        // del timer volvía a esconder el cursor con el diálogo abierto,
        // dejándolo inusable en fullscreen. Regla: NADIE toca
        // Mouse.OverrideCursor ni el _activityTimer salvo CambiarEstadoCursor.
        private enum EstadoCursor
        {
            ControlesVisibles,          // cursor visible, auto-ocultado armado
            ReproduciendoSinActividad,  // cursor oculto, controles ocultos
            DialogoAbierto,             // cursor visible, auto-ocultado DESARMADO
            Liberado,                   // player descargado: se devuelve el cursor a la app
        }

        private EstadoCursor _estadoCursor = EstadoCursor.ControlesVisibles;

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

            // Debounce de seeks: las flechas acumulan y se aplica UN solo seek
            // al soltar; sobre rclone cada seek es caro y el spam colgaba VLC.
            _seekTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _seekTimer.Tick += SeekTimer_Tick;

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); SceneToast.Visibility = Visibility.Collapsed; };

            // Previsualización de corte: reproduce y pausa al llegar al OUT.
            // Corre también durante el ShowDialog modal (dispatcher anidado).
            _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            _previewTimer.Tick += (s, e) =>
            {
                if (_mediaPlayer == null || _mediaPlayer.Time >= _previewOutMs)
                {
                    _previewTimer.Stop();
                    _expectedPlaying = false;
                    _mediaPlayer?.Pause();
                }
            };

            _mediaPlayer.EncounteredError += MediaPlayer_EncounteredError;
            _mediaPlayer.LengthChanged += MediaPlayer_LengthChanged;
            _mediaPlayer.Buffering += MediaPlayer_Buffering;
            _mediaPlayer.EndReached += MediaPlayer_EndReached;
            _mediaPlayer.Playing += MediaPlayer_Playing;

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

            CambiarEstadoCursor(EstadoCursor.ControlesVisibles);
            _uiSyncTimer.Start();

            this.Focus();
            Keyboard.Focus(this);

            if (DataContext is MyCinema.ViewModels.PlayerViewModel vm)
            {
                if (string.IsNullOrWhiteSpace(vm.MovieUrl)) return;

                if (vm.StartAtSeconds > 5)
                {
                    _pendingSeekMs = (long)(vm.StartAtSeconds * 1000);
                    _seekConfirmed = false;
                    _seekRetries = 0;
                }

                _movieUrlPendiente = vm.MovieUrl;

                // NO iniciamos todavía: esperamos a que el VideoView tenga lista
                // su superficie nativa. Si ya está cargado, arrancamos; si no,
                // nos suscribimos a su Loaded.
                if (VlcVideoView.IsLoaded)
                    PrepararYReproducir(_movieUrlPendiente);
                else
                    VlcVideoView.Loaded += VlcVideoView_Loaded;
            }
        }

        private void VlcVideoView_Loaded(object sender, RoutedEventArgs e)
        {
            // Ya no lo necesitamos más de una vez.
            VlcVideoView.Loaded -= VlcVideoView_Loaded;

            if (!string.IsNullOrWhiteSpace(_movieUrlPendiente))
                PrepararYReproducir(_movieUrlPendiente);
        }

        // Calentamiento del montaje rclone: lee los primeros 256KB del archivo
        // ANTES de arrancar VLC. Con la unidad fría, VLC arrancaba contra un
        // archivo que aún no servía datos y se quedaba en negro para siempre.
        private async void PrepararYReproducir(string movieUrl)
        {
            if (_mediaPlayer == null || _isCerrando) return;

            // El VideoView engancha su ventana nativa AL CARGARSE; si en ese
            // momento no tiene MediaPlayer, LibVLC aborta el attach ("No
            // MediaPlayer is set, aborting...") y el video queda negro para
            // siempre. Se asigna ANTES de cualquier espera del calentamiento.
            VlcVideoView.MediaPlayer = _mediaPlayer;

            if (movieUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                IniciarReproduccion(movieUrl);
                return;
            }

            LoadingOverlay.Visibility = Visibility.Visible;
            bool listo;
            string[] subtitulos = Array.Empty<string>();
            try
            {
                listo = await System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        using var fs = new FileStream(movieUrl.Trim(), FileMode.Open,
                            FileAccess.Read, FileShare.Read, 1 << 16);
                        var buf = new byte[1 << 18];
                        int total = 0, n;
                        while (total < buf.Length && (n = fs.Read(buf, total, buf.Length - total)) > 0)
                            total += n;
                        if (total == 0) return false;

                        // Con el montaje ya despierto, buscamos subtítulos
                        // externos junto a la película (mismo hilo de fondo:
                        // enumerar el directorio en rclone puede tardar).
                        subtitulos = BuscarSubtitulos(movieUrl.Trim());
                        return true;
                    }
                    catch { return false; }
                }).WaitAsync(TimeSpan.FromSeconds(25));
            }
            catch (TimeoutException) { listo = false; }
            _subtitulosExternos = subtitulos;

            if (_isCerrando) return;

            if (!listo)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                MessageBox.Show(
                    "El archivo de video no responde (¿unidad X: desconectada o Drive lento?).\n" +
                    "Espera unos segundos y vuelve a intentar.",
                    "Reproducción", MessageBoxButton.OK, MessageBoxImage.Warning);
                CerrarReproductor();
                return;
            }

            IniciarReproduccion(movieUrl);
        }

        private void IniciarReproduccion(string movieUrl)
        {
            // El calentamiento/recuperación pudo tardar más que la vida de la
            // vista: con el player ya desmontado no hay nada que iniciar.
            if (_mediaPlayer == null || _isCerrando) return;

            try
            {
                // Idempotente: normalmente ya lo asignó PrepararYReproducir
                // antes del calentamiento; esto cubre la ruta de recuperación.
                if (VlcVideoView.MediaPlayer == null)
                    VlcVideoView.MediaPlayer = _mediaPlayer;

                var options = new[]
                {
                    // 8s de buffer: X: es un montaje rclone (Drive); con 500ms
                    // cada seek vaciaba el buffer y VLC quedaba clavado esperando.
                    ":file-caching=8000",
                    ":input-fast-seek",
                    ":no-video-title-show"
                };

                string path = movieUrl.Trim();

                Media media = path.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? new Media(_libVLC, path, FromType.FromLocation, options)
                    : new Media(_libVLC, path, FromType.FromPath, options);

                _mediaPlayer.Media = media;
                media.Dispose();

                // Cada carga de media (inicio o recuperación) vuelve a
                // necesitar sus subtítulos externos.
                _subtitulosAgregados = false;

                _mediaPlayer.Play();
                _expectedPlaying = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar el video: {ex.Message}");
            }
        }

        // ── Watchdog: recuperación automática tras un cuelgue de VLC ─────────
        // Si deberíamos estar reproduciendo pero el tiempo lleva ~6s congelado
        // (rclone dejó de servir datos, VLC quedó "pausado" solo), se recarga
        // el medio y se retoma unos segundos antes del punto del cuelgue.

        private async void RecuperarReproduccion()
        {
            if (_isCerrando || _recuperando || string.IsNullOrEmpty(_movieUrlPendiente)) return;
            _recuperando = true;

            // Tope: si 3 recuperaciones seguidas no lograron avanzar ni un
            // frame, la unidad no está sirviendo datos. Mensaje claro y
            // salida limpia en vez de spinner infinito.
            if (++_recuperacionesSeguidas > 3)
            {
                _recuperando = false;
                MessageBox.Show(
                    "La unidad de video no está sirviendo datos (Drive/rclone sin respuesta).\n\n" +
                    "Prueba en este orden:\n" +
                    "  1. Espera un minuto y reintenta (Drive a veces limita el ritmo).\n" +
                    "  2. Reinicia el montaje rclone de X:.\n" +
                    "Tu progreso quedó guardado.",
                    "Reproducción interrumpida", MessageBoxButton.OK, MessageBoxImage.Warning);
                CerrarReproductor();
                return;
            }

            // _lastTimeMs y no _mediaPlayer.Time: en estado Ended/Error VLC
            // reporta -1 y reiniciaríamos la película desde cero.
            long t = Math.Max(0, _lastTimeMs - 3000);
            LoadingOverlay.Visibility = Visibility.Visible;

            var mp = _mediaPlayer;
            await System.Threading.Tasks.Task.Run(() => mp?.Stop());
            if (_isCerrando || _mediaPlayer == null) { _recuperando = false; return; }

            _totalLengthMs = 0;
            _seekApplied = false;
            _seekConfirmed = false;
            _seekRetries = 0;
            _pendingSeekMs = t;
            _lastTimeMs = -1;
            _stallTicks = 0;

            IniciarReproduccion(_movieUrlPendiente);
            _recuperando = false;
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

        // REGLA de todos los handlers de VLC: llegan por hilos nativos de
        // libvlc. Jamás bloquearlos (BeginInvoke, nunca Invoke: un Invoke
        // esperando al hilo de UI mientras la UI desmonta el player era un
        // deadlock esporádico) y jamás tocar un player ya en cierre.

        private void MediaPlayer_LengthChanged(object sender, MediaPlayerLengthChangedEventArgs e)
        {
            if (_isCerrando || e.Length <= 0 || e.Length <= _totalLengthMs) return;
            _totalLengthMs = e.Length;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isCerrando) return;
                LblTotalTime.Text = TimeSpan.FromMilliseconds(_totalLengthMs).ToString(@"hh\:mm\:ss");

                if (!_seekApplied && _pendingSeekMs > 0 && _pendingSeekMs < _totalLengthMs)
                {
                    _seekApplied = true;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_isCerrando && _mediaPlayer != null)
                            _mediaPlayer.Time = _pendingSeekMs;
                    }), DispatcherPriority.Background);
                }
            }));
        }

        private void MediaPlayer_Buffering(object sender, MediaPlayerBufferingEventArgs e)
        {
            if (_isCerrando) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isCerrando) return;
                LoadingOverlay.Visibility = e.Cache < 100 ? Visibility.Visible : Visibility.Collapsed;
            }));
        }

        private void MediaPlayer_EndReached(object sender, EventArgs e)
        {
            if (_isCerrando) return;

            // VLC también dispara EndReached cuando la unidad rclone corta el
            // stream a mitad de película (cree que el archivo terminó). Solo
            // es un final real si estábamos a <15s del largo total; si no,
            // es un corte de E/S y se recupera donde íbamos.
            bool finalReal = _totalLengthMs > 0 && _lastTimeMs >= _totalLengthMs - 15000;

            if (finalReal)
            {
                _expectedPlaying = false;
                Dispatcher.BeginInvoke(new Action(CerrarReproductor));
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(RecuperarReproduccion));
            }
        }

        private DateTime _ultimoErrorVlc = DateTime.MinValue;

        private void MediaPlayer_EncounteredError(object sender, EventArgs e)
        {
            if (_isCerrando) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isCerrando) return;

                // Primer error en un minuto: casi siempre es un corte de la
                // unidad rclone → intento de recuperación silenciosa. Si se
                // repite enseguida, el archivo/formato es el problema real.
                if ((DateTime.Now - _ultimoErrorVlc).TotalSeconds > 60)
                {
                    _ultimoErrorVlc = DateTime.Now;
                    RecuperarReproduccion();
                    return;
                }

                MessageBox.Show(
                    "VLC no pudo reproducir el video.\nVerifica que el archivo no esté dañado y el formato sea compatible (mp4, mkv, avi).",
                    "Error de Reproducción", MessageBoxButton.OK, MessageBoxImage.Error);
                CerrarReproductor();
            }));
        }

        private void PlayerView_Unloaded(object sender, RoutedEventArgs e)
        {
            // A partir de aquí ningún callback de VLC debe tocar la vista.
            _isCerrando = true;
            _expectedPlaying = false;

            _uiSyncTimer?.Stop();
            _seekTimer?.Stop();
            _previewTimer?.Stop();

            // Si el player se descarga con el cursor oculto, sin esto el resto
            // de la app quedaba sin cursor (el override es global).
            CambiarEstadoCursor(EstadoCursor.Liberado);

            if (_parentWindow != null)
            {
                _parentWindow.LocationChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.SizeChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.StateChanged -= ParentWindow_LocationOrSizeChanged;
                _parentWindow.Activated -= ParentWindow_Activated;
                _parentWindow.Deactivated -= ParentWindow_Deactivated;
            }

            // Desmontaje seguro del player: desuscribir ANTES de disponer y
            // disponer FUERA del hilo de UI. Dispose aquí mismo, con VLC aún
            // disparando eventos hacia este hilo, era un deadlock /
            // AccessViolation esporádico (los crashes "de la nada" al cerrar
            // o cambiar de película).
            var mp = _mediaPlayer;
            var lib = _libVLC;
            _mediaPlayer = null;
            _libVLC = null;

            if (mp != null)
            {
                mp.EncounteredError -= MediaPlayer_EncounteredError;
                mp.LengthChanged -= MediaPlayer_LengthChanged;
                mp.Buffering -= MediaPlayer_Buffering;
                mp.EndReached -= MediaPlayer_EndReached;
                mp.Playing -= MediaPlayer_Playing;
            }
            VlcVideoView.MediaPlayer = null;

            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    mp?.Stop();
                    mp?.Dispose();
                    lib?.Dispose();
                }
                catch (Exception ex) { App.RegistrarCrash("PlayerView.Desmontaje", ex); }
            });
        }

        private void UiSyncTimer_Tick(object sender, EventArgs e)
        {
            if (_mediaPlayer == null || _isCerrando) return;

            long timeMs = _mediaPlayer.Time;

            if (!_isDraggingSlider && _mediaPlayer.IsPlaying)
            {
                TimeSlider.Value = _mediaPlayer.Position;
                LblCurrentTime.Text = TimeSpan.FromMilliseconds(timeMs).ToString(@"hh\:mm\:ss");
                if (_totalLengthMs > 0)
                    LblTotalTime.Text = TimeSpan.FromMilliseconds(_totalLengthMs).ToString(@"hh\:mm\:ss");
            }

            // Reanudación robusta: confirmar que el salto de reanudación cayó y,
            // si no (VLC lo descartó por no estar seekable a tiempo), reintentar.
            // Sin esto, un seek perdido dejaba la película corriendo desde 0.
            if (_pendingSeekMs > 0 && !_seekConfirmed && !_isDraggingSlider
                && _seekDeltaMs == 0 && _mediaPlayer.IsPlaying)
            {
                if (timeMs >= _pendingSeekMs - 1500)
                {
                    _seekConfirmed = true;   // llegó al punto: reanudación lograda
                    _pendingSeekMs = 0;
                    _seekRetries = 0;
                }
                else if (_mediaPlayer.IsSeekable && timeMs < _pendingSeekMs - 3000
                         && _seekRetries < 10)
                {
                    _seekRetries++;          // el salto no tomó: reintentar
                    _mediaPlayer.Time = _pendingSeekMs;
                    _stallTicks = 0;
                }
            }

            // Watchdog: tiempo congelado cuando deberíamos estar reproduciendo.
            if (_expectedPlaying && !_recuperando && !_isDraggingSlider && _seekDeltaMs == 0)
            {
                if (timeMs != _lastTimeMs)
                {
                    _stallTicks = 0;
                    _recuperacionesSeguidas = 0;  // reproduce de verdad: contador limpio
                }
                else if (++_stallTicks >= 12)     // 12 ticks x 500ms = 6s clavado
                {
                    _stallTicks = 0;
                    RecuperarReproduccion();
                }
            }
            _lastTimeMs = timeMs;

            // Autoguardado de progreso cada 30s: si la app o VLC mueren,
            // "continuar viendo" no pierde la sesión completa.
            if (++_autosaveTicks >= 60 && _expectedPlaying && timeMs > 5000)
            {
                _autosaveTicks = 0;
                GuardarProgresoSilencioso(timeMs / 1000.0);
            }
        }

        private void GuardarProgresoSilencioso(double seconds)
        {
            var window = _parentWindow ?? Window.GetWindow(this);
            if (window?.DataContext is MyCinema.ViewModels.MainViewModel mainVm
                && mainVm.SelectedMovie != null)
            {
                // Ver una escena del banco no avanza la película: si se guardara,
                // el progreso quedaría en el minuto de la escena y se perdería
                // el punto real donde ibas.
                if (mainVm.ModoEscena) return;

                var dbService = ((App)Application.Current).GetService<MyCinema.Services.IDatabaseService>();
                _ = dbService?.SaveProgressAsync(mainVm.SelectedMovie.Id, seconds);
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
                    AcumularSeek(+10000);
                    e.Handled = true;
                    break;
                case Key.Left:
                    AcumularSeek(-10000);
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
                case Key.I:
                    _sceneInMs = _mediaPlayer.Time;
                    MostrarToast($"🎬 IN marcado: {FormatearMs(_sceneInMs)}   (pulsa [O] al final de la escena)");
                    e.Handled = true;
                    break;
                case Key.O:
                    MarcarOut();
                    e.Handled = true;
                    break;
                case Key.S:
                    CiclarSubtitulos();
                    e.Handled = true;
                    break;
            }

            UserControl_MouseMove(sender, null);
        }

        // ── Subtítulos externos ──────────────────────────────────────────────

        private static readonly string[] ExtensionesSubtitulo =
            { ".srt", ".ass", ".ssa", ".sub", ".vtt" };

        // Archivos de subtítulo junto a la película: mismo nombre base, con
        // sufijos permitidos ("Pelicula.srt", "Pelicula.es.srt", ...).
        private static string[] BuscarSubtitulos(string moviePath)
        {
            try
            {
                var dir = Path.GetDirectoryName(moviePath);
                var nombreBase = Path.GetFileNameWithoutExtension(moviePath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(nombreBase))
                    return Array.Empty<string>();

                return Directory.EnumerateFiles(dir)
                    .Where(f => ExtensionesSubtitulo.Contains(Path.GetExtension(f).ToLowerInvariant())
                             && Path.GetFileNameWithoutExtension(f)
                                    .StartsWith(nombreBase, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f)
                    .ToArray();
            }
            catch { return Array.Empty<string>(); }
        }

        // VLC ya está reproduciendo: es el momento seguro para AddSlave.
        private void MediaPlayer_Playing(object sender, EventArgs e)
        {
            if (_isCerrando || _subtitulosAgregados) return;
            _subtitulosAgregados = true;
            Dispatcher.BeginInvoke(new Action(AgregarSubtitulosExternos));
        }

        private void AgregarSubtitulosExternos()
        {
            if (_isCerrando || _mediaPlayer == null || _subtitulosExternos.Length == 0) return;

            bool primero = true;
            int cargados = 0;
            foreach (var sub in _subtitulosExternos)
            {
                try
                {
                    // El primero queda seleccionado: si el usuario bajó el
                    // subtítulo aparte es porque quiere verlo.
                    if (_mediaPlayer.AddSlave(MediaSlaveType.Subtitle,
                            new Uri(sub).AbsoluteUri, primero))
                    {
                        cargados++;
                        primero = false;
                    }
                }
                catch { /* un subtítulo inválido no debe romper la reproducción */ }
            }

            if (cargados > 0)
                MostrarToast($"💬 {cargados} subtítulo(s) externo(s) cargado(s) — [S] cambia de pista");
        }

        // Menú de pistas de subtítulos (incluye las internas del MKV y "Deshabilitar").
        private void BtnSubtitulos_Click(object sender, RoutedEventArgs e)
        {
            if (_mediaPlayer == null) return;

            var menu = new ContextMenu();
            var pistas = _mediaPlayer.SpuDescription;

            if (pistas == null || pistas.Length == 0)
            {
                menu.Items.Add(new MenuItem { Header = "Sin subtítulos disponibles", IsEnabled = false });
            }
            else
            {
                int actual = _mediaPlayer.Spu;
                foreach (var pista in pistas)
                {
                    int id = pista.Id;
                    var item = new MenuItem
                    {
                        Header = string.IsNullOrEmpty(pista.Name) ? $"Pista {id}" : pista.Name,
                        IsCheckable = true,
                        IsChecked = id == actual,
                    };
                    item.Click += (s2, e2) =>
                    {
                        _mediaPlayer?.SetSpu(id);
                        MostrarToast($"💬 Subtítulos: {(id == -1 ? "desactivados" : pista.Name)}");
                    };
                    menu.Items.Add(item);
                }
            }

            menu.PlacementTarget = sender as UIElement;
            menu.IsOpen = true;
            UserControl_MouseMove(sender, null);   // no auto-ocultar con el menú abierto
        }

        // [S]: cicla entre las pistas disponibles (incluida "Deshabilitar").
        private void CiclarSubtitulos()
        {
            if (_mediaPlayer == null) return;
            var pistas = _mediaPlayer.SpuDescription;
            if (pistas == null || pistas.Length == 0)
            {
                MostrarToast("Sin subtítulos disponibles");
                return;
            }

            int actual = _mediaPlayer.Spu;
            int idx = Array.FindIndex(pistas, p => p.Id == actual);
            var siguiente = pistas[(idx + 1) % pistas.Length];
            _mediaPlayer.SetSpu(siguiente.Id);
            MostrarToast($"💬 Subtítulos: {(siguiente.Id == -1 ? "desactivados" : siguiente.Name)}");
        }

        // ── Marcador de escenas ──────────────────────────────────────────────

        private static string FormatearMs(long ms)
        {
            var t = TimeSpan.FromMilliseconds(ms);
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";
        }

        private void MostrarToast(string mensaje)
        {
            SceneToastText.Text = mensaje;
            SceneToast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // Reproduce exactamente in→out (llamado por el diálogo de escenas):
        // permite verificar el corte antes de decidir guardarlo o descartarlo.
        private void PrevisualizarCorte(long inMs, long outMs)
        {
            if (_mediaPlayer == null) return;
            _previewOutMs = outMs;
            _stallTicks = 0;
            _mediaPlayer.Time = inMs;
            _expectedPlaying = true;
            _mediaPlayer.Play();
            _previewTimer.Start();
        }

        private async void MarcarOut()
        {
            if (_sceneInMs < 0)
            {
                MostrarToast("Primero marca el inicio de la escena con [I]");
                return;
            }

            long outMs = _mediaPlayer.Time;
            if (outMs <= _sceneInMs)
            {
                MostrarToast("El OUT debe ser posterior al IN; vuelve a marcar con [I]");
                return;
            }

            var window = _parentWindow ?? Window.GetWindow(this);
            if (window?.DataContext is not MyCinema.ViewModels.MainViewModel mainVm
                || mainVm.SelectedMovie == null)
            {
                MostrarToast("No hay película seleccionada; no se puede guardar la escena");
                return;
            }

            // Pausamos mientras el popup está abierto. El estado DialogoAbierto
            // desarma el auto-ocultado: sin él, el tick del _activityTimer
            // (que sigue vivo durante el ShowDialog modal) volvía a esconder
            // el cursor global y dejaba el diálogo sin mouse en fullscreen.
            bool estabaReproduciendo = _mediaPlayer.IsPlaying;
            if (estabaReproduciendo)
            {
                _expectedPlaying = false;
                _mediaPlayer.Pause();
            }
            CambiarEstadoCursor(EstadoCursor.DialogoAbierto);

            var app = (App)Application.Current;
            var bank = app.GetService<MyCinema.Services.ISceneBankService>();

            try
            {
                // 1) El corte se guarda YA, con tags vacíos: es el dato caro
                // (requiere estar viendo la película en el momento exacto).
                // La etiqueta es enriquecimiento posterior opcional; cancelar
                // el diálogo ya no pierde el corte.
                var db = app.GetService<MyCinema.Services.IDatabaseService>();
                var movies = app.GetService<MyCinema.Services.IMovieService>();

                var local = await db.GetMovieByTmdbIdAsync(mainVm.SelectedMovie.Id);
                var historial = await db.GetWatchHistoryAsync(mainVm.SelectedMovie.Id);
                string director = await movies.GetDirectorAsync(mainVm.SelectedMovie.Id);

                long inMs = _sceneInMs;
                string sceneId = await bank.AddSceneAsync(new MyCinema.Models.SceneDraft
                {
                    TmdbId = mainVm.SelectedMovie.Id,
                    Title = mainVm.SelectedMovie.Title,
                    Director = director,
                    Year = int.TryParse(mainVm.SelectedMovie.Year, out int y) ? y : 0,
                    FilePath = local?.FilePath ?? mainVm.SelectedMovie.VideoUrl,
                    Rating = local?.UserRating ?? 0,
                    Watchings = historial.ConvertAll(h => h.WatchedAt),
                    In = TimeSpan.FromMilliseconds(inMs),
                    Out = TimeSpan.FromMilliseconds(outMs),
                });
                _sceneInMs = -1;   // el corte ya está a salvo

                // 2) Verificación y decisión: el diálogo permite ajustar el
                // in/out con precisión, PROBAR el corte en el player, y recién
                // ahí guardar — o descartar, que elimina el corte del banco.
                var dialog = new SceneMarkerDialog(
                    TimeSpan.FromMilliseconds(inMs),
                    TimeSpan.FromMilliseconds(outMs),
                    await bank.GetTagGroupsAsync(),
                    tiempoActual: () => _mediaPlayer?.Time ?? 0,
                    previsualizar: PrevisualizarCorte)
                { Owner = window };

                bool guardar = dialog.ShowDialog() == true;
                _previewTimer.Stop();  // por si quedó una previsualización corriendo

                if (guardar)
                {
                    if (dialog.TiemposCambiados)
                        await bank.UpdateSceneTimingAsync(mainVm.SelectedMovie.Id, sceneId,
                                                          dialog.InEditado, dialog.OutEditado);
                    await bank.UpdateSceneAsync(mainVm.SelectedMovie.Id, sceneId,
                        new MyCinema.Models.SceneEdit
                        {
                            Tags = dialog.TagsSeleccionados,
                            Mood = dialog.Mood,
                            Intensity = dialog.Intensidad,
                            Note = dialog.Nota,
                            IntroCandidate = dialog.CandidataIntro,
                            LookOverride = dialog.LookOverride,
                        });
                    MostrarToast($"✅ Escena {sceneId} guardada: "
                        + $"{FormatearMs((long)dialog.InEditado.TotalMilliseconds)} → "
                        + $"{FormatearMs((long)dialog.OutEditado.TotalMilliseconds)}");
                }
                else
                {
                    // Descartar = borrar el corte que se guardó defensivamente
                    // en el paso 1 (un crash a mitad del diálogo no lo pierde,
                    // pero cancelar sí lo elimina de verdad).
                    await bank.DeleteSceneAsync(mainVm.SelectedMovie.Id, sceneId);
                    MostrarToast("🗑 Corte descartado");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo guardar la escena:\n{ex.Message}",
                    "Banco de escenas", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                if (estabaReproduciendo)
                {
                    _expectedPlaying = true;
                    _stallTicks = 0;
                    _mediaPlayer.Play();
                }
                // Diálogo cerrado: cursor visible y auto-ocultado rearmado.
                CambiarEstadoCursor(EstadoCursor.ControlesVisibles);
                this.Focus();
                Keyboard.Focus(this);
            }
        }

        // Acumula saltos de flechas y aplica un único seek 300ms después de la
        // última pulsación. Feedback inmediato en el label; el video salta una
        // sola vez (cada seek sobre rclone es caro).
        private void AcumularSeek(long deltaMs)
        {
            if (_mediaPlayer == null) return;
            _seekDeltaMs += deltaMs;

            long preview = Math.Max(0, _mediaPlayer.Time + _seekDeltaMs);
            if (_totalLengthMs > 0) preview = Math.Min(preview, _totalLengthMs);
            LblCurrentTime.Text = TimeSpan.FromMilliseconds(preview).ToString(@"hh\:mm\:ss");

            _seekTimer.Stop();
            _seekTimer.Start();
        }

        private void SeekTimer_Tick(object sender, EventArgs e)
        {
            _seekTimer.Stop();
            if (_mediaPlayer == null || _seekDeltaMs == 0) { _seekDeltaMs = 0; return; }

            long target = Math.Max(0, _mediaPlayer.Time + _seekDeltaMs);
            if (_totalLengthMs > 0) target = Math.Min(target, Math.Max(0, _totalLengthMs - 2000));
            _seekDeltaMs = 0;
            _stallTicks = 0;      // un seek legítimo no debe contar como cuelgue
            // Un salto manual manda: cancela la reanudación pendiente para que
            // el reintento no te devuelva al punto guardado.
            _pendingSeekMs = 0;
            _seekConfirmed = true;
            _mediaPlayer.Time = target;
        }

        // ── Controles UI ─────────────────────────────────────────────────────

        private void CambiarEstadoCursor(EstadoCursor nuevo)
        {
            _estadoCursor = nuevo;
            switch (nuevo)
            {
                case EstadoCursor.ControlesVisibles:
                    Mouse.OverrideCursor = null;
                    ControlsOverlay.Visibility = Visibility.Visible;
                    _activityTimer.Stop();
                    _activityTimer.Start();
                    break;

                case EstadoCursor.ReproduciendoSinActividad:
                    Mouse.OverrideCursor = Cursors.None;
                    ControlsOverlay.Visibility = Visibility.Collapsed;
                    _activityTimer.Stop();
                    break;

                case EstadoCursor.DialogoAbierto:
                    Mouse.OverrideCursor = null;
                    _activityTimer.Stop();
                    break;

                case EstadoCursor.Liberado:
                    Mouse.OverrideCursor = null;
                    _activityTimer.Stop();
                    break;
            }
        }

        private void UserControl_MouseMove(object sender, MouseEventArgs e)
        {
            // Con un diálogo abierto (o el player ya descargado), la actividad
            // del mouse no debe rearmar el auto-ocultado.
            if (_estadoCursor == EstadoCursor.DialogoAbierto || _estadoCursor == EstadoCursor.Liberado)
                return;
            CambiarEstadoCursor(EstadoCursor.ControlesVisibles);
        }

        private void OcultarControles()
        {
            if (_estadoCursor != EstadoCursor.ControlesVisibles) return;
            CambiarEstadoCursor(EstadoCursor.ReproduciendoSinActividad);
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
                _expectedPlaying = false;   // pausa del usuario: el watchdog descansa
                _mediaPlayer.Pause();
                IconPlayPause.Kind = MaterialDesignThemes.Wpf.PackIconKind.Play;
            }
            else
            {
                _expectedPlaying = true;
                _stallTicks = 0;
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
            if (_mediaPlayer != null)
            {
                _stallTicks = 0;  // darle aire al buffer tras el salto
                // Salto manual: cancela la reanudación pendiente (ver SeekTimer_Tick).
                _pendingSeekMs = 0;
                _seekConfirmed = true;
                _mediaPlayer.Position = (float)TimeSlider.Value;
            }
        }

        // ── Cerrar ───────────────────────────────────────────────────────────

        private async void CerrarReproductor()
        {
            if (_isCerrando) return;
            _isCerrando = true;
            _expectedPlaying = false;

            _uiSyncTimer?.Stop();
            _seekTimer?.Stop();
            _previewTimer?.Stop();
            CambiarEstadoCursor(EstadoCursor.Liberado);

            // En estado Ended/Error VLC reporta Time = -1: sin el fallback a
            // _lastTimeMs, el final natural de la película calculaba 0 s, no
            // se marcaba como vista y quedaba clavada en "Continuar viendo".
            long timeMs = _mediaPlayer?.Time ?? -1;
            if (timeMs <= 0) timeMs = _lastTimeMs;
            double currentSeconds = timeMs > 0 ? timeMs / 1000.0 : 0;

            var mp = _mediaPlayer;
            await System.Threading.Tasks.Task.Run(() => mp?.Stop());

            var window = Window.GetWindow(this);
            if (window?.DataContext is MyCinema.ViewModels.MainViewModel mainVm)
            {
                // ModoEscena: se estaba viendo una escena del banco, no la
                // película. No se guarda progreso NI se marca como vista — el
                // punto real donde ibas debe quedar intacto.
                if (mainVm.SelectedMovie != null && currentSeconds > 5 && !mainVm.ModoEscena)
                {
                    var dbService = ((App)Application.Current).GetService<MyCinema.Services.IDatabaseService>();
                    if (dbService != null)
                    {
                        bool terminada = _totalLengthMs > 0 && currentSeconds * 1000 >= _totalLengthMs * 0.9;
                        if (terminada)
                        {
                            await dbService.MarkAsWatchedAsync(mainVm.SelectedMovie.Id);
                            await dbService.SaveProgressAsync(mainVm.SelectedMovie.Id, 0); // sale de "Continuar viendo"

                            // La fecha de visualización es el dato con el que CineReel
                            // arma el reel del mes: se empuja al banco en ESTE momento,
                            // no en el del marcado de escenas (que ocurre antes).
                            try
                            {
                                var bankService = ((App)Application.Current)
                                    .GetService<MyCinema.Services.ISceneBankService>();
                                if (bankService != null)
                                {
                                    var local = await dbService.GetMovieByTmdbIdAsync(mainVm.SelectedMovie.Id);
                                    // MarkAsWatched acaba de agregar el WatchEntry de hoy:
                                    // pasamos TODAS las fechas al banco (watchings).
                                    var hist = await dbService.GetWatchHistoryAsync(mainVm.SelectedMovie.Id);
                                    await bankService.SyncMovieMetadataAsync(
                                        mainVm.SelectedMovie.Id, local?.UserRating,
                                        hist.ConvertAll(h => h.WatchedAt));
                                }
                            }
                            catch { /* el banco puede estar inaccesible; la BD ya quedó bien */ }
                        }
                        else
                        {
                            await dbService.SaveProgressAsync(mainVm.SelectedMovie.Id, currentSeconds);
                        }
                    }
                }

                mainVm.IsHeaderVisible = true;
                // Volver a la vista desde donde se abrió el reproductor
                // (Banco de Escenas, MovieDetail...), no siempre al Home.
                mainVm.Navigation.GoBack();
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