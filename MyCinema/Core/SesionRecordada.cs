using MyCinema.Models;
using MyCinema.Services;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MyCinema.Core
{
    // Implementación de "Recordarme" con DPAPI (Data Protection API de Windows).
    //
    // Qué se guarda: un archivo %LOCALAPPDATA%\MyCinema\sesion.dat con el Id
    // del perfil y una "huella" de su contraseña (SHA-256 del hash PBKDF2,
    // nunca la contraseña). Todo eso va CIFRADO con DPAPI en modo CurrentUser:
    // la clave de cifrado la maneja Windows y está atada a tu cuenta de
    // Windows. Si alguien copia el archivo a otro PC u otro usuario, no lo
    // puede descifrar y la app simplemente pide login.
    //
    // Para qué la huella: si cambias la contraseña del perfil, la huella deja
    // de coincidir y la sesión recordada se invalida sola.
    public class SesionRecordada : ISesionRecordada
    {
        // "Entropía" extra: un segundo secreto propio de la app que se mezcla
        // con la clave de Windows. Evita que OTRO programa que use DPAPI con
        // tu usuario descifre este archivo por accidente.
        private static readonly byte[] Entropia = Encoding.UTF8.GetBytes("MyCinema.SesionRecordada.v1");

        private readonly IDatabaseService _database;
        private readonly string _ruta;

        public SesionRecordada(IDatabaseService database)
            : this(database, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyCinema", "sesion.dat"))
        { }

        // Constructor con ruta, pensado para tests.
        public SesionRecordada(IDatabaseService database, string ruta)
        {
            _database = database;
            _ruta = ruta;
        }

        private record Contenido(int PerfilId, string Huella);

        public void Guardar(UserProfile perfil)
        {
            if (perfil == null) return;
            try
            {
                var json = JsonSerializer.SerializeToUtf8Bytes(
                    new Contenido(perfil.Id, Huella(perfil)));
                var cifrado = ProtectedData.Protect(json, Entropia, DataProtectionScope.CurrentUser);

                Directory.CreateDirectory(Path.GetDirectoryName(_ruta));
                File.WriteAllBytes(_ruta, cifrado);
            }
            catch (Exception ex)
            {
                // No poder recordar la sesión no es grave: solo habrá que
                // escribir la contraseña la próxima vez.
                RegistroErrores.Registrar("SesionRecordada.Guardar", ex);
            }
        }

        public async Task<UserProfile> RestaurarAsync()
        {
            try
            {
                if (!File.Exists(_ruta)) return null;

                var json = ProtectedData.Unprotect(
                    File.ReadAllBytes(_ruta), Entropia, DataProtectionScope.CurrentUser);
                var contenido = JsonSerializer.Deserialize<Contenido>(json);
                if (contenido == null) { Olvidar(); return null; }

                var perfiles = await _database.GetProfilesAsync();
                var perfil = perfiles.FirstOrDefault(p => p.Id == contenido.PerfilId);

                // Perfil borrado o contraseña cambiada: la sesión ya no vale.
                if (perfil == null || !CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(Huella(perfil)),
                        Encoding.UTF8.GetBytes(contenido.Huella ?? "")))
                {
                    Olvidar();
                    return null;
                }
                return perfil;
            }
            catch (Exception ex)
            {
                // Archivo corrupto o de otro usuario de Windows: se descarta
                // y se pide login normal. Nunca debe impedir abrir la app.
                RegistroErrores.Registrar("SesionRecordada.Restaurar", ex);
                Olvidar();
                return null;
            }
        }

        public void Olvidar()
        {
            try { if (File.Exists(_ruta)) File.Delete(_ruta); }
            catch (Exception ex) { RegistroErrores.Registrar("SesionRecordada.Olvidar", ex); }
        }

        private static string Huella(UserProfile perfil) =>
            Convert.ToBase64String(SHA256.HashData(
                Encoding.UTF8.GetBytes(perfil.PasswordHash ?? "")));
    }
}
