param(
    [Parameter(Mandatory)][string]$Checkpoint,
    [Parameter(Mandatory)][string]$Manifest,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$scenarioRoot = Join-Path $env:APPDATA 'Sicafin/escenarios/100-socios-v1'
$scratch = Join-Path $scenarioRoot ('verificacion-fase9-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
New-Item -ItemType Directory -Path $ReportDirectory -Force | Out-Null
$toolDll = Join-Path $PSScriptRoot 'bin/Debug/net10.0/Sicafin.DevelopmentData.dll'
$results = [System.Collections.Generic.List[object]]::new()
$development = Join-Path $env:APPDATA 'Sicafin/sicafin.db'
$qa = Join-Path $env:APPDATA 'Sicafin/sicafin-qa.db'
$sourceHash = (Get-FileHash -LiteralPath $development).Hash
$qaHash = if (Test-Path -LiteralPath $qa) { (Get-FileHash -LiteralPath $qa).Hash } else { $null }
function Invoke-Case([string]$Name, [string[]]$ToolArguments, [bool]$ShouldPass) {
    $log = Join-Path $ReportDirectory ($Name + '.log')
    & $Dotnet $toolDll @ToolArguments *> $log
    $actualPass = $LASTEXITCODE -eq 0
    $results.Add([pscustomobject]@{ Caso=$Name; Correcto=($actualPass -eq $ShouldPass); ExitoEsperado=$ShouldPass; CodigoSalida=$LASTEXITCODE })
    if ($actualPass -ne $ShouldPass) { throw "Resultado inesperado en $Name; revisar $log" }
}
Invoke-Case '01-verificar' @('verify-checkpoint', $Checkpoint) $true
$first = Join-Path $scratch 'restauracion-1.db'
$second = Join-Path $scratch 'restauracion-2.db'
Invoke-Case '02-restaurar' @('restore-checkpoint', $Checkpoint, $first) $true
Invoke-Case '03-restaurar-otra-vez' @('restore-checkpoint', $Checkpoint, $second) $true
Invoke-Case '04-entrega-repetida' @('finalize-phase9', $Manifest, $Checkpoint) $true
$firstHash = (Get-FileHash -LiteralPath $first).Hash
Invoke-Case '05-rechazar-sobrescritura' @('restore-checkpoint', $Checkpoint, $first) $false
if ($firstHash -ne (Get-FileHash -LiteralPath $first).Hash) { throw 'El rechazo modificó el destino.' }
Invoke-Case '06-rechazar-destino-qa' @('restore-checkpoint', $Checkpoint, $qa) $false
$damaged = Join-Path $scratch 'archivo-alterado'
$missing = Join-Path $scratch 'archivo-ausente'
New-Item -ItemType Directory -Path $damaged, $missing | Out-Null
Get-ChildItem -LiteralPath $Checkpoint -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $damaged
    if ($_.Name -ne 'credenciales-locales.json') { Copy-Item -LiteralPath $_.FullName -Destination $missing }
}
Add-Content -LiteralPath (Join-Path $damaged 'manifiesto.json') -Value 'alteracion deliberada en copia de ensayo'
Invoke-Case '07-rechazar-archivo-alterado' @('restore-checkpoint', $damaged, (Join-Path $scratch 'no-debe-crearse-1.db')) $false
Invoke-Case '08-rechazar-archivo-ausente' @('restore-checkpoint', $missing, (Join-Path $scratch 'no-debe-crearse-2.db')) $false
if ((Test-Path (Join-Path $scratch 'no-debe-crearse-1.db')) -or (Test-Path (Join-Path $scratch 'no-debe-crearse-2.db'))) {
    throw 'Una entrada inválida creó un destino.'
}
$sourceUnchanged = $sourceHash -eq (Get-FileHash -LiteralPath $development).Hash
$qaUnchanged = if ($null -ne $qaHash) { $qaHash -eq (Get-FileHash -LiteralPath $qa).Hash } else { -not (Test-Path -LiteralPath $qa) }
if (-not $sourceUnchanged -or -not $qaUnchanged) { throw 'Las bases originales cambiaron durante la verificación.' }
[pscustomobject]@{
    Validado=$true; Casos=$results; Restauracion1=$first; Restauracion2=$second
    DesarrolloSinCambios=$sourceUnchanged; QaSinCambios=$qaUnchanged
    RecuperacionSobreDesarrolloNoEjecutada=$true
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'resultado.json') -Encoding utf8
Write-Output 'Ocho verificaciones correctas: dos recuperaciones, repetición y rechazos seguros. Desarrollo y QA intactos.'
