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
        Task AddSceneAsync(SceneDraft draft);
    }
}
