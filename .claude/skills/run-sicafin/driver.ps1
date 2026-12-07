#requires -Version 7
<#
Driver de SICAFIN para agentes (Windows). Levanta SICAFIN.Servicio y SICAFIN.Escritorio con datos
desechables en %TEMP%\sicafin-run y maneja la ventana con UI Automation.
Uso: pwsh -File .claude/skills/run-sicafin/driver.ps1 <up|login|click|type|text|tree|ss|down> [args]
#>
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('up', 'login', 'click', 'type', 'text', 'tree', 'ss', 'down')]
    [string]$Accion,
    [Parameter(Position = 1)] [string]$Objetivo,
    [Parameter(Position = 2)] [string]$Valor,
    [int]$Puerto = 5443,
    [switch]$SinCompilar
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new()
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$trabajo = Join-Path ([IO.Path]::GetTempPath()) 'sicafin-run'
$estado = Join-Path $trabajo 'procesos.json'

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing.Common
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Ventana {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
'@
[void][Ventana]::SetProcessDPIAware()

function Get-Procesos {
    if (-not (Test-Path $estado)) { throw 'No hay sesión activa: ejecute primero "up".' }
    Get-Content $estado -Raw | ConvertFrom-Json
}

function Get-Principal {
    $proceso = Get-Process -Id (Get-Procesos).escritorio -ErrorAction Stop
    if ($proceso.MainWindowHandle -eq [IntPtr]::Zero) { throw 'El escritorio todavía no tiene ventana.' }
    $proceso.MainWindowHandle
}

function Get-Elementos {
    $raiz = [System.Windows.Automation.AutomationElement]::FromHandle((Get-Principal))
    $raiz.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
}

function Find-Elemento([string]$Nombre, [string]$Tipo) {
    $limite = (Get-Date).AddSeconds(15)
    do {
        $hallado = Get-Elementos | Where-Object {
            $_.Current.Name -eq $Nombre -and (-not $Tipo -or $_.Current.ControlType.ProgrammaticName -eq "ControlType.$Tipo")
        } | Sort-Object { $_.Current.ControlType.ProgrammaticName -eq 'ControlType.Text' } | Select-Object -First 1
        if ($hallado) { return $hallado }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $limite)
    throw "No se encontró el elemento '$Nombre'. Use 'tree' para ver los nombres disponibles."
}

function Invoke-Click([string]$Nombre) {
    $elemento = Find-Elemento $Nombre
    # El menú lateral anuncia cada ListItem con el nombre de la clase: el título visible es un
    # texto hijo, así que se sube hasta el ListItem que lo contiene.
    if ($elemento.Current.ControlType.ProgrammaticName -eq 'ControlType.Text') {
        $padre = $elemento
        while ($padre = [System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($padre)) {
            if ($padre.Current.ControlType.ProgrammaticName -eq 'ControlType.ListItem') { $elemento = $padre; break }
            if ($padre.Current.ControlType.ProgrammaticName -eq 'ControlType.Window') { break }
        }
    }
    $patron = $null
    if ($elemento.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$patron)) { $patron.Invoke() }
    elseif ($elemento.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$patron)) { $patron.Select() }
    elseif ($elemento.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$patron)) { $patron.Toggle() }
    elseif ($elemento.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$patron)) { $patron.Expand() }
    else { throw "'$Nombre' no admite activación por UI Automation." }
    Start-Sleep -Milliseconds 700
}

function Set-Texto([string]$Nombre, [string]$Texto) {
    $elemento = Find-Elemento $Nombre 'Edit'
    $elemento.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Texto)
    Start-Sleep -Milliseconds 200
}

