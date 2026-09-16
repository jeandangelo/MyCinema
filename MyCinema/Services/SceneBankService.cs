using MyCinema.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    // Escribe el banco de escenas según SCHEMA.md (contrato con CineReel).
    // Reglas clave: escritura atómica (*.tmp + rename), timestamps con
    // milisegundos, tags kebab-case sin acentos, ids estables "<tmdb>-NN".
    public class SceneBankService : ISceneBankService
    {
        // LOCAL a propósito (decisión jul-2026): escribir sobre la unidad
        // rclone mientras VLC streamea de ella provocaba IOException del
        // dispositivo. El banco son JSONs chicos; el respaldo a Drive es
        // un rclone copy aparte, nunca escritura directa.
        private const string RutaPorDefecto = @"C:\CineReel\scene_bank";

        private static readonly JsonSerializerOptions _json = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public string SceneBankPath { get; }

        // TMDB para enriquecer metadatos (A5); null en el arnés de tests.
        private readonly IMovieService _movies;

        // Constructor que usa la DI (IMovieService registrado).
        public SceneBankService(IMovieService movies = null) : this(null, movies) { }

        // Testabilidad: permite apuntar a un banco alternativo (arnés de
        // verificación). Con null usa la ruta configurada en settings.json.
        public SceneBankService(string rutaBanco, IMovieService movies = null)
        {
            SceneBankPath = string.IsNullOrWhiteSpace(rutaBanco)
                ? CargarRutaConfigurada()
                : rutaBanco;
            _movies = movies;
        }

        // Migración v1 -> v2 al leer un archivo del banco: watched_at (string)
        // pasa a watchings; se asegura source por escena. No escribe: solo
        // deja `data` listo para reescribir en v2.
        private static void MigrarV2(SceneBankFile data)
        {
            if (data == null) return;
            if (data.Watchings == null) data.Watchings = new();
            if (!string.IsNullOrWhiteSpace(data.WatchedAtLegacy)
                && data.Watchings.Count == 0)
                data.Watchings.Add(data.WatchedAtLegacy);
            data.WatchedAtLegacy = null;   // no se vuelve a escribir
            foreach (var s in data.Scenes ?? new())
                if (string.IsNullOrWhiteSpace(s.Source)) s.Source = "manual";
        }

        // Fechas a "yyyy-MM-dd", sin duplicados el mismo día, ascendente.
        private static List<string> NormalizarFechas(IEnumerable<DateTime> fechas)
        {
            var set = new SortedSet<string>();
            foreach (var d in fechas) set.Add(d.ToString("yyyy-MM-dd"));
            return new List<string>(set);
        }

        // settings.json de la app: { "scene_bank": "X:\\CineReel\\scene_bank" }.
        // Si no existe, se crea con el default para que sea editable a mano.
        private static string CargarRutaConfigurada()
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyCinema");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, "settings.json");

                if (File.Exists(file))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    if (doc.RootElement.TryGetProperty("scene_bank", out var p)
                        && !string.IsNullOrWhiteSpace(p.GetString()))
                        return p.GetString();
                }
                else
                {
                    File.WriteAllText(file, JsonSerializer.Serialize(
                        new Dictionary<string, string> { ["scene_bank"] = RutaPorDefecto }, _json));
                }
            }
            catch { /* config corrupta: seguimos con el default */ }
            return RutaPorDefecto;
        }

        public async Task<List<string>> GetCanonicalTagsAsync()
        {
            var tagsFile = await LeerTagsAsync();
            return tagsFile.Groups.SelectMany(g => g.Value).Distinct().ToList();
        }

        public async Task<Dictionary<string, List<string>>> GetTagGroupsAsync()
        {
            var tagsFile = await LeerTagsAsync();
            return tagsFile.Groups;
        }

        public async Task<string> AddSceneAsync(SceneDraft draft)
        {
            var scenesDir = Path.Combine(SceneBankPath, "scenes");
            Directory.CreateDirectory(scenesDir);

            var path = Path.Combine(scenesDir, $"{draft.TmdbId}.json");
            var data = File.Exists(path)
                ? JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path))
                : new SceneBankFile();
            MigrarV2(data);

            // La metadata de la película siempre se refresca (el rating puede
            // haber cambiado desde la última escena marcada).
            data.SchemaVersion = 2;
            data.TmdbId = draft.TmdbId;
            // El título del banco es el título para reels; solo se pisa con uno
            // no vacío (SyncMovieMetadataAsync lo resuelve al original/inglés).
            if (!string.IsNullOrWhiteSpace(draft.Title)) data.Title = draft.Title;
            data.Director = draft.Director ?? "";
            data.Year = draft.Year;
            data.File = (draft.FilePath ?? "").Replace('\\', '/');
            // El rating SOLO se pisa con un valor real: lo habitual es marcar
            // escenas antes de puntuar, y ese 0 borraba el rating ya guardado.
            // La sincronización en firme la hace SyncMovieMetadataAsync.
            if (draft.Rating > 0) data.Rating = draft.Rating;
            if (draft.Watchings != null && draft.Watchings.Count > 0)
                data.Watchings = NormalizarFechas(draft.Watchings);

            string idAsignado = SiguienteId(data);
            data.Scenes.Add(new SceneBankScene
            {
                Id = idAsignado,
                In = FormatearTs(draft.In),
                Out = FormatearTs(draft.Out),
                Tags = NormalizarTags(draft.Tags),
                Mood = string.IsNullOrWhiteSpace(draft.Mood) ? null : draft.Mood.Trim().ToLowerInvariant(),
                Intensity = Math.Clamp(draft.Intensity, 1, 5),
                Note = string.IsNullOrWhiteSpace(draft.Note) ? null : draft.Note.Trim(),
                IntroCandidate = draft.IntroCandidate,
                Source = "manual",   // A2: la marca Jean a mano ([I]/[O])
                LookOverride = null,
                AudioPeak = false,
            });

            // La escena es lo crítico: con reintentos. Tags e índice son
            // derivados regenerables: best-effort, nunca abortan un guardado
            // que ya está en disco.
            await ReintentarAsync(() =>
                EscribirAtomicoAsync(path, JsonSerializer.Serialize(data, _json)));

            try { await ActualizarTagsAsync(data.Scenes.SelectMany(s => s.Tags)); }
            catch { /* se regenera en el próximo guardado */ }
            try { await RegenerarIndiceAsync(scenesDir); }
            catch { /* ídem */ }

            return idAsignado;
        }

        public async Task<SceneBankFile> GetMovieScenesAsync(int tmdbId)
        {
            var path = RutaEscenas(tmdbId);
            if (!File.Exists(path)) return null;
            var m = JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path));
            MigrarV2(m);   // v1 en disco -> watchings/source en memoria
            return m;
        }

        public async Task<List<SceneBankFile>> GetAllMoviesWithScenesAsync()
        {
            var resultado = new List<SceneBankFile>();
            var scenesDir = Path.Combine(SceneBankPath, "scenes");
            if (!Directory.Exists(scenesDir)) return resultado;

            foreach (var f in Directory.EnumerateFiles(scenesDir, "*.json").OrderBy(f => f))
            {
                try
                {
                    var m = JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(f));
                    if (m != null && m.Scenes.Count > 0) { MigrarV2(m); resultado.Add(m); }
                }
                catch { /* archivo corrupto: no rompe la vista global */ }
            }
            return resultado;
        }

        // Empuja al banco lo que es autoridad de la BD (rating y fechas de
        // visualización) y, si faltan, los metadatos de TMDB (A5) + el título
        // para reels. Las escenas se marcan mientras se ve la película, cuando
        // todavía no hay nota ni fecha; sin este empuje el banco se quedaba con
        // el snapshot vacío. `watchings` viene de WatchEntry (todas las fechas).
        // Devuelve false si la película aún no tiene escenas o si nada cambió.
        public async Task<bool> SyncMovieMetadataAsync(
            int tmdbId, double? rating, IEnumerable<DateTime> watchings)
        {
            var path = RutaEscenas(tmdbId);
            if (!File.Exists(path)) return false;   // sin escenas no hay nada que sincronizar

            SceneBankFile data;
            try
            {
                data = JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path));
            }
            catch { return false; }                 // JSON corrupto: no empeoramos nada
            if (data == null) return false;
            MigrarV2(data);

            bool cambio = false;
            if (rating.HasValue && Math.Abs(data.Rating - rating.Value) > 0.001)
            {
                data.Rating = rating.Value;
                cambio = true;
            }
            if (watchings != null)
            {
                var fechas = NormalizarFechas(watchings);
                if (fechas.Count > 0 && !fechas.SequenceEqual(data.Watchings))
                {
                    data.Watchings = fechas;
                    cambio = true;
                }
            }

            // Metadatos de TMDB solo si faltan (evita una llamada por cada clic
            // de rating): géneros/keywords/idioma + título para reels (original,
            // o inglés si el original no es alfabeto latino).
            if (_movies != null && (data.Genres == null || data.Genres.Count == 0))
            {
                var meta = await _movies.GetMovieMetadataAsync(tmdbId);
                if (meta != null)
                {
                    data.Genres = meta.Genres;
                    data.Keywords = meta.Keywords;
                    data.OriginalLanguage = meta.OriginalLanguage;
                    if (!string.IsNullOrWhiteSpace(meta.ReelTitle)) data.Title = meta.ReelTitle;
                    cambio = true;
                }
            }

            if (!cambio) return false;

            data.SchemaVersion = 2;
            await ReintentarAsync(() =>
                EscribirAtomicoAsync(path, JsonSerializer.Serialize(data, _json)));
            try { await RegenerarIndiceAsync(Path.Combine(SceneBankPath, "scenes")); }
            catch { /* índice derivado: se regenera en la próxima escritura */ }
            return true;
        }

        public async Task UpdateSceneAsync(int tmdbId, string sceneId, SceneEdit cambios)
        {
            var path = RutaEscenas(tmdbId);
            var data = File.Exists(path)
                ? JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path))
                : null;

            var escena = data?.Scenes.FirstOrDefault(s => s.Id == sceneId)
                ?? throw new InvalidOperationException($"No existe la escena {sceneId} en el banco.");
            MigrarV2(data);
            data.SchemaVersion = 2;

            // Solo campos de enriquecimiento; in/out e id son intocables.
            escena.Tags = NormalizarTags(cambios.Tags);
            escena.Mood = string.IsNullOrWhiteSpace(cambios.Mood) ? null : cambios.Mood.Trim().ToLowerInvariant();
            escena.Intensity = Math.Clamp(cambios.Intensity, 1, 5);
            escena.Note = string.IsNullOrWhiteSpace(cambios.Note) ? null : cambios.Note.Trim();
            escena.IntroCandidate = cambios.IntroCandidate;
            escena.LookOverride = string.IsNullOrWhiteSpace(cambios.LookOverride) ? null : cambios.LookOverride;

            await ReintentarAsync(() =>
                EscribirAtomicoAsync(path, JsonSerializer.Serialize(data, _json)));

            try { await ActualizarTagsAsync(data.Scenes.SelectMany(s => s.Tags)); }
            catch { /* derivado regenerable */ }
            try { await RegenerarIndiceAsync(Path.Combine(SceneBankPath, "scenes")); }
            catch { /* ídem */ }
        }

        public async Task UpdateSceneTimingAsync(int tmdbId, string sceneId,
                                                 TimeSpan tsIn, TimeSpan tsOut)
        {
            if (tsOut <= tsIn)
                throw new ArgumentException("El fin del corte debe ser posterior al inicio.");

            var path = RutaEscenas(tmdbId);
            var data = File.Exists(path)
                ? JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path))
                : null;

            var escena = data?.Scenes.FirstOrDefault(s => s.Id == sceneId)
                ?? throw new InvalidOperationException($"No existe la escena {sceneId} en el banco.");
            MigrarV2(data);
            data.SchemaVersion = 2;

            escena.In = FormatearTs(tsIn);
            escena.Out = FormatearTs(tsOut);

            await ReintentarAsync(() =>
                EscribirAtomicoAsync(path, JsonSerializer.Serialize(data, _json)));
        }

        public async Task DeleteSceneAsync(int tmdbId, string sceneId)
        {
            var path = RutaEscenas(tmdbId);
            var data = File.Exists(path)
                ? JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(path))
                : null;
            if (data == null) return;

            int eliminadas = data.Scenes.RemoveAll(s => s.Id == sceneId);
            if (eliminadas == 0) return;

            if (data.Scenes.Count == 0)
            {
                // Sin escenas la película no aporta nada al banco: se elimina el
                // JSON y el índice se regenera sin ella. (El correlativo de ids
                // se calcula del máximo existente, así que conservar una lista
                // vacía tampoco evitaría que un futuro corte arranque en -01.)
                await ReintentarAsync(() => { File.Delete(path); return Task.CompletedTask; });
            }
            else
            {
                // El resto NO se renumera: los ids son estables.
                await ReintentarAsync(() =>
                    EscribirAtomicoAsync(path, JsonSerializer.Serialize(data, _json)));
            }

            try { await RegenerarIndiceAsync(Path.Combine(SceneBankPath, "scenes")); }
            catch { /* derivado regenerable */ }
        }

        private string RutaEscenas(int tmdbId) =>
            Path.Combine(SceneBankPath, "scenes", $"{tmdbId}.json");

        // Reintentos con espera creciente para errores transitorios de E/S.
        private static async Task ReintentarAsync(Func<Task> operacion, int intentos = 3)
        {
            for (int i = 1; ; i++)
            {
                try { await operacion(); return; }
                catch (IOException) when (i < intentos)
                {
                    await Task.Delay(400 * i);
                }
            }
        }

        // Ids estables: max correlativo existente + 1 (no se renumera al borrar).
        private static string SiguienteId(SceneBankFile data)
        {
            int max = 0;
            foreach (var s in data.Scenes)
            {
                var partes = (s.Id ?? "").Split('-');
                if (partes.Length == 2 && int.TryParse(partes[1], out int n) && n > max)
                    max = n;
            }
            return $"{data.TmdbId}-{max + 1:00}";
        }

        private static string FormatearTs(TimeSpan t) =>
            $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";

        private static List<string> NormalizarTags(IEnumerable<string> tags) =>
            (tags ?? Enumerable.Empty<string>())
                .Select(NormalizarTag).Where(t => t.Length > 0).Distinct().ToList();

        // "Plano Secuencia" -> "plano-secuencia" (minúsculas, sin acentos, kebab).
        private static string NormalizarTag(string tag)
        {
            var limpio = (tag ?? "").Trim().ToLowerInvariant().Replace(' ', '-');
            var sinAcentos = new StringBuilder();
            foreach (var c in limpio.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sinAcentos.Append(c);
            return new string(sinAcentos.ToString()
                .Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        }

        // ── Vocabulario de tags (tags.json, schema_version 2) ────────────────

        // Grupos canónicos del contrato. "terror" NO está: es género de
        // película, no tag de escena (lo cubrirá `cinereel enrich`, Fase 2.5).
        private static readonly Dictionary<string, string[]> GruposCanonicos = new()
        {
            ["funcion"] = new[] { "apertura", "final", "monologo", "plano-secuencia" },
            ["contenido"] = new[] { "violenta", "romance", "iconica" },
            ["estetica"] = new[] { "estetica", "nostalgico", "inspirador", "halloween" },
        };

        // Grupo por defecto para tags nuevos creados por el usuario.
        private const string GrupoPorDefecto = "contenido";

        private static TagsFile VocabularioPorDefecto() => new()
        {
            Groups = GruposCanonicos.ToDictionary(g => g.Key, g => g.Value.ToList()),
        };

        // Migración v1 → v2: los tags conocidos van a su grupo, los
        // desconocidos a "contenido" y "terror" se elimina del vocabulario.
        private static TagsFile MigrarTagsV1(IEnumerable<string> tagsPlanos)
        {
            var migrado = new TagsFile
            {
                Groups = GruposCanonicos.Keys.ToDictionary(k => k, _ => new List<string>()),
            };
            foreach (var tag in tagsPlanos.Distinct())
            {
                if (tag == "terror") continue;
                var grupo = GruposCanonicos.FirstOrDefault(g => g.Value.Contains(tag)).Key
                            ?? GrupoPorDefecto;
                migrado.Groups[grupo].Add(tag);
            }
            return migrado;
        }

        private async Task<TagsFile> LeerTagsAsync()
        {
            var path = Path.Combine(SceneBankPath, "tags.json");
            if (File.Exists(path))
            {
                try
                {
                    var file = JsonSerializer.Deserialize<TagsFile>(await File.ReadAllTextAsync(path));
                    if (file?.Groups is { Count: > 0 } && file.SchemaVersion >= 2)
                        return file;

                    if (file?.TagsV1 is { Count: > 0 })
                    {
                        // v1 (lista plana): se migra y se persiste UNA vez.
                        var migrado = MigrarTagsV1(file.TagsV1);
                        await EscribirAtomicoAsync(path, JsonSerializer.Serialize(migrado, _json));
                        return migrado;
                    }
                }
                catch { /* corrupto: cae al vocabulario por defecto */ }
            }
            return VocabularioPorDefecto();
        }

        private async Task ActualizarTagsAsync(IEnumerable<string> tagsUsados)
        {
            var tagsFile = await LeerTagsAsync();
            var existentes = tagsFile.Groups.SelectMany(g => g.Value).ToHashSet();
            var nuevos = tagsUsados.Where(t => !existentes.Contains(t)).Distinct().ToList();
            if (nuevos.Count == 0 && File.Exists(Path.Combine(SceneBankPath, "tags.json"))) return;

            // Tags nuevos escritos a mano: siempre al grupo por defecto.
            if (!tagsFile.Groups.TryGetValue(GrupoPorDefecto, out var contenido))
                tagsFile.Groups[GrupoPorDefecto] = contenido = new List<string>();
            contenido.AddRange(nuevos);

            await EscribirAtomicoAsync(Path.Combine(SceneBankPath, "tags.json"),
                                       JsonSerializer.Serialize(tagsFile, _json));
        }

        private async Task RegenerarIndiceAsync(string scenesDir)
        {
            var index = new MoviesIndexFile();
            foreach (var f in Directory.EnumerateFiles(scenesDir, "*.json").OrderBy(f => f))
            {
                try
                {
                    var m = JsonSerializer.Deserialize<SceneBankFile>(await File.ReadAllTextAsync(f));
                    if (m == null) continue;
                    MigrarV2(m);   // v1 en disco -> watchings en el índice
                    index.Movies.Add(new MoviesIndexEntry
                    {
                        TmdbId = m.TmdbId,
                        Title = m.Title,
                        Year = m.Year,
                        Director = m.Director,
                        Rating = m.Rating,
                        Genres = m.Genres,
                        Keywords = m.Keywords,
                        OriginalLanguage = m.OriginalLanguage,
                        Watchings = m.Watchings,
                        SceneCount = m.Scenes.Count,
                        File = m.File,
                    });
                }
                catch { /* archivo a medias o corrupto: no rompe el índice */ }
            }
            await EscribirAtomicoAsync(Path.Combine(SceneBankPath, "movies.json"),
                                       JsonSerializer.Serialize(index, _json));
        }

        // SCHEMA.md: escribir a *.json.tmp y renombrar, para que CineReel
        // nunca lea un archivo a medias.
        private static async Task EscribirAtomicoAsync(string path, string contenido)
        {
            var tmp = path + ".tmp";
            await File.WriteAllTextAsync(tmp, contenido);
            File.Move(tmp, path, overwrite: true);
        }
    }
}
