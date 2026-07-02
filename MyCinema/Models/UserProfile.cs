using SQLite;
using System;

namespace MyCinema.Models
{
    public class UserProfile
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public string Username { get; set; }

        // NUNCA guardamos la contraseña en texto plano: solo su hash + un "salt".
        public string PasswordHash { get; set; }
        public string PasswordSalt { get; set; }

        // Ruta local a la imagen de avatar (puede ser null si no eligió foto).
        public string AvatarPath { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}