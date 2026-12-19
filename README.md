# MyCinema

Mi "Netflix personal" de escritorio: reproductor y biblioteca para las
películas que tengo, con catálogo de TMDB, perfiles, diario de lo que he
visto y una herramienta para marcar escenas mientras veo una película.

> Proyecto personal en desarrollo, hecho mientras estudio Ingeniería Civil
> Informática. Es la pieza central de un pequeño ecosistema de tres apps
> (ver más abajo).

<!-- Capturas: descomentar cuando estén en docs/capturas/
## Capturas

| Biblioteca | Ficha de película | Banco de escenas |
|------------|-------------------|------------------|
| ![Biblioteca](docs/capturas/biblioteca.png) | ![Ficha](docs/capturas/ficha.png) | ![Banco de escenas](docs/capturas/banco.png) |
-->

## Por qué lo hice

Tengo mis películas en una carpeta de Google Drive y quería verlas con una
experiencia tipo Netflix: portadas, "continuar viendo", subtítulos que se
cargan solos y un registro de lo que vi, con nota y reseña al estilo
Letterboxd. Además hago reels de cine para Instagram, y necesitaba marcar las
mejores escenas *mientras* veo la película, sin pausar ni anotar a mano.

## Qué hace

- **Biblioteca** de los archivos que tengo, con portadas y datos de **TMDB**.
- **Reproductor** integrado (VLC) que guarda el progreso, marca la película
  como vista al pasar el 90 % y carga subtítulos externos automáticamente.
- **Perfiles** con contraseña, cada uno con su lista, su progreso y su diario.
- **Tres preguntas separadas:** *Mi biblioteca* (lo que tengo), *Vistas*
  (lo que he visto, con nota y reseña) y *Mi Lista* (lo que quiero ver).
- **Ficha de película** con reparto, tráiler y recomendaciones.
- **Explorar y agregar:** buscar cualquier película en TMDB y vincularla a
  su archivo.
- **Marcador de escenas:** teclas `I` / `O` marcan inicio y fin mientras la
  película corre, sin interrumpir.
- **Etiquetador por lotes:** una grilla con miniaturas (generadas con ffmpeg)
  de todas las escenas sin etiquetar, para clasificarlas de una vez.
- **Banco de escenas** exportado en JSON con un contrato versionado, que
  consume CineReel.

## Ecosistema

```
MyCinema (curador)  ── SQLite ──▶  MyCinemaServer (streaming al celular/TV)
        │
        └── banco de escenas JSON ──▶  CineReel (genera reels de Instagram)
```

- [MyCinemaServer](https://github.com/jeandangelo/MyCinemaServer): lleva la
  misma biblioteca al navegador del celular o la TV.
- [CineReel](https://github.com/jeandangelo/CineReel): arma reels a partir de
  las escenas marcadas aquí.

Las apps se integran **solo por datos** (una base SQLite y archivos JSON con
contratos versionados), sin compartir código.

## Con qué está hecho

- **C# / .NET 8 / WPF**, con arquitectura **MVVM** e inyección de dependencias
  (`Microsoft.Extensions.DependencyInjection`).
- **LibVLCSharp** para la reproducción de video.
- **SQLite** (`sqlite-net-pcl`) como base local.
- **API de TMDB** para el catálogo y los metadatos.
- **PBKDF2** para guardar las contraseñas de los perfiles.
- **ffmpeg** para las miniaturas de las escenas.

```
MyCinema/
  Core/        configuración, navegación, utilidades base de MVVM
  Models/      entidades (películas, perfiles, escenas)
  Services/    base de datos, TMDB, biblioteca local, banco de escenas (por interfaz)
  ViewModels/  la lógica de cada pantalla
  Views/       XAML (el reproductor usa code-behind por cómo WPF aloja VLC)
```

## Lo que aprendí

- Organizar una app de escritorio con **MVVM** y servicios detrás de interfaces.
- Trabajar con una librería nativa (VLC) sin congelar la interfaz: los eventos
  del reproductor llegan desde hilos nativos y hay que devolverlos al hilo de UI
  con cuidado.
- **Diseñar un contrato de datos** entre dos programas en lenguajes distintos
  (C# y Python) y versionarlo sin romper al otro.
- **Seguridad básica**: sacar una API key del código, entender que borrarla no
  la borra del historial de git y **rotarla**.

## Correrlo localmente

Requisitos: Windows, .NET 8 SDK y una API key de TMDB (gratuita).

1. Copia `MyCinema/appsettings.example.json` a `MyCinema/appsettings.local.json`
   y pon tu key de TMDB (y, si quieres, la carpeta de tus películas en
   `movies_root`). Ese archivo está en `.gitignore`.
2. `dotnet run --project MyCinema`
