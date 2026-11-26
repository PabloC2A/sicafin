<#
.SYNOPSIS
    Compara la configuración de agentes de ../Planificacion/08_agentes (origen) con la desplegada en
    la raíz del repositorio SICAFIN y, si se pide, sincroniza del origen al repositorio.

.DESCRIPTION
    Correspondencia de rutas (08_agentes/LEEME.md, sección de despliegue):
        08_agentes/AGENTS.md            -> AGENTS.md
        08_agentes/claude/CLAUDE.md     -> CLAUDE.md
        08_agentes/claude/<ruta>        -> <ruta>    (.claude/agents, .claude/settings.json)
        08_agentes/antigravity/<ruta>   -> <ruta>    (.agents/rules, .agents/skills)
        08_agentes/copilot/<ruta>       -> <ruta>    (.github/agents, .github/instructions, .github/copilot-instructions.md)

    La comparación ignora fines de línea (CRLF/LF) y la marca BOM. Estados:
        IGUAL        mismo contenido
        DIFERENTE    contenido distinto (se muestran las líneas que cambian)
        FALTA        existe en el origen y no en el repositorio
        SOLO-REPO    existe en una carpeta desplegada del repositorio y no en el origen (nunca se borra)

    Sale con código 0 si todo coincide y con 1 si hay diferencias, para usarlo como verificación.

.EXAMPLE
    pwsh -File tools/agentes/comparar-agentes.ps1
.EXAMPLE
    pwsh -File tools/agentes/comparar-agentes.ps1 -Sincronizar -WhatIf
.EXAMPLE
    pwsh -File tools/agentes/comparar-agentes.ps1 -Sincronizar
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $Origen = (Join-Path $PSScriptRoot '..\..\08_agentes'),
    [string] $Repositorio = (Join-Path $PSScriptRoot '..\..'),
    [switch] $Sincronizar,
    [switch] $SinDetalle
)

$ErrorActionPreference = 'Stop'
$Origen = (Resolve-Path -LiteralPath $Origen).Path
$Repositorio = (Resolve-Path -LiteralPath $Repositorio).Path

# Carpetas y archivos desplegados en el repositorio; se excluyen los locales de cada herramienta.
$desplegados = @(
    '.claude/agents', '.agents/rules', '.agents/skills', '.github/agents', '.github/instructions',
    '.github/copilot-instructions.md', '.claude/settings.json', 'AGENTS.md', 'CLAUDE.md'
)

