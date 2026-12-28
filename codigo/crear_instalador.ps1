# Genera Instalar_TraceBIM.exe: pasa las pruebas, compila el complemento para Revit 2023, 2024, 2025, 2026 y 2027,
# lo empaqueta y crea el instalador. No instala nada en este equipo.
# Uso: doble clic en CREAR_INSTALADOR.cmd, o:
#      powershell -ExecutionPolicy Bypass -File crear_instalador.ps1 [-SinPruebas] [-Salida <carpeta>]
# Por defecto el .exe se deja en la carpeta que contiene la del código.
# El instalador nunca lleva contenido de Autodesk (familias, plantillas ni DLL de Revit): se comprueba al empaquetar.
# -SinFamilias y -Familias se aceptan por compatibilidad y no hacen nada.
param([switch]$SinPruebas, [switch]$SinFamilias, [string]$Salida, [string]$Familias)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Salida) { $Salida = Split-Path -Parent $root }

function Fallo($que, $como) {
    Write-Host ''
    Write-Host "ERROR: $que" -ForegroundColor Red
    Write-Host "Cómo corregirlo: $como" -ForegroundColor Yellow
    exit 1
}

Write-Host '=== TraceBIM: crear el instalador Instalar_TraceBIM.exe ===' -ForegroundColor Cyan

# 1) SDK de .NET 10 o posterior (Revit 2027, el instalador y 2023/2024 con .NET Framework 4.8) y SDK de .NET 8
#    (Revit 2025/2026 y las pruebas del motor), los dos en la misma carpeta de .NET.
#    Si falta alguno, ofrece instalarlo con preparar_pc.ps1 (PREPARAR_PC.cmd).
function Find-Dotnet {
    $programFiles = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
    $raices = @()
    if ($env:DOTNET_ROOT) { $raices += $env:DOTNET_ROOT }
    if ($env:USERPROFILE) { $raices += Join-Path $env:USERPROFILE '.dotnet' }
    if ($programFiles) { $raices += Join-Path $programFiles 'dotnet' }
    $cmd = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cmd) { $raices += Split-Path -Parent $cmd.Source }
    $todas = @()
    foreach ($r in $raices) {
        $exe = Join-Path $r 'dotnet.exe'
        if (-not (Test-Path $exe)) { continue }
        $mayores = @(Get-ChildItem (Join-Path $r 'sdk') -Directory -ErrorAction SilentlyContinue |
                     Where-Object { $_.Name -match '^(\d+)\.\d+\.\d+' -and (Test-Path (Join-Path $_.FullName 'dotnet.dll')) } |
                     ForEach-Object { [int]($_.Name -split '\.')[0] })
        $todas += $mayores
        if (@($mayores | Where-Object { $_ -ge 10 }).Count -and ($mayores -contains 8)) { return @{ Ruta = $exe; Faltan = @() } }
    }
    $faltan = @()
    if (-not @($todas | Where-Object { $_ -ge 10 }).Count) { $faltan += 'el SDK de .NET 10' }
    if ($todas -notcontains 8) { $faltan += 'el SDK de .NET 8' }
    if (-not $faltan.Count) { $faltan += 'un SDK de .NET 10 y uno de .NET 8 en la misma carpeta (ahora están en carpetas distintas)' }
    return @{ Ruta = $null; Faltan = $faltan }
}
$busqueda = Find-Dotnet
if (-not $busqueda.Ruta) {
    $preparar = Join-Path $root 'preparar_pc.ps1'
    Write-Host "Falta $($busqueda.Faltan -join ' y ')." -ForegroundColor Yellow
    $interactivo = [Environment]::UserInteractive -and -not [Console]::IsInputRedirected
    if ($interactivo -and (Test-Path $preparar)) {
        $respuesta = Read-Host '¿Instalarlo ahora? (S/N)'
        if ($respuesta -match '^\s*[sSyY]') {
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $preparar -SoloDotnet
            $env:Path = (@([Environment]::GetEnvironmentVariable('Path', 'Machine'), [Environment]::GetEnvironmentVariable('Path', 'User')) | Where-Object { $_ }) -join ';'
            $busqueda = Find-Dotnet
        }
    }
    if (-not $busqueda.Ruta) {
        Fallo "No se encuentra $($busqueda.Faltan -join ' ni ')." 'Haga doble clic en PREPARAR_PC.cmd (en esta misma carpeta) para instalar los SDK de .NET 10 y 8, o instálelos desde https://dotnet.microsoft.com/download (SDK, no solo el runtime), y repita.'
    }
}
$dotnet = $busqueda.Ruta
$env:DOTNET_ROOT = Split-Path -Parent $dotnet
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ROLL_FORWARD = 'Major'   # por si las pruebas (.NET 8) se ejecutan con otro .NET más nuevo
Write-Host "SDK de .NET: $dotnet"

