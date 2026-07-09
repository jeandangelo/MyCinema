using Microsoft.Extensions.DependencyInjection;
using MyCinema.Core;
using MyCinema.Services;
using MyCinema.ViewModels;
using MyCinema.Views;
using System;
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
            services.AddSingleton<ISceneBankService, SceneBankService>();

            services.AddSingleton<MainViewModel>();
            services.AddSingleton<HomeViewModel>();
            services.AddTransient<LoginViewModel>();
            services.AddTransient<ProfileSelectionViewModel>();
            services.AddTransient<CreateProfileViewModel>();
            services.AddTransient<MovieDetailViewModel>();
            services.AddTransient<PlayerViewModel>();
            services.AddTransient<LibraryViewModel>();
            services.AddTransient<SceneBankViewModel>();


            services.AddSingleton<Func<Type, ViewModelBase>>(provider =>
                viewModelType => (ViewModelBase)provider.GetRequiredService(viewModelType));

            _serviceProvider = services.BuildServiceProvider();
        }

        // Permite acceder a cualquier servicio registrado desde cualquier punto
        // de la app (usado en PlayerView para guardar progreso sin pasar por el command).
        public T GetService<T>() => _serviceProvider.GetRequiredService<T>();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var mainViewModel = _serviceProvider.GetRequiredService<MainViewModel>();
            mainViewModel.IsHeaderVisible = false;
            mainViewModel.Navigation.NavigateTo<ProfileSelectionViewModel>();

            var mainWindow = new MainWindow { DataContext = mainViewModel };
            mainWindow.Show();
        }
    }
}