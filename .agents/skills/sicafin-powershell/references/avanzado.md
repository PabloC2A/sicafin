# PowerShell avanzado

Construcciones ejecutadas en PowerShell 7.7.0 sobre Windows 11.

Índice: funciones avanzadas · splatting y operadores · errores · tipos · colecciones y texto · paralelismo

## Función avanzada

```powershell
function Set-Cosa {
    [CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'Medium', DefaultParameterSetName = 'Nombre')]
    [OutputType([pscustomobject])]
    param(
        [Parameter(Mandatory, Position = 0, ValueFromPipelineByPropertyName, ParameterSetName = 'Nombre')]
        [ValidateNotNullOrEmpty()] [string[]] $Name,

        [Parameter(Mandatory, ParameterSetName = 'Id')]
        [ValidateRange(1, 100)] [int] $Id,

        [ValidateSet('A', 'B')] [string] $Mode = 'A',
        [ValidatePattern('^\w+$')] [string] $Tag = 'x',
        [switch] $PassThru
    )
    begin { $n = 0 }
    process {
        foreach ($x in $Name) {
            if ($PSCmdlet.ShouldProcess($x, 'Cambiar')) { $n++ }
            if ($PassThru) { [pscustomobject]@{ Name = $x; Mode = $Mode } }
        }
    }
    end { Write-Verbose "$n" }
    clean { }   # se ejecuta también si se interrumpe la canalización
}
```

## Splatting y operadores

```powershell
$p = @{ Path = '.'; Filter = '*.ps1' }
Get-ChildItem @p
$v ??= 'def'                      # asigna si es nulo
$v ? 'si' : 'no'                  # ternario
${v}?.Length                      # acceso condicional (llaves obligatorias)
cmd /c exit 0 && 'ok'             # encadena según éxito
cmd /c exit 1 || 'fallo'
```

## Errores

```powershell
try { Get-Item C:\nada -ErrorAction Stop }
catch [System.Management.Automation.ItemNotFoundException] { $_.FullyQualifiedErrorId }
catch { Write-Error $_; throw }
finally { 'limpieza' }
```

Un comando inexistente con `$ErrorActionPreference = 'Stop'` detiene el script aunque se redirija con `2>$null`.

## Tipos

```powershell
class Persona {
    [string] $Nombre
    Persona([string] $n) { $this.Nombre = $n }
    [string] Saludar() { return "hola $($this.Nombre)" }
}
[Persona]::new('Ana').Saludar()
enum Estado { Activo; Baja }
[Estado] 'Baja'
```

## Colecciones y texto

```powershell
'a1b22' -match '(?<num>\d+)'; $Matches.num
'a,b' -split ',' -join ';'
@(1, 2, 3).Where({ $_ -gt 1 }).ForEach({ $_ * 2 })
[ordered]@{ a = 1 } | ConvertTo-Json -Compress
switch -Regex ('abc') { '^a' { 'A' } 'c$' { 'C' } }   # evalúa todas las coincidencias
```

## Paralelismo y trabajos

```powershell
$sufijo = '.ps1'
1..4 | ForEach-Object -Parallel { "$_$using:sufijo" } -ThrottleLimit 2   # sin orden garantizado
Start-ThreadJob { 5 } | Receive-Job -Wait -AutoRemoveJob
```

Cada bloque paralelo corre en otro espacio de ejecución: las variables externas llegan con `$using:`.
