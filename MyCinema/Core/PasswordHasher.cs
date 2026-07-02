using System;
using System.Security.Cryptography;

namespace MyCinema.Core
{
    // Convierte una contraseña en un hash irreversible usando PBKDF2.
    // Cada perfil tiene su propio "salt" (bytes aleatorios) para que dos
    // usuarios con la misma contraseña no generen el mismo hash.
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 100_000;

        public static (string hash, string salt) Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
            return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
        }

        public static bool Verify(string password, string storedHash, string storedSalt)
        {
            byte[] salt = Convert.FromBase64String(storedSalt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

            // Comparación en tiempo fijo: evita filtrar información por el tiempo
            // que tarda en comparar (buena práctica de seguridad).
            return CryptographicOperations.FixedTimeEquals(
                hash, Convert.FromBase64String(storedHash));
        }
    }
}