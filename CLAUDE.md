# CLAUDE.md — Almacine

> **Nombre (dic-2026):** el proyecto se llamaba **MyCinema**; ahora es **Almacine**
> (almacén + cine). Conservan el nombre viejo A PROPÓSITO, porque cambiarlos
> dejaría datos huérfanos: `MyCinema_Final_v2.db`, `%LOCALAPPDATA%\MyCinema\`,
> `%LOCALAPPDATA%\MyCinemaServer\`, la entropía de `SesionRecordada`, la sección
> `MyCinema` de `appsettings.json` y la tarea programada `MyCinemaServer`.
> No "limpiarlos" sin una migración.

## Qué es este proyecto
App de escritorio WPF (.NET 8, MVVM) tipo Netflix personal: reproductor de video
(LibVLCSharp), biblioteca propia (SQLite via sqlite-net-pcl), catálogo TMDB,
perfiles con login (PBKDF2), watchlist, "continuar viendo" y modo Letterboxd
(rating + reseña). Las películas viven en `X:\Peliculas` (Drive clonado con rclone).

Proyecto hermano: **CineReel** (`C:\Proyectos\CineReel`, Python) genera reels de
Instagram a partir de escenas que Almacine marca. El contrato de datos vive en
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
- Sesión recordada: `ISesionRecordada`/`SesionRecordada` guarda en
  `%LOCALAPPDATA%\MyCinema\sesion.dat` (DPAPI CurrentUser + entropía) el Id del
  perfil y una huella de su hash; `App.OnStartup` entra directo al Home si es
  válida. Cambiar contraseña o tocar el botón de perfil la invalida.
- Instancia única (`Core/InstanciaUnica`): Mutex + EventWaitHandle con nombre;
  un segundo arranque avisa al primero (que trae su ventana al frente) y se cierra.
- Instalación de uso diario: `scripts\publicar.ps1` publica en
  `%LOCALAPPDATA%\MyCinema\app` y crea el acceso directo del menú Inicio
  (el que se ancla a la barra de tareas). Correrlo tras cada merge.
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

## Contrato v2 y tres pantallas (sep-2026, REQUERIMIENTOS_v2 Bloque C)
- **Banco en schema_version 2**: `watched_at` → `watchings` (todas las fechas
  desde `WatchEntry`); `source` por escena ("manual"|"auto"); metadatos de
  película `genres`/`keywords`/`original_language` (TMDB, nivel obra). El
  `title` del banco es el **título para reels**: `original_title`, o el inglés
  si el original no es alfabeto latino (霍元甲 → Fearless). Todo se resuelve en
  `MovieService.GetMovieMetadataAsync` y lo empuja `SyncMovieMetadataAsync`
  (al puntuar y al marcar como vista). Migración v1→v2 al leer (`MigrarV2`).
- **Tres preguntas, tres pantallas (C1)**: Biblioteca = `FilePath != null`
  (lo que tengo, `GetLibraryAsync`); Vistas/Diario = `IsWatched`
  (`GetWatchedAsync`, `VistasView`); Mi Lista = `IsWatchlist`. Antes
  `GetLibraryAsync` filtraba por `IsWatched` y mezclaba biblioteca con diario.
- **C3 (hecho)**: captura sin interrupción — `[O]` (MarcarOut) solo guarda el
  corte y sigue; sin pausa ni SceneMarkerDialog (ese diálogo queda solo para
  EDITAR desde el Banco). El etiquetado pasa a ser en lote.
- **C4 (hecho)**: Etiquetador por lotes (`EtiquetadorView`/`EtiquetadorViewModel`)
  — grilla con todas las escenas sin etiquetar, thumbnails vía `ThumbnailService`
  (ffmpeg + caché en `%LOCALAPPDATA%\MyCinema\thumbs`), tags con autocomplete del
  vocabulario cerrado, guardado por tarjeta. Botón "Etiquetador" en el header.
- **Pendiente Bloque C**: C6 (asistente "Crear reel", pestaña de 6 pasos que
  escribe el manifiesto en `scene_bank/manifests/`). C5 (sugerencias IA) es
  opcional: interfaz preparada, sin la llamada. Detalle en
  `C:\Proyectos\CineReel\REQUERIMIENTOS_v2.md`.

## Navegación, Agregar y ficha (dic-2026)
- **Menú con texto** en `MainWindow.xaml` (reemplaza los íconos sueltos):
  secciones de uso diario siempre visibles — Inicio · Mi biblioteca · Vistas ·
  Agregar — y las herramientas de CineReel agrupadas en el desplegable
  **"Escenas ▾"** (Banco de escenas · Etiquetar escenas). Lo nuevo del lado de
  reels (p. ej. C6 "Crear reel") va DENTRO de Escenas, no como pestaña nueva.
  La sección activa se deriva de `Navigation.CurrentView`
  (`MainViewModel.SeccionX`), no se guarda aparte.
- **Agregar** (`AgregarViewModel`/`AgregarView`) es la ÚNICA forma de vincular
  un archivo (mismo flujo que la pestaña Agregar de AlmacineServer): lista los
  videos de `movies_root` (`LocalLibraryService.EscanearAsync`, carpeta por
  carpeta con reintento y timeout), sugiere título/año del nombre
  (`Core/NombreArchivo`, espejo de `ArchivosLocales.Sugerencia` del server) y
  vincula con la película elegida en TMDB. La ficha ya no tiene botón de carpeta.
- **Ficha**: fondo = backdrop de TMDB; reparto, tráiler (YouTube, vía
  `IEnlacesExternos`) y "Si te gusta, mira también" salen de UNA llamada
  (`IMovieService.GetFichaAsync`, con caché en memoria). "Reproducir" solo se
  muestra con archivo vinculado.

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
- ✅ **Ruta de la biblioteca a config** (`8075a7d`): `LocalLibraryService` lee
  `AppConfig.MoviesRoot` (campo `movies_root` de `appsettings.local.json`).
  Es opcional; si falta se usa el default histórico y el escaneo degrada solo.
- ✅ **`IDatabaseService.cs` duplicado eliminado** (`c932511`): la copia de la
  raíz estaba fuera del csproj (nunca se compiló) y tenía la firma vieja de
  Google Drive. La única autoridad es `Almacine/Services/`.
- ✅ **Rama renombrada `master` → `main`** (11-ago-2026), remoto incluido:
  se subió `main`, se cambió la rama por defecto en GitHub y se borró
  `master` tras verificar que era ancestro de `main` (nada que perder).
  Ahora los seis repos usan `main`.

### Deudas abiertas
- Sin tests: no hay proyecto de pruebas. Candidatos naturales para empezar:
  `PasswordHasher` (hash/verify), `AppConfig.Cargar` (los tres casos de error)
  y `SceneBankService` (ya tiene constructor con ruta para tests).
- Sin CI: ningún workflow de GitHub Actions que compile en cada push.
- `PlayerView.xaml.cs` tiene 934 líneas de code-behind. Está justificado por el
  airspace del HwndHost, pero conviene extraer lo que no dependa de WPF.

## Convenciones
Código y comentarios en español (estilo existente). MVVM: lógica en ViewModels,
code-behind solo para lo que WPF obliga (player). Compilar y probar el flujo
completo (seleccionar peli → marcar escena → verificar JSON exportado) antes
de cada commit. Commits chicos y descriptivos.
