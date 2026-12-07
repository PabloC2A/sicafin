# PowerShell 7.7.0 en Windows 11

Resumen propio de la documentación de Microsoft (CC BY 4.0) y del repositorio PowerShell (MIT), revisado el 2026-12-04. «Local» indica comprobado en un Windows 11 compilación 26300.

## Estado de la documentación

- `v7.7.0` es versión estable desde el 2026-11-10, sobre .NET 11.
- Las páginas «What's New in 7.7» y «Support Lifecycle» todavía hablan de vista previa y no incluyen los cambios de `rc.1` ni de la versión final.

## Instalación

- Desde 7.7.0 **no hay paquete MSI**: WinGet instala MSIX. También hay ZIP (x64, x86, arm64) y herramienta global de .NET.

```powershell
winget install --id Microsoft.PowerShell --source winget
```

- Convive con Windows PowerShell 5.1: `pwsh.exe` no es `powershell.exe`.
- Local: `$PSHOME` queda bajo `C:\Program Files\WindowsApps\...`.

### Límites de MSIX

- No se puede escribir en `$PSHOME`: ni perfiles para todos los usuarios, ni `Set-ExecutionPolicy -Scope LocalMachine`, `Update-Help -Scope AllUsers`, `Enable-ExperimentalFeature -Scope AllUsers` o `Register-PSSessionConfiguration`.
- No admite sesiones remotas entrantes por WSMan.
- Para eso, usar el ZIP.

## Cambios que rompen en 7.7

- `New-Guid` genera **UUID versión 7** (ordenable por tiempo), no 4. Para uno aleatorio: `[guid]::NewGuid()`. Local: confirmado.
- `Format-Table`, `Format-List`, `Format-Custom`: `-Property` no admite nulo ni vacío.
- Argumentos vacíos lanzan `System.ArgumentException`.
- `Where-Object` respeta `-<Operador>:$false`.
- CSV: `-NoTypeInformation` es obsoleto sin efecto; `-Append` y `-NoHeader` se excluyen.
- Desde `rc.1`: `Test-Json` exige `-FetchExternalReference` para resolver esquemas externos; más protecciones en modo de lenguaje restringido; se **eliminó el aviso de actualizaciones** (aunque sigue `about_Update_Notifications`).
- Versión final: aviso al usar catálogos de archivos con SHA-1.

## Novedades

- `New-TemporaryDirectory` (local: existe).
- `Join-Path -Extension`.
- `-ExcludeProperty` en los cmdlets `Format-*`.
- `$PSApplicationOutputEncoding`: codificación para leer la salida de ejecutables.
- `Get-AuthenticodeSignature` añade `SubjectAlternativeName`.
- Muchas correcciones de `-Parametro:$false`.

## Heredado de 7.6 que afecta a scripts

- El módulo `ThreadJob` pasa a `Microsoft.PowerShell.ThreadJob`.
- `Join-Path -ChildPath` acepta varios valores.
- `WildcardPattern.Escape` escapa bien los acentos graves.
- `Register-ArgumentCompleter -NativeFallback`, `Get-Command -ExcludeModule`, `Get-Clipboard -Delimiter`.

## Módulos y funciones experimentales (local)

- PSReadLine 2.4.5, ThreadJob 2.2.0, PSResourceGet 1.3.1.
- Experimentales, desactivadas: `PSLoadAssemblyFromNativeCode`, `PSProfileDSCResource`, `PSSerializeJSONLongEnumAsNumber`. No usarlas en producción.

## Soporte

7.6 es la versión LTS (hasta el 2028-11-14). El fin de soporte de 7.7 no figura aún en la documentación; 7.4 y 7.5 terminaron el 2026-11-10.