function Save-Captura([string]$Ruta) {
    $handle = Get-Principal
    $r = [Ventana+Rect]::new()
    [void][Ventana]::GetWindowRect($handle, [ref]$r)
    $imagen = [System.Drawing.Bitmap]::new($r.R - $r.L, $r.B - $r.T)
    $lienzo = [System.Drawing.Graphics]::FromImage($imagen)
    $hdc = $lienzo.GetHdc()
    [void][Ventana]::PrintWindow($handle, $hdc, 2)
    $lienzo.ReleaseHdc($hdc)
    $destino = $Ruta ? $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Ruta) : (Join-Path $trabajo 'captura.png')
    $imagen.Save($destino, [System.Drawing.Imaging.ImageFormat]::Png)
    $lienzo.Dispose(); $imagen.Dispose()
    $destino
}

function Stop-Sesion {
    if (Test-Path $estado) {
        $p = Get-Content $estado -Raw | ConvertFrom-Json
        foreach ($par in @(@($p.escritorio, 'SICAFIN.Escritorio'), @($p.servicio, 'SICAFIN.Servicio'))) {
            $proceso = Get-Process -Id $par[0] -ErrorAction SilentlyContinue
            if ($proceso -and $proceso.ProcessName -eq $par[1]) { Stop-Process -Id $proceso.Id -Force; $proceso.WaitForExit(10000) | Out-Null }
        }
    }
    if (Test-Path $trabajo) { Remove-Item $trabajo -Recurse -Force }
}

