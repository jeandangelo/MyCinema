using MyCinema.Core;
using MyCinema.Models;
using MyCinema.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace MyCinema.ViewModels
{
    public class ProfileSelectionViewModel : ViewModelBase
    {
        private readonly IDatabaseService _database;
        private readonly INavigationService _navigation;
        private readonly ISessionService _session;
        private readonly IDialogService _dialog;

        public ObservableCollection<UserProfile> Profiles { get; } = new ObservableCollection<UserProfile>();

        public RelayCommand SelectProfileCommand { get; }
        public RelayCommand AddProfileCommand { get; }

        public ProfileSelectionViewModel(
            IDatabaseService database,
            INavigationService navigation,
            ISessionService session,
            IDialogService dialog)
        {
            _database = database;
            _navigation = navigation;
            _session = session;
            _dialog = dialog;

            SelectProfileCommand = new RelayCommand(o => OnProfileSelected(o as UserProfile));
            AddProfileCommand = new RelayCommand(o => _navigation.NavigateTo<CreateProfileViewModel>());

            LoadProfilesAsync().SinEsperar("cargar los perfiles", _dialog);
        }

        private async Task LoadProfilesAsync()
        {
            var profiles = await _database.GetProfilesAsync();
            Profiles.Clear();
            foreach (var p in profiles) Profiles.Add(p);
        }

        private void OnProfileSelected(UserProfile profile)
        {
            if (profile == null) return;
            _session.PendingProfile = profile;              // dejamos el perfil elegido en la sesión
            _navigation.NavigateTo<LoginViewModel>();       // y vamos a pedir su contraseña
        }
    }
}