$ErrorActionPreference = 'Stop'
# Compara las versiones resueltas del target net10.0 entre los packages.lock.json
# versionados (HEAD) y los del árbol de trabajo tras un publish -r win-x64.
# El publish por RID agrega el target net10.0/win-x64; no puede cambiar ninguna
# versión resuelta ni agregar/retirar paquetes del target net10.0 (DEC-88).
$cambios = New-Object System.Collections.Generic.List[string]
$locks = git ls-files '*packages.lock.json'
if (-not $locks) { throw 'No se encontraron packages.lock.json versionados.' }
foreach ($ruta in $locks) {
    $base = (git show "HEAD:$ruta") | ConvertFrom-Json -AsHashtable
    $ahora = Get-Content -LiteralPath $ruta -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    foreach ($tfm in $base.dependencies.Keys) {
        $a = $base.dependencies[$tfm]
        $b = $ahora.dependencies[$tfm]
        if ($null -eq $b) { $cambios.Add("${ruta}: falta el target $tfm"); continue }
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
