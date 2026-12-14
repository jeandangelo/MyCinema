using MyCinema.Core;
using MyCinema.Models;

namespace MyCinema.ViewModels
{
    public class LoginViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly MainViewModel _mainViewModel;
        private readonly ISessionService _session;
        private readonly IDialogService _dialog;
        private readonly ISesionRecordada _sesionRecordada;

        // Datos del perfil elegido, para mostrarlos en la pantalla.
        public string ProfileName { get; }
        public string AvatarPath { get; }

        private string _password;
        public string Password { get => _password; set => SetProperty(ref _password, value); }

        // "Recordarme en este equipo". Marcado por defecto: es una app de
        // escritorio personal, lo normal es no volver a escribir la clave.
        private bool _recordarme = true;
        public bool Recordarme { get => _recordarme; set => SetProperty(ref _recordarme, value); }

        public RelayCommand LoginCommand { get; }
        public RelayCommand BackCommand { get; }

        public LoginViewModel(
            INavigationService navigation,
            MainViewModel mainViewModel,
            ISessionService session,
            IDialogService dialog,
            ISesionRecordada sesionRecordada)
        {
            _navigation = navigation;
            _mainViewModel = mainViewModel;
            _session = session;
            _dialog = dialog;
            _sesionRecordada = sesionRecordada;

            ProfileName = _session.PendingProfile?.Username;
            AvatarPath = _session.PendingProfile?.AvatarPath;

            LoginCommand = new RelayCommand(o => TryLogin());
            BackCommand = new RelayCommand(o => _navigation.NavigateTo<ProfileSelectionViewModel>());
        }

        private void TryLogin()
        {
            var profile = _session.PendingProfile;
            if (profile == null)
            {
                _navigation.NavigateTo<ProfileSelectionViewModel>();
                return;
            }

            if (string.IsNullOrEmpty(Password) ||
                !PasswordHasher.Verify(Password, profile.PasswordHash, profile.PasswordSalt))
            {
                _dialog.ShowMessage("Contraseña incorrecta.");
                return;
            }

            // Login correcto: iniciamos sesión y entramos al Home.
            _session.CurrentProfile = profile;
            _session.PendingProfile = null;

            if (Recordarme) _sesionRecordada.Guardar(profile);
            else _sesionRecordada.Olvidar();

            _mainViewModel.IsHeaderVisible = true;
            _navigation.NavigateTo<HomeViewModel>();
        }
    }
}