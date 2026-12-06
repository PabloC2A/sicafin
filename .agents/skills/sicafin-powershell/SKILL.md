---
name: sicafin-powershell
description: "Trigger: PowerShell, pwsh, ps1, cmdlet, script, parámetros, sintaxis, Windows 11. Escribe y revisa PowerShell 7.7 avanzado."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.1"
---

## Activation Contract

Activar al escribir, ejecutar o revisar PowerShell. Alcance: PowerShell 7.7.0 (.NET 11) en Windows 11. Fuente: https://learn.microsoft.com/en-us/powershell/ (vista `powershell-7.7`) y las notas oficiales de https://github.com/PowerShell/PowerShell.

## Hard Rules

- Antes de usar un cmdlet, leer su sintaxis en `references/sintaxis/` y respetar un solo conjunto de parámetros.
- Confirmar la versión (`$PSVersionTable.PSVersion`) y comandos (`Get-Command`, `Get-Help`); no inventar parámetros.
- Learn aún describe 7.7 como vista previa: ante diferencias mandan las notas de `v7.7.0` y la comprobación local.
- No usar `Invoke-Expression` con datos externos; tipar los parámetros.
- Comprobar `$LASTEXITCODE` tras cada ejecutable: `$ErrorActionPreference = 'Stop'` solo no lo detiene.
- Para atrapar un error no terminante con `try/catch`, usar `-ErrorAction Stop`.
- Terminar los scripts con `exit <código>` cuando otro proceso lea el resultado.
- Scripts reutilizables: `#Requires -Version 7.7` si usan novedades, `[CmdletBinding()]`, verbos aprobados, `SupportsShouldProcess` si modifican.
- No relajar la política de ejecución del equipo sin que lo pidan.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Versión, instalación MSIX, novedades y cambios que rompen | `references/windows11-y-770.md` |
| Errores, ejecutables, comillas, codificación, perfiles, seguridad | `references/lenguaje.md` |
| Sintaxis, conjuntos de parámetros y alias | `references/sintaxis.md` |
| Opciones de `pwsh.exe` y `powershell.exe` | `references/hosts.md` |
| Funciones avanzadas, errores, clases, paralelismo | `references/avanzado.md` |
| Fundamentos, buenas prácticas y diferencias con 5.1 | `references/ps101.md` |
| Qué cmdlet o tema `about_` existe | `references/comandos.md` |
| Módulo solo de Windows PowerShell 5.1 | `Import-Module -UseWindowsPowerShell`: objetos deserializados |

## Execution Steps

1. Identificar versión y si se instaló por MSIX.
2. Leer la sintaxis, la referencia del tema y el artículo oficial.
3. Ejecutar con `pwsh -NoProfile -NonInteractive -File`.
4. Comprobar salida, errores y código de salida.

## Output Contract

Devolver el script o comando, la versión probada, el resultado observado y lo no verificado.

## References

- `references/windows11-y-770.md`
- `references/lenguaje.md`
- `references/comandos.md`
- `references/sintaxis.md`
- `references/hosts.md`
- `references/avanzado.md`
- `references/ps101.md`
