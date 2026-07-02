using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class CreateProfileViewModel : ViewModelBase
    {
        private readonly IDatabaseService _database;
        private readonly IFileDialogService _fileDialog;
        private readonly IDialogService _dialog;
        private readonly INavigationService _navigation;

        private string _username;
        public string Username { get => _username; set => SetProperty(ref _username, value); }

        private string _password;
        public string Password { get => _password; set => SetProperty(ref _password, value); }

        private string _confirmPassword;
        public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

        private string _avatarPath;
        public string AvatarPath { get => _avatarPath; set => SetProperty(ref _avatarPath, value); }

        public RelayCommand PickAvatarCommand { get; }
        public RelayCommand SaveCommand { get; }
        public RelayCommand CancelCommand { get; }

        public CreateProfileViewModel(
            IDatabaseService database,
            IFileDialogService fileDialog,
            IDialogService dialog,
            INavigationService navigation)
        {
            _database = database;
            _fileDialog = fileDialog;
            _dialog = dialog;
            _navigation = navigation;

            PickAvatarCommand = new RelayCommand(o =>
            {
                string path = _fileDialog.OpenImageFileDialog();
                if (!string.IsNullOrEmpty(path)) AvatarPath = path;
            });

            SaveCommand = new RelayCommand(async o => await SaveAsync());
            CancelCommand = new RelayCommand(o => _navigation.NavigateTo<ProfileSelectionViewModel>());
        }

        private async Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(Username))
            {
                _dialog.ShowMessage("El nombre de usuario no puede estar vacío.");
                return;
            }
            if (string.IsNullOrEmpty(Password))
            {
                _dialog.ShowMessage("Debes ingresar una contraseña.");
                return;
            }
            if (Password != ConfirmPassword)
            {
                _dialog.ShowMessage("Las contraseñas no coinciden.");
                return;
            }

            var existing = await _database.GetProfileByUsernameAsync(Username.Trim());
            if (existing != null)
            {
                _dialog.ShowMessage("Ya existe un perfil con ese nombre.");
                return;
            }

            var (hash, salt) = PasswordHasher.Hash(Password);
            await _database.CreateProfileAsync(new UserProfile
            {
                Username = Username.Trim(),
                PasswordHash = hash,
                PasswordSalt = salt,
                AvatarPath = AvatarPath,
                CreatedAt = DateTime.Now
            });

            _navigation.NavigateTo<ProfileSelectionViewModel>(); // volvemos a la selección
        }
    }
}