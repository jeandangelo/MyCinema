using Microsoft.Extensions.DependencyInjection;
using MyCinema.Core;
using MyCinema.Services;
using MyCinema.ViewModels;
using MyCinema.Views;
using System;
using System.IO;
using System.Windows;

namespace MyCinema
{
    public partial class App : Application
    {
        private ServiceProvider _serviceProvider;

        public App()
        {
            IServiceCollection services = new ServiceCollection();

            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IMovieService, MovieService>();
            services.AddSingleton<IDatabaseService, DatabaseService>();
            services.AddSingleton<ILocalLibraryService, LocalLibraryService>();
            services.AddSingleton<IFileDialogService, FileDialogService>();
            services.AddSingleton<IDialogService, DialogService>();
            services.AddSingleton<ISessionService, SessionService>();
            services.AddSingleton<ISesionRecordada, SesionRecordada>();
            services.AddSingleton<ISceneBankService, SceneBankService>();
            services.AddSingleton<IThumbnailService, ThumbnailService>();

            services.AddSingleton<MainViewModel>();
            services.AddSingleton<HomeViewModel>();
            services.AddTransient<LoginViewModel>();
            services.AddTransient<ProfileSelectionViewModel>();
            services.AddTransient<CreateProfileViewModel>();
            services.AddTransient<MovieDetailViewModel>();
            services.AddTransient<PlayerViewModel>();
            services.AddTransient<LibraryViewModel>();
            services.AddTransient<VistasViewModel>();
            services.AddTransient<SceneBankViewModel>();
            services.AddTransient<EtiquetadorViewModel>();


            services.AddSingleton<Func<Type, ViewModelBase>>(provider =>
                viewModelType => (ViewModelBase)provider.GetRequiredService(viewModelType));

            _serviceProvider = services.BuildServiceProvider();
        }

        // Permite acceder a cualquier servicio registrado desde cualquier punto
        // de la app (usado en PlayerView para guardar progreso sin pasar por el command).
        public T GetService<T>() => _serviceProvider.GetRequiredService<T>();

        // ── Registro de crashes ───────────────────────────────────────────────
        // La reproducción sobre la unidad rclone falla de formas difíciles de
        // reproducir; sin log, cada crash es irrecuperable para el diagnóstico.
        // Todo lo no manejado queda en %LOCALAPPDATA%\MyCinema\logs\crash.log.
        // (Los crashes NATIVOS de libvlc no pasan por aquí; esto cubre el
        // lado .NET, que es donde vive el manejo del player.)

        // La escritura real vive en Core/RegistroErrores (accesible también
        // desde los ViewModels); esto queda como atajo para el code-behind.
        public static void RegistrarCrash(string origen, Exception ex) =>
            RegistroErrores.Registrar(origen, ex);

        private void ConfigurarManejoDeCrashes()
        {
            DispatcherUnhandledException += (s, args) =>
            {
                RegistrarCrash("Dispatcher", args.Exception);
                MessageBox.Show(
                    "Ocurrió un error inesperado (quedó registrado en logs\\crash.log):\n\n" +
                    args.Exception.Message,
                    "MyCinema", MessageBoxButton.OK, MessageBoxImage.Warning);
                args.Handled = true;   // la app sigue viva en vez de morir en silencio
            };

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
                RegistrarCrash("AppDomain", args.ExceptionObject as Exception
                    ?? new Exception(args.ExceptionObject?.ToString() ?? "desconocido"));

            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                RegistrarCrash("Task", args.Exception);
                args.SetObserved();
            };
        }

        // async void es aceptable SOLO aquí: es un manejador de evento de WPF
        // (OnStartup) y todo lo que puede fallar está dentro de try/catch.
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ConfigurarManejoDeCrashes();

            // La API key de TMDB se valida ANTES de levantar la UI: sin ella
            // media app no funciona y es mejor un error claro con los pasos.
            var errorConfig = AppConfig.Cargar();
            if (errorConfig != null)
            {
                MessageBox.Show(errorConfig, "MyCinema — configuración",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            var mainViewModel = _serviceProvider.GetRequiredService<MainViewModel>();

            // "Recordarme": si la última vez se inició sesión con la casilla
            // marcada, entramos directo al Home de ese perfil.
            var perfilRecordado = await _serviceProvider
                .GetRequiredService<ISesionRecordada>().RestaurarAsync();

            if (perfilRecordado != null)
            {
                _serviceProvider.GetRequiredService<ISessionService>().CurrentProfile = perfilRecordado;
                mainViewModel.IsHeaderVisible = true;
                mainViewModel.Navigation.NavigateTo<HomeViewModel>();
            }
            else
            {
                mainViewModel.IsHeaderVisible = false;
                mainViewModel.Navigation.NavigateTo<ProfileSelectionViewModel>();
            }

            var mainWindow = new MainWindow { DataContext = mainViewModel };
            mainWindow.Show();
        }
    }
}