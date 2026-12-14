$ErrorActionPreference = 'Stop'
# Compara las versiones resueltas del target net10.0 entre los packages.lock.json
# versionados (HEAD) y los del árbol de trabajo tras un publish -r win-x64.
# Compatible con Windows PowerShell 5.1 y PowerShell 7+ (sin -AsHashtable).
$cambios = New-Object System.Collections.Generic.List[string]
$locks = git ls-files '*packages.lock.json'
if (-not $locks) { throw 'No se encontraron packages.lock.json versionados.' }

function Get-MapaPropiedades {
    param($Objeto)
    $mapa = @{}
    if ($null -ne $Objeto) {
        foreach ($prop in $Objeto.PSObject.Properties) {
            $mapa[$prop.Name] = $prop.Value
        }
    }
    return $mapa
}

foreach ($ruta in $locks) {
    $base = ((git show "HEAD:$ruta") -join "`n") | ConvertFrom-Json
    $ahora = (Get-Content -LiteralPath $ruta -Raw -Encoding UTF8) | ConvertFrom-Json
    $depsBase = Get-MapaPropiedades $base.dependencies
    $depsAhora = Get-MapaPropiedades $ahora.dependencies
    foreach ($tfm in $depsBase.Keys) {
        if (-not $depsAhora.ContainsKey($tfm)) { $cambios.Add("${ruta}: falta el target $tfm"); continue }
        $a = Get-MapaPropiedades $depsBase[$tfm]
        $b = Get-MapaPropiedades $depsAhora[$tfm]
        foreach ($paquete in $a.Keys) {
            if ($a[$paquete].type -eq 'Project') { continue }
            if (-not $b.ContainsKey($paquete)) { $cambios.Add("${ruta}: se retiró $paquete"); continue }
            if ($a[$paquete].resolved -ne $b[$paquete].resolved) {
                $cambios.Add("${ruta}: $paquete $($a[$paquete].resolved) -> $($b[$paquete].resolved)")
            }
        }
        foreach ($paquete in $b.Keys) {
            if ($b[$paquete].type -ne 'Project' -and -not $a.ContainsKey($paquete)) {
                $cambios.Add("${ruta}: se agregó $paquete $($b[$paquete].resolved)")
            }
        }
    }
}
if ($cambios.Count -gt 0) {
    $cambios | ForEach-Object { Write-Host "::error::$_" }
    throw "El publish alteró $($cambios.Count) versiones resueltas respecto de los lockfiles versionados."
}
Write-Host "Versiones resueltas idénticas a los lockfiles versionados ($($locks.Count) archivos)."