# 2) Pruebas automáticas (fuera de Revit). Los archivos que generan quedan en obj, no en ejemplos.
if (-not $SinPruebas) {
    Write-Host 'Ejecutando las pruebas automáticas (fuera de Revit)...'
    $tmp = Join-Path $root 'tests\CadMepRevit.Tests\obj\pruebas-instalador'
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    & $dotnet run --project (Join-Path $root 'tests\CadMepRevit.Tests') -c Release -- $tmp
    if ($LASTEXITCODE -ne 0) { Fallo 'Las pruebas automáticas han fallado.' 'Revise los mensajes anteriores. Para generar el instalador igualmente: crear_instalador.ps1 -SinPruebas' }
    # Pruebas propias de otras herramientas, si alguna vez se añaden (hoy no hay: todas están en CadMepRevit.Tests).
    $pruebasHerramientas = Join-Path $root 'tests\TraceBIM.Pruebas'
    foreach ($h in $(if (Test-Path $pruebasHerramientas) { Get-ChildItem $pruebasHerramientas -Directory } else { @() })) {
        Write-Host "Pruebas de $($h.Name)..."
        & $dotnet run -c Release --project $h.FullName | Select-Object -Last 1
        if ($LASTEXITCODE -ne 0) { Fallo "Las pruebas de $($h.Name) han fallado." 'Ejecútelas por separado con dotnet run para ver el detalle. Para generar el instalador igualmente: crear_instalador.ps1 -SinPruebas' }
    }
}

# 3) Compilar el complemento para cada versión de Revit, sin símbolos de depuración
#    (así no se incrustan rutas de este equipo en los DLL).
#    Siempre contra la API de NuGet: las DLL instaladas pueden ser de una actualización que exige un .NET más
#    nuevo (p. ej. Revit 2025.5 referencia System.Runtime 10) y no compilarían con el framework de esa versión.
$stage = Join-Path $root 'instalador\obj\paquete'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$versiones = @(
    @{ Anio = '2023'; Tfm = 'net48' },
    @{ Anio = '2024'; Tfm = 'net48' },
    @{ Anio = '2025'; Tfm = 'net8.0-windows' },
    @{ Anio = '2026'; Tfm = 'net8.0-windows' },
    @{ Anio = '2027'; Tfm = 'net10.0-windows' }
)
foreach ($v in $versiones) {
    Write-Host "Compilando TraceBIM para Revit $($v.Anio)..."
    $obj = "-p:IntermediateOutputPath=obj\paquete\$($v.Anio)\"
    & $dotnet build (Join-Path $root 'src\TraceBIM\TraceBIM.csproj') -c Release -f $v.Tfm `
        "-p:RevitYear=$($v.Anio)" -p:UseNuGetRevitReferences=true -p:DebugType=none -p:DebugSymbols=false $obj --no-incremental `
        -o (Join-Path $stage $v.Anio) -nologo -v minimal
    if ($LASTEXITCODE -ne 0) { Fallo "La compilación para Revit $($v.Anio) ha fallado." 'Revise los errores anteriores. Sin Revit instalado, la API se descarga de NuGet: compruebe la conexión a Internet.' }
    Get-ChildItem (Join-Path $stage $v.Anio) -Recurse -Include *.pdb, RevitAPI*.dll | Remove-Item -Force
    foreach ($dll in 'TraceBIM.dll', 'CadMepRevit.dll', 'CadMepRevit.Core.dll', 'ACadSharp.dll') {
        if (-not (Test-Path (Join-Path $stage "$($v.Anio)\$dll"))) { Fallo "No se ha generado $dll para Revit $($v.Anio)." 'Revise los mensajes de la compilación.' }
    }
}
# 4) Archivos comunes: guía y planos de ejemplo
$comun = Join-Path $stage 'comun'
New-Item -ItemType Directory -Force -Path (Join-Path $comun 'Ejemplos') | Out-Null
Copy-Item (Join-Path $root 'docs\Guia_CadMepRevit.txt') $comun -Force
Get-ChildItem (Join-Path $root 'ejemplos') -Include *.dwg, *.dxf -File -Recurse -ErrorAction SilentlyContinue |
    Copy-Item -Destination (Join-Path $comun 'Ejemplos') -Force
# Familias de uniones: el instalador NO lleva ningún contenido de Autodesk (decisión del 15-12-2026: ni familias .rfa, ni
# plantillas, ni DLL de Revit). El complemento usa solo lo que ya hay en el Revit de cada equipo: las uniones del proyecto
# o de la plantilla «Sistemas» y las bibliotecas instaladas. La carpeta Familias se crea vacía (el complemento la busca).
# -SinFamilias y -Familias se aceptan por compatibilidad y no cambian nada.
$avisoFamilias = $null
New-Item -ItemType Directory -Force -Path (Join-Path $comun 'Familias') | Out-Null
# Comprobación: nada de Autodesk en el paquete.
$deAutodesk = @(Get-ChildItem -LiteralPath $stage -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in '.rfa', '.rte', '.rft', '.rvt' -or $_.Name -match '^(RevitAPI|RevitAPIUI|AdWindows|UIFramework|RevitNET)' })
if ($deAutodesk.Count -gt 0) {
    throw "El paquete contiene archivos de Autodesk, que no se pueden distribuir: $(($deAutodesk | ForEach-Object Name) -join ', '). Quítelos y repita."
}

