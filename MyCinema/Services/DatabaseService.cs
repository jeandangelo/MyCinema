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

        private async Task Init()
        {
            if (_database != null) return;

            var databasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyCinema_Final_v2.db");

            _database = new SQLiteAsyncConnection(databasePath);
            await _database.CreateTableAsync<LocalMovie>();
            await _database.CreateTableAsync<WatchEntry>();
            await _database.CreateTableAsync<SceneMarker>();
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
                await _database.UpdateAsync(movie);
            }
        }

        // --- MODO LETTERBOXD ---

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

        public async Task MarkAsWatchedAsync(int tmdbId)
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
                WatchedAt = DateTime.Now
            });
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

        public async Task<List<LocalMovie>> GetLibraryAsync()
        {
            await Init();
            return await _database.Table<LocalMovie>()
                            .Where(m => m.IsWatched || m.FilePath != null)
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
    }
}