function Start-Sesion {
    if (Test-Path $estado) { throw 'Ya hay una sesión: ejecute "down" antes de "up".' }
    if (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue) { throw "El puerto $Puerto está ocupado; use -Puerto." }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:AVALONIA_TELEMETRY_OPTOUT = '1'
    Push-Location $repo
    try {
        if (-not $SinCompilar) {
            dotnet restore SICAFIN.slnx --locked-mode | Out-Host
            if ($LASTEXITCODE) { throw 'Falló la restauración.' }
            dotnet build SICAFIN.slnx --no-restore -nologo -v q | Out-Host
            if ($LASTEXITCODE) { throw 'Falló la compilación.' }
        }
    }
    finally { Pop-Location }

    $binServicio = Join-Path $repo 'src/SICAFIN.Servicio/bin/Debug/net10.0'
    $binEscritorio = Join-Path $repo 'src/SICAFIN.Escritorio/bin/Debug/net10.0'
    $datos = Join-Path $trabajo 'datos'
    $prep = Join-Path $trabajo 'preparador'
    $app = Join-Path $trabajo 'preparador-app'
    $cliente = Join-Path $trabajo 'escritorio'
    New-Item -ItemType Directory -Force $datos, $prep, $app, $cliente | Out-Null

    # El preparador se compila fuera del repo para no heredar Directory.*.props ni tocar lockfiles.
    Copy-Item (Join-Path $PSScriptRoot 'preparar-datos.cs') (Join-Path $prep 'Program.cs')
    $referencias = 'SICAFIN.Servicio', 'SICAFIN.Infraestructura.Datos', 'SICAFIN.Aplicacion', 'SICAFIN.Dominio', 'Microsoft.Data.Sqlite' |
        ForEach-Object { "<Reference Include=`"$_`"><HintPath>$binServicio/$_.dll</HintPath></Reference>" }
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><NoWarn>CA1416</NoWarn></PropertyGroup>
  <ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App" />$($referencias -join '')</ItemGroup>
</Project>
"@ | Set-Content (Join-Path $prep 'preparador.csproj')
    dotnet build (Join-Path $prep 'preparador.csproj') -nologo -v q -o (Join-Path $prep 'salida') | Out-Host
    if ($LASTEXITCODE) { throw 'No compiló el preparador de datos.' }
    Copy-Item "$binServicio/*" $app -Recurse -Force
    Copy-Item (Join-Path $prep 'salida/preparador.dll') $app -Force
    dotnet exec --depsfile (Join-Path $app 'SICAFIN.Servicio.deps.json') --runtimeconfig (Join-Path $app 'SICAFIN.Servicio.runtimeconfig.json') `
        (Join-Path $app 'preparador.dll') $datos (Join-Path $repo 'database/sqlite/caja-inicial.db') $Puerto | Out-Host
    if ($LASTEXITCODE) { throw 'Falló la preparación de datos.' }

    $variables = Get-Content (Join-Path $datos 'entorno.json') -Raw | ConvertFrom-Json -AsHashtable
    # Sin -Redirect* ni -Environment: así Start-Process no hereda la salida del llamador
    # (si la hereda, cualquier tubería como "driver.ps1 up | tail" queda colgada).
    $registro = Join-Path $trabajo 'servicio.log'
    foreach ($v in $variables.GetEnumerator()) { Set-Item "env:$($v.Key)" $v.Value }
    try {
        $orden = '/c ""{0}" > "{1}" 2>&1"' -f (Join-Path $binServicio 'SICAFIN.Servicio.exe'), $registro
        $contenedor = Start-Process cmd.exe -ArgumentList $orden -PassThru -WindowStyle Hidden
    }
    finally { foreach ($v in $variables.Keys) { Remove-Item "env:$v" } }

    $limite = (Get-Date).AddSeconds(40)
    while (-not (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue)) {
        if ($contenedor.HasExited -or (Get-Date) -gt $limite) {
            Get-Content $registro -Tail 25 -ErrorAction SilentlyContinue | Out-Host
            throw 'El servicio no abrió el puerto.'
        }
        Start-Sleep -Milliseconds 300
    }
    $servicio = Get-Process -Id (Get-NetTCPConnection -LocalPort $Puerto -State Listen).OwningProcess
    @{ servicio = $servicio.Id; escritorio = 0 } | ConvertTo-Json | Set-Content $estado

    Copy-Item "$binEscritorio/*" $cliente -Recurse -Force
    Copy-Item (Join-Path $datos 'escritorio.json') $cliente -Force
    $escritorio = Start-Process (Join-Path $cliente 'SICAFIN.Escritorio.exe') -PassThru -WorkingDirectory $cliente
    @{ servicio = $servicio.Id; escritorio = $escritorio.Id } | ConvertTo-Json | Set-Content $estado
    $limite = (Get-Date).AddSeconds(40)
    do { Start-Sleep -Milliseconds 500; $escritorio.Refresh() } while ($escritorio.MainWindowHandle -eq [IntPtr]::Zero -and -not $escritorio.HasExited -and (Get-Date) -lt $limite)
    if ($escritorio.MainWindowHandle -eq [IntPtr]::Zero) { throw 'El escritorio no mostró ventana.' }
    Start-Sleep -Seconds 2
    "Listo: servicio PID $($servicio.Id) en https://localhost:$Puerto, escritorio PID $($escritorio.Id). Datos en $trabajo"
}

switch ($Accion) {
    'up' { Start-Sesion }
    'down' { Stop-Sesion; 'Sesión detenida y datos desechables eliminados.' }
    'login' {
        $c = Get-Content (Join-Path $trabajo 'datos/credencial.json') -Raw | ConvertFrom-Json
        Set-Texto 'Nombre de usuario' $c.usuario
        Set-Texto 'Contraseña' $c.contrasenia
        Invoke-Click 'Iniciar sesión'
        Start-Sleep -Seconds 3
        "Credencial de prueba enviada para $($c.usuario). Verifique el resultado con 'ss'."
    }
    'click' { Invoke-Click $Objetivo; "Activado: $Objetivo" }
    'type' { Set-Texto $Objetivo $Valor; "Escrito en: $Objetivo" }
    'text' { Get-Elementos | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Unique }
    'tree' {
        Get-Elementos | Where-Object { $_.Current.Name } | ForEach-Object {
            "{0}`t{1}" -f ($_.Current.ControlType.ProgrammaticName -replace 'ControlType\.'), $_.Current.Name
        } | Select-Object -Unique
    }
    'ss' { Save-Captura $Objetivo }
}
