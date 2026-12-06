# Sintaxis completa de cmdlets

PowerShell no tiene subcomandos: las variantes de un cmdlet son sus **conjuntos de parámetros**, una línea por conjunto. Hay 304 comandos y 770 conjuntos, un archivo por módulo en `sintaxis/`. Abrir solo el del módulo o buscar `## <Nombre>`.

| Módulo | Archivo |
|---|---|
| CIM | `sintaxis/CimCmdlets.md` |
| Compresión | `sintaxis/Microsoft.PowerShell.Archive.md` |
| Motor: módulos, trabajos, remoto, ayuda | `sintaxis/Microsoft.PowerShell.Core.md` |
| Eventos y contadores | `sintaxis/Microsoft.PowerShell.Diagnostics.md` |
| Transcripción | `sintaxis/Microsoft.PowerShell.Host.md` |
| Archivos, procesos, servicios, registro | `sintaxis/Microsoft.PowerShell.Management.md` |
| Credenciales, permisos, firmas, certificados | `sintaxis/Microsoft.PowerShell.Security.md` |
| Trabajos por hilos | `sintaxis/Microsoft.PowerShell.ThreadJob.md` |
| Objetos, texto, JSON, CSV, web, formato | `sintaxis/Microsoft.PowerShell.Utility.md` |
| WSMan | `sintaxis/Microsoft.WSMan.Management.md` |
| Diagnóstico | `sintaxis/PSDiagnostics.md` |
| Edición de línea | `sintaxis/PSReadLine.md` |
| Alias integrados | `sintaxis/alias.md` |

## Cómo leer la sintaxis

| Forma | Significado |
|---|---|
| `-Nombre <tipo>` | Obligatorio |
| `[-Nombre <tipo>]` | Opcional |
| `[-Nombre] <tipo>` | Obligatorio y posicional |
| `[[-Nombre] <tipo>]` | Opcional y posicional |
| `[-Interruptor]` | Sin valor |
| `<tipo[]>` | Admite varios valores |
| `{A \| B}` | Valores permitidos |

## Parámetros comunes (`[<CommonParameters>]`)

`-Verbose` (`vb`), `-Debug` (`db`), `-ErrorAction` (`ea`), `-WarningAction` (`wa`), `-InformationAction` (`infa`), `-ProgressAction` (`proga`), `-ErrorVariable` (`ev`), `-WarningVariable` (`wv`), `-InformationVariable` (`iv`), `-OutVariable` (`ov`), `-OutBuffer` (`ob`), `-PipelineVariable` (`pv`). Los que modifican añaden `-WhatIf` (`wi`) y `-Confirm` (`cf`).

## Límites

- Los parámetros dinámicos dependen del proveedor: la lista se generó en `C:\` (sistema de archivos). En `HKLM:` o `Cert:` cambian.
- No incluye cmdlets exclusivos de 5.1 ni módulos de Windows u otros instalados aparte.
- Confirmar en el equipo: `Get-Command <nombre> -Syntax` y `Get-Help <nombre> -Full`.

## Funciones sin módulo

```
Clear-Host
TabExpansion2 [-inputScript] <string> [[-cursorColumn] <int>] [[-options] <hashtable>] [<CommonParameters>]
TabExpansion2 [-ast] <Ast> [-tokens] <Token[]> [-positionOfCursor] <IScriptPosition> [[-options] <hashtable>] [<CommonParameters>]
```

`Switch-Process` (alias `exec`) solo existe fuera de Windows.
