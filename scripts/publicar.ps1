# =============================================================================
# publicar.ps1 — Compila MyCinema en Release y deja la versión ACTUAL donde
# apunta el acceso directo.
#
# Por qué existe: el acceso directo de la barra de tareas abría un .exe viejo
# (bin\...) que nadie volvía a compilar, así que los arreglos nuevos nunca
# llegaban a la app "de todos los días". Ahora hay UNA carpeta de instalación
# (%LOCALAPPDATA%\MyCinema\app) y este script es la única forma de actualizarla.
#
#   cerrar MyCinema  ->  publicar  ->  acceso directo en el menú Inicio
#
# Uso (desde la raíz del repo):   .\scripts\publicar.ps1
# =============================================================================

$ErrorActionPreference = 'Stop'

$raiz     = Split-Path $PSScriptRoot -Parent
$proyecto = Join-Path $raiz 'MyCinema\MyCinema.csproj'
$destino  = Join-Path $env:LOCALAPPDATA 'MyCinema\app'
$exe      = Join-Path $destino 'MyCinema.exe'

# La config local (API key, ruta de películas) viaja junto al exe; sin ella
# la app nueva arrancaría pidiendo configuración.
if (-not (Test-Path (Join-Path $raiz 'MyCinema\appsettings.local.json'))) {
    throw "Falta MyCinema\appsettings.local.json (ver appsettings.example.json)."
}

# 1) Si MyCinema está abierta, tiene tomado el .exe y el publish fallaría.
Write-Host "1/3  Cerrando MyCinema si está abierta..." -ForegroundColor Cyan
$abierta = Get-Process -Name 'MyCinema' -ErrorAction SilentlyContinue
if ($abierta) {
    $abierta | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 3
    Get-Process -Name 'MyCinema' -ErrorAction SilentlyContinue | Stop-Process -Force
}

# 2) Publicar en la carpeta de instalación.
Write-Host "2/3  Publicando en $destino ..." -ForegroundColor Cyan
dotnet publish $proyecto -c Release -o $destino --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló con código $LASTEXITCODE" }

# El 13-dic-2026 la carpeta quedó con MyCinema.dll pero SIN MyCinema.exe y el
# acceso directo no abría nada. Se comprueba aquí para no dejarlo roto en
# silencio (si lo borra el antivirus, este mensaje lo hace visible).
if (-not (Test-Path $exe)) {
    throw "La publicación terminó pero falta $exe. Revisa si el antivirus lo bloqueó (Seguridad de Windows → Historial de protección)."
}

# 3) Acceso directo en el menú Inicio, apuntando SIEMPRE a esa carpeta.
Write-Host "3/3  Creando accesos directos (menú Inicio y escritorio)..." -ForegroundColor Cyan
# También en el escritorio. OJO: nunca mover/copiar MyCinema.exe fuera de
# esa carpeta: es solo un lanzador y sin sus .dll al lado no abre (pasó el
# 13-dic-2026, y Windows hizo que el acceso del menú Inicio lo siguiera).
$shell = New-Object -ComObject WScript.Shell
foreach ($carpeta in @([Environment]::GetFolderPath('Programs'),
                       [Environment]::GetFolderPath('Desktop'))) {
    $acceso = $shell.CreateShortcut((Join-Path $carpeta 'MyCinema.lnk'))
    $acceso.TargetPath       = $exe
    $acceso.WorkingDirectory = $destino
    $acceso.IconLocation     = "$exe,0"
    $acceso.Save()
}

Write-Host ""
Write-Host "OK: MyCinema actualizada en $destino" -ForegroundColor Green
Write-Host "Primera vez: desancla el ícono viejo de la barra de tareas, abre"
Write-Host "'MyCinema' desde el menú Inicio y ancla ESE. Después basta con"
Write-Host "volver a correr este script para actualizar."
