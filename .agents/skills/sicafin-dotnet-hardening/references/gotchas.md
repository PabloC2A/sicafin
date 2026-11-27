# Gotchas Verificados de SICAFIN (.NET 10 / SQLite / Avalonia / PowerShell)

Compendio de hallazgos verificados en el código y CI del repositorio para evitar falsos diagnósticos y bucles (`MAX_RETRIES = 2`).

## 1. xunit.v3 bajo Microsoft Testing Platform (MTP)
- `global.json` fija `"runner": "Microsoft.Testing.Platform"`.
- Las opciones propias de MTP van después de `--` al invocar `dotnet test`:
  - Filtrar historia: `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=U-01"`
  - Excluir carga sostenida (`VentanillaConcurrentePruebas`): `dotnet test --project tests/SICAFIN.Pruebas -- --filter-not-trait "Categoria=Carga"`
- No usar `--filter` clásico de VSTest: MTP lo rechaza o ignora según el argumento.

## 2. Cobertura con `dotnet-coverage 18.12.0` y XamlX (`0x01`)
- Avalonia XamlX genera nombres de métodos con caracteres de control (`[\x01-\x1F]`), `CompiledAvaloniaXaml.*`, `NamespaceInfo:*` y `________________`.
- Sin exclusiones explícitas en el archivo XML de configuración de `dotnet-coverage`, esos símbolos distorsionan métricas o rompen el análisis XML.
- Mantener exactamente las exclusiones de `.github/workflows/ci.yml`:
  - Módulos: incluir `.*\\SICAFIN\.[^\\]+\.dll$`, excluir `.*\\SICAFIN\.Pruebas\.dll$`.
  - Funciones: `^CompiledAvaloniaXaml\..*`, `^NamespaceInfo:.*`, `.*[\x01-\x1F].*`, `.*________________.*`.
  - Fuentes: `.*\.axaml$`, `.*\.g\.cs$`.

## 3. Windows PowerShell 5.1 vs `pwsh` 7 (`;` vs `&&`)
- Windows PowerShell 5.1 no soporta `&&` ni `||`, ni operadores ternarios `?:` ni `??`.
- Encadenar comandos nativos con `;` validando explícitamente `$LASTEXITCODE` tras cada llamada (o verificando `if ($LASTEXITCODE -ne 0)` antes de continuar).
- En scripts compartidos (`.ps1`), usar codificación ASCII pura (o UTF-8 con BOM) para evitar fallas de análisis en PowerShell 5.1.

## 4. Regexes de `ModuloComun.SanitizarDetalle`
- Ubicación: `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (probado en `tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs`).
- Debe neutralizar caracteres de control (`char.IsControl`), claves sensibles con comillas simples, dobles, sin cerrar o formato JSON (`{"Token":"..."}`), resúmenes `$argon2id$...` y literales hexadecimales `x'...'` / `X'...'` (con `RegexOptions.IgnoreCase`), truncando a `512` caracteres.
- Al extender palabras clave sensibles o formatos de log, mantener la cobertura sobre comillas sin cerrar y mayúsculas/minúsculas.

## 5. Ciclo de vida `Composicion.Dispose()` y `MainWindowViewModel`
- Ubicación: `src/SICAFIN.Escritorio/Composicion.cs` y `MainWindowViewModel.cs` (probado en `NavegacionPruebas.cs`).
- `Composicion.Dispose()` invoca `ModeloPrincipal.Dispose()` antes de `Canal.Dispose()`, y `MainWindowViewModel` desuscribe `CanalServicio.EstadoCambiado` de forma idempotente (`Interlocked.Exchange`).
- Toda actualización desde `EstadoCambiado` debe verificar `Volatile.Read(ref _liberado) == 0` y despachar vía `Dispatcher.UIThread.CheckAccess()` / `Dispatcher.UIThread.Post(...)` para no tocar controles tras el cierre.

## 6. `aud_incompatibilidad_rol` en pruebas de sesión (`SesionPruebas.cs`)
- `database/sqlite/03_disparadores.sql` ejecuta `trg_aud_usuario_rol__incompatible` (`BEFORE INSERT` y `BEFORE UPDATE` sobre `aud_usuario_rol`) contra `aud_incompatibilidad_rol` sembrada en `05_semilla.sql`.
- `CAJERO` es incompatible en vigencias solapadas con `CONTADOR`, `AUDITOR`, `SUPERVISOR`, `ADMINISTRADOR_SISTEMA`, `OFICIAL_CUMPLIMIENTO`, `OFICIAL_CREDITO` y `REPRESENTANTE_LEGAL`.
- Para probar múltiples roles en un mismo usuario sin violar segregación (por ejemplo en `SesionPruebas`), combinar roles compatibles en `05_semilla.sql` (como `CAJERO` + `SECRETARIO`).

## 7. Guardas de configuración en arranque (`ModuloComun` y `ServidorGrpc`)
- `Datos:Proteccion=Ninguna` lanza `InvalidOperationException` fuera de `IHostEnvironment.IsDevelopment()`.
- `ServidorGrpc` exige `Servidor:Certificado` (`Ruta` o `HuellaAlmacen`) con SAN DNS + IP LAN y prohíbe `ProteccionContrasenia=Ninguna` cuando `Datos:RutaBase` está configurado.
