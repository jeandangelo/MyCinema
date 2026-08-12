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
- ✅ **API key de TMDB fuera del código** (commit `e138504`): vive en
  `appsettings.local.json` (ignorado por git), la lee `Core/AppConfig` y
  `App.OnStartup` valida que exista antes de levantar la UI.
- ✅ **Key vieja ROTADA el 11-ago-2026.** Seguía en el historial (commits
  `3c52e06` y `ee83c0f`) y ese historial ya estaba en `origin`; borrarla del
  código no la borra del historial, así que se regeneró en themoviedb.org
  (Settings → API → *regenerate key*, cuenta `jeandangelon@gmail.com`).
  La expuesta ahora devuelve 401: el texto que quedó en los commits es
  inútil. Rotar se prefirió a reescribir el historial — invalida la clave
  sin romper los 24 hashes de commit.
  Verificado: la key nueva funciona, no aparece en ningún archivo rastreado
  ni en el historial, y `appsettings.local.json` sigue ignorado.
  **El repo ya puede hacerse público.**
  ⚠️ Al verificar que una clave murió, no repitas una URL ya consultada:
  la CDN de TMDB cachea la respuesta y devuelve 200 sin validar la key.
- `LocalLibraryService.RootFolder` hardcodeado (`X:\Peliculas`) → mover a config.
- Duplicación: `IDatabaseService.cs` existe en la raíz Y en `Services/`
  (el de la raíz está desactualizado; consolidar en `Services/`).
- Rama Git es `master` (los otros repos usan `main`).

## Convenciones
Código y comentarios en español (estilo existente). MVVM: lógica en ViewModels,
code-behind solo para lo que WPF obliga (player). Compilar y probar el flujo
completo (seleccionar peli → marcar escena → verificar JSON exportado) antes
de cada commit. Commits chicos y descriptivos.