# 5) Comprobar que el paquete no lleva rutas ni nombres de este equipo
# -Exacto distingue mayúsculas: el instalador lleva el paquete COMPRIMIDO (ya revisado archivo por archivo, sin comprimir)
# y en esos bytes al azar un nombre de usuario corto (4 letras) aparece por casualidad si no se distinguen mayúsculas.
function Test-Contiene([string]$archivo, [string[]]$terminos, [switch]$Exacto) {
    $bytes = [IO.File]::ReadAllBytes($archivo)
    $u8 = [Text.Encoding]::UTF8.GetString($bytes)
    $u16 = [Text.Encoding]::Unicode.GetString($bytes)
    $modo = if ($Exacto) { [StringComparison]::Ordinal } else { [StringComparison]::OrdinalIgnoreCase }
    foreach ($t in $terminos) {
        if ($u8.IndexOf($t, $modo) -ge 0 -or $u16.IndexOf($t, $modo) -ge 0) { return $t }
    }
    return $null
}
# Los nombres genéricos de cuenta de Windows («Administrador», «Usuario»...) no se buscan sueltos: son palabras normales
# que aparecen en los textos del instalador («no hace falta ser administrador»). Sí se busca la ruta del perfil
# (C:\Users\Administrador), que es lo que delataría el equipo.
$genericos = @('Administrador', 'Administrator', 'Admin', 'Usuario', 'Usuarios', 'User', 'Users', 'Invitado', 'Guest', 'Propietario', 'Owner')
$terminos = @($env:USERPROFILE) + @(@($env:USERNAME, $env:COMPUTERNAME) | Where-Object { $_ -and $genericos -notcontains $_ }) |
    Where-Object { $_ -and $_.Length -ge 4 }
foreach ($f in Get-ChildItem $stage -Recurse -File) {
    $t = Test-Contiene $f.FullName $terminos
    if ($t) { Fallo "El archivo $($f.Name) del paquete contiene '$t' (datos de este equipo)." 'Compruebe que se compila sin símbolos de depuración (DebugType=none) y repita.' }
}

# 6) Empaquetar y crear el instalador
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $root 'instalador\obj\paquete.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host 'Creando Instalar_TraceBIM.exe...'
$binInst = Join-Path $root 'instalador\bin\salida'
& $dotnet build (Join-Path $root 'instalador\InstaladorCadMep.csproj') -c Release -p:DebugType=none -p:DebugSymbols=false `
    --no-incremental -o $binInst -nologo -v minimal
if ($LASTEXITCODE -ne 0) { Fallo 'La compilación del instalador ha fallado.' 'Revise los errores anteriores.' }
$exe = Join-Path $binInst 'Instalar_TraceBIM.exe'
$t = Test-Contiene $exe $terminos -Exacto
if ($t) { Fallo "Instalar_TraceBIM.exe contiene '$t' (datos de este equipo)." 'Compruebe que se compila sin símbolos de depuración y repita.' }

New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$final = Join-Path $Salida 'Instalar_TraceBIM.exe'
try { Copy-Item $exe $final -Force -ErrorAction Stop }
catch { Fallo "No se puede sustituir ${final}: está abierto (¿una ventana del instalador?)." 'Cierre el instalador abierto y repita.' }
# Un solo instalador, en la carpeta del proyecto: las copias de la compilación se borran.
Remove-Item $exe -Force -ErrorAction SilentlyContinue
Get-ChildItem (Join-Path $root 'instalador') -Recurse -Filter 'Instalar_TraceBIM.exe' -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -ne $final } | Remove-Item -Force -ErrorAction SilentlyContinue
$hash = (Get-FileHash $final -Algorithm SHA256).Hash
Write-Host ''
Write-Host 'INSTALADOR CREADO correctamente.' -ForegroundColor Green
if ($avisoFamilias) { Write-Host "  AVISO: $avisoFamilias" -ForegroundColor Yellow }
Write-Host "  Archivo: $final"
Write-Host "  Tamaño:  $([math]::Round((Get-Item $final).Length / 1MB, 2)) MB"
Write-Host "  SHA256:  $hash"
Write-Host 'Para instalar: doble clic en Instalar_TraceBIM.exe en el equipo con Revit 2023, 2024, 2025, 2026 o 2027.'
