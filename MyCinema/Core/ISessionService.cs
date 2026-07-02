using MyCinema.Models;

namespace MyCinema.Core
{
    public interface ISessionService
    {
        // Perfil con la sesión iniciada (null = nadie logueado).
        UserProfile CurrentProfile { get; set; }

        // Perfil que se eligió en la pantalla de selección y está
        // esperando que ingrese su contraseña.
        UserProfile PendingProfile { get; set; }
    }
}