# Línea de comandos: pwsh.exe y powershell.exe

Resumen propio de `about_Pwsh` (7.7) y `about_PowerShell_exe` (5.1), cotejado con `pwsh -h` y `powershell -h`. Los parámetros no distinguen mayúsculas.

- `pwsh.exe`: PowerShell 7.7.0. `powershell.exe`: Windows PowerShell 5.1.

## Sintaxis

```
pwsh[.exe] [-Login] [[-File] <filePath> [args]]
    [-Command { - | <script-block> [-args <arg-array>] | <string> [<CommandParameters>] }]
    [-CommandWithArgs <string> [<CommandParameters>]]
    [-ConfigurationName <string>] [-ConfigurationFile <filePath>] [-CustomPipeName <string>]
    [-EncodedCommand <Base64>] [-ExecutionPolicy <ExecutionPolicy>]
    [-InputFormat {Text | XML}] [-OutputFormat {Text | XML}]
    [-Interactive] [-MTA] [-STA] [-NoExit] [-NoLogo] [-NonInteractive] [-NoProfile]
    [-NoProfileLoadTime] [-SettingsFile <filePath>] [-SSHServerMode]
    [-Version] [-WindowStyle <style>] [-WorkingDirectory <directoryPath>]

PowerShell[.exe] [-PSConsoleFile <file> | -Version <version>]
    [-NoLogo] [-NoExit] [-Sta] [-Mta] [-NoProfile] [-NonInteractive]
    [-InputFormat {Text | XML}] [-OutputFormat {Text | XML}]
    [-WindowStyle <style>] [-EncodedCommand <Base64>]
    [-ConfigurationName <string>] [-File <filePath> <args>]
    [-ExecutionPolicy <ExecutionPolicy>] [-WorkingDirectory <directoryPath>]
    [-Command { - | <script-block> [-args <arg-array>] | <string> [<CommandParameters>] }]
```

## Parámetros

| Parámetro | Alias en pwsh | 5.1 | Función |
|---|---|---|---|
| `-File` | `-f` | sí | Ejecuta un `.ps1` (con `-`, lee la entrada estándar). Debe ir al final |
| `-Command` | `-c` | sí | Código como texto o bloque. El texto debe ir al final |
| `-CommandWithArgs` | `-cwa` | no | Código más argumentos que llegan en `$args` |
| `-EncodedCommand` | `-e`, `-ec` | sí | Código en base64 (UTF-16LE) |
| `-ExecutionPolicy` | `-ex`, `-ep` | sí | Política solo para esa sesión |
| `-NoProfile` | `-nop` | sí | Sin perfiles |
| `-NonInteractive` | `-noni` | sí | Sin preguntas |
| `-NoExit` | `-noe` | sí | No cerrar al terminar |
| `-NoLogo` | `-nol` | sí | Sin aviso inicial |
| `-NoProfileLoadTime` | | no | Oculta el tiempo de carga del perfil |
| `-InputFormat` | `-inp`, `-if` | sí | `Text` o `XML` |
| `-OutputFormat` | `-o`, `-of` | sí | `Text` o `XML` |
| `-WindowStyle` | `-w` | sí | `Normal`, `Minimized`, `Maximized`, `Hidden` |
| `-WorkingDirectory` | `-wd` | sí | Carpeta inicial |
| `-ConfigurationName` | `-config` | sí | Punto de conexión registrado |
| `-ConfigurationFile` | | no | Archivo `.pssc` de sesión |
| `-SettingsFile` | `-settings` | no | `powershell.config.json` alternativo |
| `-CustomPipeName` | | no | Nombre de canalización para depuración |
| `-Interactive` | `-i` | no | Fuerza el modo interactivo |
| `-Login` | `-l` | no | Shell de inicio (Linux y macOS) |
| `-SSHServerMode` | `-sshs` | no | Subsistema SSH |
| `-MTA`, `-STA` | | sí | Apartamento de hilos |
| `-Version` | `-v` | sí | pwsh: muestra la versión. 5.1: arranca esa versión |
| `-PSConsoleFile` | | solo 5.1 | Archivo de consola |
| `-Help`, `-?`, `/?` | | sí | Ayuda |

## Códigos de salida

| Modo | Resultado |
|---|---|
| `-File` | 0 al terminar con normalidad; el número de `exit n`; 1 ante un error que termina el script |
| `-Command` | 0 si `$?` es verdadero, 1 si no; un código distinto de un ejecutable se reduce a 1 |

Para conservar el código: `-Command "...; exit $LASTEXITCODE"`.

## Detalles

- Los argumentos de `-File` llegan como texto literal: no se pueden pasar arreglos.
- Interruptor con valor: `-All:$false` (pwsh; 5.1 no lo admite con `-File`).
- En Windows, `-File` solo acepta `.ps1`.
- Desde PowerShell, `-Command { }` devuelve objetos deserializados; desde otros shells, texto.
