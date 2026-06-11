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
        }

        // --- NUEVO MÉTODO PARA VINCULACIÓN PROFESIONAL ---
        public async Task UpdateMovieLinkAsync(int tmdbId, string driveFileId, string videoUrl)
        {
            await Init();
            var movie = await GetMovieByTmdbIdAsync(tmdbId);
            if (movie != null)
            {
                movie.FilePath = driveFileId; // Usamos FilePath para guardar el ID de Drive
                // Si tu modelo tiene VideoUrl, asígnalo aquí también
                await _database.UpdateAsync(movie);
            }
            else
            {
                // Si no existe en la DB local, la creamos con el vínculo
                await _database.InsertAsync(new LocalMovie
                {
                    TmdbId = tmdbId,
                    FilePath = driveFileId,
                    IsWatched = false
                });
            }
        }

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