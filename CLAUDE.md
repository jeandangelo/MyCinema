# CLAUDE.md — MyCinema

## Qué es este proyecto
App de escritorio WPF (.NET 8, MVVM) tipo Netflix personal: reproductor de video
(LibVLCSharp), biblioteca propia (SQLite via sqlite-net-pcl), catálogo TMDB,
perfiles con login (PBKDF2), watchlist, "continuar viendo" y modo Letterboxd
(rating + reseña). Las películas viven en `X:\Peliculas` (Drive clonado con rclone).

Proyecto hermano: **CineReel** (`C:\Proyectos\CineReel`, Python) genera reels de
Instagram a partir de escenas que MyCinema marca. El contrato de datos vive en
`C:\Proyectos\CineReel\SCHEMA.md` — **leerlo antes de tocar cualquier cosa de
escenas/export**. Cambios de esquema suben `schema_version` en ambos repos.

## Arquitectura actual
- MVVM manual: `Core/ObservableObject`, `ViewModels/RelayCommand`,
  `Core/NavigationService` (factory por DI) — DI con Microsoft.Extensions.DependencyInjection en `App.xaml.cs`.
- Servicios por interfaz: `IDatabaseService`, `IMovieService` (TMDB),
  `ILocalLibraryService`, `IFileDialogService`, `IDialogService`, `ISessionService`.
- Player: `PlayerView.xaml(.cs)` maneja LibVLC directamente (code-behind por
  el "airspace" del HwndHost; los controles van en un Popup). Guarda progreso
  y marca como vista al cerrar (umbral 90%).
- **Ya existe** `Models/SceneMarker` (TmdbId, TimestampSeconds, Label, Tag) y
  `AddSceneMarkerAsync`/`GetSceneMarkersAsync` en `DatabaseService`. Son la
  base del marcador de escenas; hay que evolucionarlos (ver Roadmap).

## Roadmap de integración con CineReel (Fase 2)
1. **Evolucionar SceneMarker → Scene**: agregar InSeconds/OutSeconds (in/out),
   Tags (lista), Mood, Intensity (1-5), Note, IntroCandidate, LookOverride.
   Migración SQLite: tabla nueva `Scene` o columnas nuevas (sqlite-net-pcl
   agrega columnas automáticamente con CreateTableAsync).
2. **Hotkeys en PlayerView**: `I` = marcar in, `O` = marcar out (usar
   `_mediaPlayer.Time`), al completar el par abrir un diálogo ligero
   (tags con autocomplete desde tags.json, mood, intensidad, nota,
   checkbox intro). Guardar vía IDatabaseService.
3. **SceneBankExporter (nuevo servicio)**: escribe/actualiza
   `scene_bank/scenes/<tmdb_id>.json` y regenera `movies.json` según SCHEMA.md.
   Escritura atómica (escribir `.tmp` + rename). Ruta del scene_bank en
   configuración, no hardcodeada. Exportar al guardar escena y al marcar vista.
4. **Panel "Escenas" en MovieDetailView**: lista de escenas de la película con
   botón que abre el player en ese timestamp (reutilizar StartAtSeconds).
5. `watched_at`: al marcar como vista, persistir la fecha (ya existe WatchEntry)
   y exportarla en el JSON.

## Deudas conocidas
- 🚨 **API key de TMDB hardcodeada en `Services/MovieService.cs`** y presente en
  el historial de Git. Antes de cualquier push a remoto: moverla a
  `appsettings.local.json` (ya está en .gitignore) o variable de entorno.
  El repo debe permanecer PRIVADO.
- `LocalLibraryService.RootFolder` hardcodeado (`X:\Peliculas`) → mover a config.
- Duplicación: `IDatabaseService.cs` existe en la raíz Y en `Services/`
  (el de la raíz está desactualizado; consolidar en `Services/`).
- Rama Git es `master` (los otros repos usan `main`).

## Convenciones
Código y comentarios en español (estilo existente). MVVM: lógica en ViewModels,
code-behind solo para lo que WPF obliga (player). Compilar y probar el flujo
completo (seleccionar peli → marcar escena → verificar JSON exportado) antes
de cada commit. Commits chicos y descriptivos.