function Get-Pares {
    $pares = [System.Collections.Generic.List[pscustomobject]]::new()
    $pares.Add([pscustomobject]@{ Origen = Join-Path $Origen 'AGENTS.md'; Destino = 'AGENTS.md' })
    foreach ($plataforma in 'claude', 'antigravity', 'copilot') {
        $raiz = Join-Path $Origen $plataforma
        if (-not (Test-Path -LiteralPath $raiz)) { continue }
        foreach ($archivo in Get-ChildItem -LiteralPath $raiz -File -Recurse -Force) {
            $relativa = [System.IO.Path]::GetRelativePath($raiz, $archivo.FullName).Replace('\', '/')
            $pares.Add([pscustomobject]@{ Origen = $archivo.FullName; Destino = $relativa })
        }
    }
    return $pares
}

function Get-TextoNormalizado([string] $ruta) {
    $texto = [System.IO.File]::ReadAllText($ruta)
    return $texto.TrimStart([char]0xFEFF).Replace("`r`n", "`n")
}

$resultados = [System.Collections.Generic.List[pscustomobject]]::new()
$pares = Get-Pares

foreach ($par in $pares) {
    $destino = Join-Path $Repositorio $par.Destino
    if (-not (Test-Path -LiteralPath $destino)) {
        $resultados.Add([pscustomobject]@{ Estado = 'FALTA'; Ruta = $par.Destino; Par = $par; Detalle = $null })
        continue
    }

    $a = Get-TextoNormalizado $par.Origen
    $b = Get-TextoNormalizado $destino
    if ($a -ceq $b) {
        $resultados.Add([pscustomobject]@{ Estado = 'IGUAL'; Ruta = $par.Destino; Par = $par; Detalle = $null })
    } else {
        $diferencias = Compare-Object ($a -split "`n") ($b -split "`n") -CaseSensitive |
            ForEach-Object { '{0} {1}' -f ($(if ($_.SideIndicator -eq '<=') { '  origen  >' } else { '  repo    >' })), $_.InputObject }
        $resultados.Add([pscustomobject]@{ Estado = 'DIFERENTE'; Ruta = $par.Destino; Par = $par; Detalle = $diferencias })
    }
}

# Archivos del repositorio en carpetas desplegadas que el origen no conoce. Se omiten los que git
# ignora (.gitignore o .git/info/exclude): son configuración local de cada herramienta.
$conocidos = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$pares | ForEach-Object { [void]$conocidos.Add($_.Destino) }
$candidatos = foreach ($entrada in $desplegados) {
    $ruta = Join-Path $Repositorio $entrada
    if (-not (Test-Path -LiteralPath $ruta -PathType Container)) { continue }
    foreach ($archivo in Get-ChildItem -LiteralPath $ruta -File -Recurse -Force) {
        $relativa = [System.IO.Path]::GetRelativePath($Repositorio, $archivo.FullName).Replace('\', '/')
        if (-not $conocidos.Contains($relativa)) { $relativa }
    }
}
if ($candidatos) {
    $ignorados = [System.Collections.Generic.HashSet[string]]::new(
        [string[]]@(git -C $Repositorio check-ignore -- @($candidatos)), [StringComparer]::OrdinalIgnoreCase)
    foreach ($relativa in $candidatos) {
        if (-not $ignorados.Contains($relativa)) {
            $resultados.Add([pscustomobject]@{ Estado = 'SOLO-REPO'; Ruta = $relativa; Par = $null; Detalle = $null })
        }
    }
}

$orden = @{ 'FALTA' = 0; 'DIFERENTE' = 1; 'SOLO-REPO' = 2; 'IGUAL' = 3 }
foreach ($r in $resultados | Sort-Object { $orden[$_.Estado] }, Ruta) {
    Write-Host ('{0,-10} {1}' -f $r.Estado, $r.Ruta)
    if (-not $SinDetalle -and $r.Detalle) {
        $r.Detalle | Select-Object -First 20 | ForEach-Object { Write-Host $_ }
        if ($r.Detalle.Count -gt 20) { Write-Host "  … $($r.Detalle.Count - 20) líneas más" }
    }
}

$pendientes = @($resultados | Where-Object { $_.Estado -in 'FALTA', 'DIFERENTE' })
$soloRepo = @($resultados | Where-Object Estado -eq 'SOLO-REPO')
Write-Host ''
Write-Host ("Resumen: {0} iguales, {1} diferentes, {2} faltan, {3} solo en el repositorio." -f `
    @($resultados | Where-Object Estado -eq 'IGUAL').Count,
    @($resultados | Where-Object Estado -eq 'DIFERENTE').Count,
    @($resultados | Where-Object Estado -eq 'FALTA').Count,
    $soloRepo.Count)

if ($Sincronizar) {
    foreach ($p in $pendientes) {
        $destino = Join-Path $Repositorio $p.Ruta
        if ($PSCmdlet.ShouldProcess($p.Ruta, 'Copiar desde 08_agentes')) {
            $carpeta = Split-Path -Parent $destino
            if (-not (Test-Path -LiteralPath $carpeta)) { New-Item -ItemType Directory -Path $carpeta | Out-Null }
            Copy-Item -LiteralPath $p.Par.Origen -Destination $destino -Force
        }
    }
    if ($soloRepo.Count -gt 0) {
        Write-Host 'Los archivos SOLO-REPO no se borran: revíselos y elimínelos o agréguelos al origen a mano.'
    }
    if (-not $WhatIfPreference) {
        Write-Host 'Sincronización terminada. Revise git diff y abra un PR (rutas de Code Owner).'
    }
}

exit ($(if ($pendientes.Count -gt 0 -or $soloRepo.Count -gt 0) { 1 } else { 0 }))
