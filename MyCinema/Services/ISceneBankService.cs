using MyCinema.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface ISceneBankService
    {
        // Ruta raíz del banco (configurable en %LOCALAPPDATA%\MyCinema\settings.json).
        string SceneBankPath { get; }

        // Vocabulario canónico aplanado (todos los tags válidos, sin grupo).
        Task<List<string>> GetCanonicalTagsAsync();

        // Vocabulario agrupado (tags.json v2: funcion / contenido / estetica),
        // para mostrar el selector en secciones.
        Task<Dictionary<string, List<string>>> GetTagGroupsAsync();

        // Agrega una escena al JSON de la película (escritura atómica),
        // actualiza tags.json con tags nuevos y regenera movies.json.
        // Devuelve el id asignado ("<tmdb>-NN") para poder enriquecerla después.
        Task<string> AddSceneAsync(SceneDraft draft);

        // Escenas de una película (null si la película no tiene JSON en el banco).
        Task<SceneBankFile> GetMovieScenesAsync(int tmdbId);

        // Todas las películas con escenas, para la vista global del banco.
        // Recorre scenes/ directamente (movies.json es solo un índice derivado).
        Task<List<SceneBankFile>> GetAllMoviesWithScenesAsync();

        // Actualiza SOLO los campos de enriquecimiento de una escena (tags,
        // mood, intensidad, nota, intro_candidate, look_override). No toca
        // in/out ni renumera ids.
        Task UpdateSceneAsync(int tmdbId, string sceneId, SceneEdit cambios);

        // Ajusta el in/out de una escena existente (vía explícita y separada
        // del enriquecimiento; el id nunca cambia). Falla si out <= in.
        Task UpdateSceneTimingAsync(int tmdbId, string sceneId, TimeSpan tsIn, TimeSpan tsOut);

        // Empuja rating y fecha de visualización desde la BD (su autoridad)
        // hacia el JSON de la película. Necesario porque las escenas se marcan
        // MIENTRAS se ve la película: en ese momento todavía no hay nota ni
        // fecha, y sin este empuje el banco se quedaba con el snapshot vacío.
        // Devuelve false si la película aún no tiene escenas o si nada cambió.
        Task<bool> SyncMovieMetadataAsync(int tmdbId, double? rating, IEnumerable<DateTime> watchings);

        // Elimina una escena sin renumerar el resto. Si la película queda sin
        // escenas, se elimina su JSON (movies.json se regenera sin ella).
        Task DeleteSceneAsync(int tmdbId, string sceneId);
    }
}
