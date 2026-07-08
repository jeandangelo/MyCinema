using MyCinema.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public interface ISceneBankService
    {
        // Ruta raíz del banco (configurable en %LOCALAPPDATA%\MyCinema\settings.json).
        string SceneBankPath { get; }

        // Vocabulario canónico de tags para autocompletar (tags.json).
        Task<List<string>> GetCanonicalTagsAsync();

        // Agrega una escena al JSON de la película (escritura atómica),
        // actualiza tags.json con tags nuevos y regenera movies.json.
        // Devuelve el id asignado ("<tmdb>-NN") para poder enriquecerla después.
        Task<string> AddSceneAsync(SceneDraft draft);

        // Escenas de una película (null si la película no tiene JSON en el banco).
        Task<SceneBankFile> GetMovieScenesAsync(int tmdbId);

        // Todas las películas con escenas, para la vista global del banco.
        // Recorre scenes/ directamente (movies.json es solo un índice derivado).
        Task<List<SceneBankFile>> GetAllMoviesWithScenesAsync();

        // Actualiza SOLO los campos editables de una escena (tags, mood,
        // intensidad, nota, intro_candidate, look_override). Nunca toca
        // in/out ni renumera ids.
        Task UpdateSceneAsync(int tmdbId, string sceneId, SceneEdit cambios);

        // Elimina una escena sin renumerar el resto. Si la película queda sin
        // escenas, se elimina su JSON (movies.json se regenera sin ella).
        Task DeleteSceneAsync(int tmdbId, string sceneId);
    }
}
