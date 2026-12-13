using SQLite;
using MyCinema.Models;
using System.IO;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace MyCinema.Services
{
    public class DatabaseService : IDatabaseService
    {
        private SQLiteAsyncConnection _database;
        private readonly Lazy<Task> _init;

        public DatabaseService()
        {
            // Init single-flight: el Home dispara varias consultas en paralelo
            // al arrancar y el "if (_database != null) return" dejaba pasar a
            // la segunda ANTES de que existieran las tablas
            // (SQLiteException: no such table: LocalMovie).
            _init = new Lazy<Task>(InitCore);
        }

        private Task Init() => _init.Value;

        private async Task InitCore()
        {
            var databasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyCinema_Final_v2.db");

            var db = new SQLiteAsyncConnection(databasePath);
            await db.CreateTableAsync<LocalMovie>();
            await db.CreateTableAsync<WatchEntry>();
            await db.CreateTableAsync<SceneMarker>();
            await db.CreateTableAsync<UserProfile>();

            // Publicar la conexión SOLO con las tablas ya creadas.
            _database = db;
        }

        // --- VINCULACIÓN DE ARCHIVO LOCAL (rclone) ---
        // FilePath ahora es SIEMPRE la ruta local del archivo de video.
        public async Task UpdateMovieLinkAsync(int tmdbId, string localFilePath)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.FilePath = localFilePath;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = tmdbId,
                    FilePath = localFilePath,
                    IsWatched = false
                });
            }
        }

        // --- PROGRESO DE REPRODUCCIÓN ("continuar viendo") ---
        public async Task SaveProgressAsync(int tmdbId, double seconds)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.ProgressSeconds = seconds;
                // Se marca SIEMPRE, también al terminar (seconds = 0): aunque la
                // película salga de "Continuar viendo", la marca sirve para
                // ordenarla si se vuelve a empezar.
                movie.LastPlayedAt = DateTime.Now;
                await _database.UpdateAsync(movie);
            }
        }

        // --- MODO LETTERBOXD ---

        // Solo el rating: no toca la review existente (a diferencia de
        // SetRatingAndReviewAsync, que pisa ambos campos).
        public async Task SetRatingAsync(int tmdbId, double? userRating)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.UserRating = userRating;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = tmdbId,
                    UserRating = userRating
                });
            }
        }

        public async Task SetRatingAndReviewAsync(int tmdbId, double? userRating, string reviewText)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.UserRating = userRating;
                movie.ReviewText = reviewText;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = tmdbId,
                    UserRating = userRating,
                    ReviewText = reviewText
                });
            }
        }

        public Task MarkAsWatchedAsync(int tmdbId) => LogWatchAsync(tmdbId, DateTime.Now);

        public async Task LogWatchAsync(int tmdbId, DateTime watchedAt)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.IsWatched = true;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = tmdbId,
                    IsWatched = true
                });
            }

            await _database.InsertAsync(new WatchEntry
            {
                TmdbId = tmdbId,
                WatchedAt = watchedAt
            });
        }

        public async Task DeleteWatchEntryAsync(int watchEntryId)
        {
            await Init();
            var entry = await _database.Table<WatchEntry>()
                                       .Where(w => w.Id == watchEntryId)
                                       .FirstOrDefaultAsync();
            if (entry == null) return;

            await _database.DeleteAsync(entry);

            // Sin fechas en el diario, "vista" ya no es cierto: se desmarca
            // para que no siga apareciendo en la pantalla Vistas.
            int quedan = await _database.Table<WatchEntry>()
                                        .Where(w => w.TmdbId == entry.TmdbId)
                                        .CountAsync();
            if (quedan == 0)
            {
                var movie = await GetMovieByTmdbIdAsync(entry.TmdbId);
                if (movie != null && movie.IsWatched)
                {
                    movie.IsWatched = false;
                    await _database.UpdateAsync(movie);
                }
            }
        }

        public async Task<Dictionary<int, DateTime>> GetLastWatchDatesAsync()
        {
            await Init();
            var todas = await _database.Table<WatchEntry>().ToListAsync();
            var ultimas = new Dictionary<int, DateTime>();
            foreach (var w in todas)
                if (!ultimas.TryGetValue(w.TmdbId, out var f) || w.WatchedAt > f)
                    ultimas[w.TmdbId] = w.WatchedAt;
            return ultimas;
        }

        public async Task SetReviewAsync(int tmdbId, string reviewText)
        {
            await Init();
            string texto = string.IsNullOrWhiteSpace(reviewText) ? null : reviewText.Trim();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.ReviewText = texto;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie { TmdbId = tmdbId, ReviewText = texto });
            }
        }

        public async Task SetFavoriteAsync(int tmdbId, bool isFavorite)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.IsFavorite = isFavorite;
                await _database.UpdateAsync(movie);
            }
            else
            {
                await _database.InsertAsync(new LocalMovie { TmdbId = tmdbId, IsFavorite = isFavorite });
            }
        }

        public async Task<List<WatchEntry>> GetWatchHistoryAsync(int tmdbId)
        {
            await Init();
            return await _database.Table<WatchEntry>()
                            .Where(w => w.TmdbId == tmdbId)
                            .OrderByDescending(w => w.WatchedAt)
                            .ToListAsync();
        }

        public async Task AddSceneMarkerAsync(SceneMarker marker)
        {
            await Init();
            await _database.InsertAsync(marker);
        }

        public async Task<List<SceneMarker>> GetSceneMarkersAsync(int tmdbId)
        {
            await Init();
            return await _database.Table<SceneMarker>()
                            .Where(s => s.TmdbId == tmdbId)
                            .ToListAsync();
        }

        // --- CONSULTAS GENERALES ---

        public async Task<LocalMovie> GetMovieByTmdbIdAsync(int tmdbId)
        {
            await Init();
            return await _database.Table<LocalMovie>().FirstOrDefaultAsync(m => m.TmdbId == tmdbId);
        }

        public async Task<List<LocalMovie>> GetWatchlistAsync()
        {
            await Init();
            return await _database.Table<LocalMovie>()
                            .Where(m => m.IsWatchlist)
                            .ToListAsync();
        }

        // BIBLIOTECA = "lo que TENGO" (C1): películas con archivo vinculado, se
        // vean o no. Antes filtraba por IsWatched, que es otra pregunta (¿la vi?)
        // y mezclaba biblioteca con diario.
        public async Task<List<LocalMovie>> GetLibraryAsync()
        {
            await Init();
            return await _database.Table<LocalMovie>()
                            .Where(m => m.FilePath != null && m.FilePath != "")
                            .ToListAsync();
        }

        // VISTAS / DIARIO = "lo que VI" (C1): historial de películas marcadas
        // como vistas, con o sin archivo. Independiente de la Biblioteca.
        public async Task<List<LocalMovie>> GetWatchedAsync()
        {
            await Init();
            return await _database.Table<LocalMovie>()
                            .Where(m => m.IsWatched)
                            .ToListAsync();
        }

        public async Task SaveMovieAsync(LocalMovie movie)
        {
            await Init();
            if (movie.Id != 0)
                await _database.UpdateAsync(movie);
            else
                await _database.InsertAsync(movie);
        }

        public async Task<LocalMovie> GetMovieAsync(int id) => await GetMovieByTmdbIdAsync(id);

        // --- METADATA COMPLETA (arregla los stubs sin título/póster) ---
        public async Task SaveMovieMetadataAsync(Movie movie)
        {
            await Init();
            var existing = await GetMovieByTmdbIdAsync(movie.Id);

            if (existing == null)
            {
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = movie.Id,
                    Title = movie.Title,
                    ImageUrl = movie.ImageUrl,   // URL completa lista para bindear
                    Overview = movie.Overview,
                    Year = movie.Year,
                    Rating = movie.Rating,
                    AddedAt = DateTime.Now
                });
            }
            else
            {
                // NO tocamos FilePath, ProgressSeconds, IsWatchlist, etc.
                existing.Title = movie.Title;
                existing.ImageUrl = movie.ImageUrl;
                existing.Overview = movie.Overview;
                existing.Year = movie.Year;
                existing.Rating = movie.Rating;
                await _database.UpdateAsync(existing);
            }
        }

        // --- WATCHLIST ---
        public async Task SetWatchlistAsync(Movie movie, bool isInWatchlist)
        {
            await Init();
            await SaveMovieMetadataAsync(movie);           // garantiza fila + metadata
            var row = await GetMovieByTmdbIdAsync(movie.Id);
            row.IsWatchlist = isInWatchlist;
            await _database.UpdateAsync(row);
        }

        public async Task<bool> IsInWatchlistAsync(int tmdbId)
        {
            await Init();
            var row = await GetMovieByTmdbIdAsync(tmdbId);
            return row?.IsWatchlist ?? false;
        }

        // --- CONTINUAR VIENDO ---
        // C#
        public async Task<List<LocalMovie>> GetContinueWatchingAsync()
        {
            await Init();

            var exists = await _database.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='LocalMovie'");
            if (exists == 0)
            {
                await _database.CreateTableAsync<LocalMovie>();
            }

            // Sin filtro por IsWatched: una película ya vista que se está
            // reviendo debe volver a aparecer aquí sin perder su marca de vista.
            // Las dos columnas responden preguntas distintas: IsWatched es
            // historial ("¿la viste alguna vez?") y ProgressSeconds es estado
            // actual ("¿te quedó a medias?"). Al terminarla, ProgressSeconds
            // vuelve a 0 y sale sola de la lista.
            // Mismo criterio en MyCinemaServer (GetContinuarViendoAsync): las
            // dos apps leen la misma tabla y no pueden discrepar.
            // Ordenado por lo último reproducido: lo que acabas de ver va
            // primero. Sin este orden salían por orden de inserción en la
            // tabla, así que la película recién vista aparecía al final de la
            // fila y había que buscarla.
            return await _database.Table<LocalMovie>()
                            .Where(x => x.ProgressSeconds > 5 && x.FilePath != null)
                            .OrderByDescending(x => x.LastPlayedAt)
                            .ToListAsync();
        }

        // --- PERFILES DE USUARIO ---
        public async Task<List<UserProfile>> GetProfilesAsync()
        {
            await Init();
            return await _database.Table<UserProfile>()
                            .OrderBy(p => p.Username)
                            .ToListAsync();
        }

        public async Task<UserProfile> GetProfileByUsernameAsync(string username)
        {
            await Init();
            return await _database.Table<UserProfile>()
                            .FirstOrDefaultAsync(p => p.Username == username);
        }

        public async Task CreateProfileAsync(UserProfile profile)
        {
            await Init();
            await _database.InsertAsync(profile);
        }
    }
}   