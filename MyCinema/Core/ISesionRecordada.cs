using MyCinema.Models;
using System.Threading.Tasks;

namespace MyCinema.Core
{
    // "Recordarme en este equipo": guarda qué perfil inició sesión para que,
    // al volver a abrir la app, se entre directo sin elegir perfil ni
    // escribir la contraseña.
    //
    // Es una interfaz (y no un static) para que los ViewModels no sepan
    // DÓNDE ni CÓMO se guarda: hoy es un archivo cifrado con DPAPI, mañana
    // podría ser otra cosa sin tocar Login ni MainViewModel.
    public interface ISesionRecordada
    {
        // Recuerda este perfil para el próximo arranque.
        void Guardar(UserProfile perfil);

        // Devuelve el perfil recordado, o null si no hay ninguno o si ya no
        // es válido (perfil borrado, contraseña cambiada, archivo de otro
        // usuario de Windows, archivo corrupto...). Nunca lanza.
        Task<UserProfile> RestaurarAsync();

        // Cierra la sesión recordada: el próximo arranque pide perfil.
        void Olvidar();
    }
}
