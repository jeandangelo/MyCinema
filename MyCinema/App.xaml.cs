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
        private readonly ServiceProvider _serviceProvider;

        public App()
        {
            IServiceCollection services = new ServiceCollection();

            // 1. Registro de Servicios e Interfaces
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IMovieService, MovieService>();
            services.AddSingleton<IDatabaseService, DatabaseService>();
            services.AddSingleton<IGoogleDriveService, GoogleDriveService>();

            // 2. Registro de ViewModels
            services.AddSingleton<MainViewModel>();
            services.AddSingleton<HomeViewModel>();
            services.AddSingleton<LoginViewModel>();
            services.AddTransient<MovieDetailViewModel>();
            services.AddTransient<PlayerViewModel>();

            // 3. Fábrica de ViewModels para el NavigationService
            services.AddSingleton<Func<Type, ViewModelBase>>(provider =>
                viewModelType => (ViewModelBase)provider.GetRequiredService(viewModelType));

            _serviceProvider = services.BuildServiceProvider();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            var mainWindow = new MainWindow
            {
                DataContext = _serviceProvider.GetRequiredService<MainViewModel>()
            };
            mainWindow.Show();
            base.OnStartup(e);
        }
    }
}