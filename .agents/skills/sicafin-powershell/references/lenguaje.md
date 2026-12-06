# Comportamiento del lenguaje

Resumen propio de los temas `about_` y de las páginas de seguridad (vista 7.7). Artículo: `https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_<tema>?view=powershell-7.7`.

Índice: errores · ejecutables · comillas · codificación · pwsh · perfiles y política · compatibilidad · seguridad

## Errores

| Tipo | Origen | Efecto | `catch` |
|---|---|---|---|
| No terminante | `Write-Error`, fallo por elemento | Sigue | No, salvo escalado |
| Termina la sentencia | Excepción de .NET, comando inexistente, enlace de parámetros | Sigue en la siguiente | Sí |
| Termina el script | `throw`, error de sintaxis, `-ErrorAction Stop` en contextos no avanzados | Desenrolla la pila | Sí |

- `-ErrorAction` no suprime los que terminan la sentencia; `$ErrorActionPreference` sí puede.
- `$?` indica si lo último tuvo éxito; `$Error` guarda el historial.

## Ejecutables nativos

- Por defecto un código distinto de cero **no** lanza error (local: el script sigue con `$ErrorActionPreference = 'Stop'`).
- `$PSNativeCommandUseErrorActionPreference = $true` los convierte en errores (local: `NativeCommandExitException`). Ojo con `robocopy`, que usa códigos distintos de cero sin fallar.
- `$PSNativeCommandArgumentPassing` en Windows es `Windows`: pasa en modo heredado a `cmd.exe`, `.bat`, `.cmd`, `.js`, `.vbs` y `.wsf`.
- `--%` deja de interpretar hasta el fin de línea o `|`; solo expande `%VAR%` y no permite redirecciones.
- Argumentos a archivos por lotes llegan como texto a `cmd.exe`: no pasarles datos no confiables.
- Desde 7.4, redirigir o canalizar la salida de un ejecutable conserva los bytes.

## Comillas y análisis

- Comillas dobles expanden `$variable` y `$(...)`; simples son literales.
- Escape con acento grave. Here-strings: `@"..."@` y `@'...'@`, con el cierre al inicio de línea.
- Hay modo expresión y modo argumento: `&` ejecuta una ruta o variable con comando.
- Para muchos parámetros, splatting: `Get-Item @parametros`.

## Codificación

- Salida por defecto: `utf8NoBOM` (local: `Out-File` sin BOM, fin de línea CRLF).
- `-Encoding`: `utf8`, `utf8BOM`, `utf8NoBOM`, `ascii`, `ansi`, `oem`, `unicode`, `utf32`, página de códigos.
- `$OutputEncoding` rige lo enviado a ejecutables; la lectura usa `[Console]::OutputEncoding` o `$PSApplicationOutputEncoding` (`wsl.exe` emite UTF-16, `winget.exe` UTF-8).
- Windows PowerShell 5.1 usa otras codificaciones: declararla si el archivo se comparte.

## pwsh desde otro proceso

```powershell
pwsh -NoProfile -NonInteractive -File .\script.ps1
```

- Local: `-File` sale con **0** aunque un ejecutable interno fallara, si no hay `exit`.
- Local: `-Command "cmd /c exit 7"` sale con **1**, no con 7.
- `-EncodedCommand` recibe base64; `-WorkingDirectory` fija la carpeta; `-CommandWithArgs` pasa argumentos al comando.
- La salida capturada puede traer colores ANSI: `$PSStyle.OutputRendering = 'PlainText'` o `NO_COLOR`.

## Perfiles y política de ejecución

- Orden de perfiles: todos los usuarios y hosts, todos y host actual, usuario y todos los hosts, usuario y host actual. El del usuario actual está en `$HOME\Documents\PowerShell\`. VS Code tiene los suyos.
- La política solo existe en Windows. Precedencia: `MachinePolicy`, `UserPolicy` (directiva de grupo), `Process`, `CurrentUser`, `LocalMachine`.
- Es una medida de protección, no una frontera de seguridad.
- `Unblock-File` quita la marca de archivo descargado: solo tras revisarlo.

## Compatibilidad con Windows PowerShell

`Import-Module -UseWindowsPowerShell` requiere 5.1, funciona solo en local, devuelve objetos serializados (no vivos) y comparte una sola sesión.

## Seguridad

- Inyección: sin `Invoke-Expression`; parámetros tipados; escapar con `[System.Management.Automation.Language.CodeGeneration]` si hay que generar código.
- Microsoft no recomienda `SecureString` en desarrollo nuevo; preferir certificados o autenticación de Windows.
- Registro de módulos y de bloques de script en `Microsoft-Windows-PowerShell/Operational`.
- AMSI inspecciona los bloques de script y las llamadas a .NET.
- App Control for Business o AppLocker pueden forzar el modo de lenguaje restringido.
