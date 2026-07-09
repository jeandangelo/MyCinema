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
  y marca como vista al cerrar (umbral 90%; al final natural usa `_lastTimeMs`
  porque VLC reporta Time=-1 en Ended). Hotkeys: `I`/`O` marcan escena,
  `S` cicla subtítulos. Subtítulos externos (.srt/.ass/.ssa/.sub/.vtt junto
  al archivo) se autodetectan en el calentamiento y se cargan vía AddSlave.
  REGLAS duras del player: los handlers de VLC usan BeginInvoke (nunca
  bloquear hilos nativos) y verifican `_isCerrando`; el dispose va en hilo
  de fondo tras desuscribir eventos; `Mouse.OverrideCursor` y el
  auto-ocultado SOLO se tocan desde `CambiarEstadoCursor`.
- Crashes no manejados quedan en `%LOCALAPPDATA%\MyCinema\logs\crash.log`
  (Dispatcher/AppDomain/Tasks; los crashes nativos de libvlc no pasan por ahí).

## Integración con CineReel (Fase 2 — COMPLETADA jul-2026)
- `SceneBankService` (ISceneBankService): CRUD completo del banco según
  SCHEMA.md — AddScene devuelve el id, GetMovieScenes/GetAllMoviesWithScenes,
  UpdateScene (solo enriquecimiento; jamás in/out ni ids), DeleteScene (sin
  renumerar; sin escenas se borra el JSON). Escritura atómica + reintentos,
  movies.json y tags.json se regeneran tras cada escritura. Constructor con
  ruta para tests.
- El corte está desacoplado del etiquetado: [O] guarda al instante con tags
  vacíos; el diálogo es enriquecimiento opcional (modo edición precargado).
- Panel de Escenas: sección en MovieDetail + vista global "Banco de escenas"
  (filtro por tag y bandeja "sin etiquetar").
- tags.json es v2 (grupos funcion/contenido/estetica); migración automática
  desde v1 al leer. Ver SCHEMA.md en el repo CineReel (fuente de verdad).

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
