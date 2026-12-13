using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace MyCinema.Models
{
    public class Movie : INotifyPropertyChanged
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("title")] public string Title { get; set; }
        [JsonPropertyName("overview")] public string Overview { get; set; }
        [JsonPropertyName("poster_path")] public string PosterPath { get; set; }
        [JsonPropertyName("release_date")] public string ReleaseDate { get; set; }
        [JsonPropertyName("vote_average")] public double VoteAverage { get; set; }

        // --- NUEVAS PROPIEDADES VITALES ---

        // Ruta local del archivo de video (X:\\Peliculas\\..., montaje rclone).
        // Se llena desde LocalMovie.FilePath; la app ya no habla con la API de Drive.
        private string _videoUrl;
        public string VideoUrl
        {
            get => _videoUrl;
            set => SetProperty(ref _videoUrl, value);
        }

        public string Genre { get; set; } = "General";

        // Permite inyectar una URL ya construida (ej. la guardada en la BD)
        private string _imageUrlOverride;
        public void SetImageUrl(string url) => _imageUrlOverride = url;

        public string ImageUrl => !string.IsNullOrEmpty(_imageUrlOverride)
            ? _imageUrlOverride
            : string.IsNullOrEmpty(PosterPath)
                ? "https://via.placeholder.com/500x750?text=No+Image"
                : $"https://image.tmdb.org/t/p/w500{PosterPath}";

        [JsonPropertyName("backdrop_path")] public string BackdropPath { get; set; }

        // Imagen horizontal en alta resolución para el hero.
        // Si la peli no tiene backdrop, cae de vuelta al póster.
        public string BackdropUrl =>
            !string.IsNullOrEmpty(BackdropPath)
                ? $"https://image.tmdb.org/t/p/w1280{BackdropPath}"
                : ImageUrl;

        public string Year => !string.IsNullOrEmpty(ReleaseDate) && ReleaseDate.Length >= 4 ? ReleaseDate.Substring(0, 4) : "N/A";
        public string Rating => VoteAverage.ToString("0.0");

        // INotifyPropertyChanged implementation and helper SetProperty
        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}