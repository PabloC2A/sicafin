# Procedimiento de respaldo cifrado, rotación de clave y prueba de restauración

Guía operativa para respaldar, verificar, rotar la clave de cifrado y restaurar `caja.db` en otro equipo (`SCRUM-87`, `SCRUM-139`, `SCRUM-140`, `ADR-031`, `DEC-98`).

## 1. Alcance e invariantes

- **Cifrado obligatorio:** todas las copias salen cifradas mediante `SqliteConnection.BackupDatabase` con `cipher=sqlcipher&legacy=4` (`SQLite3 Multiple Ciphers`), sin archivos intermedios en texto plano ni copia de la clave dentro del respaldo.
- **Ventana RPO (`DEC-98`):** el servicio exige un respaldo cifrado verificado dentro de los últimos `30` minutos para autorizar migraciones o rotaciones de clave.
- **Retención normativa (`DEC-69`, `SCRUM-87/CA-6`):** la información contable y de prevención de lavado se conserva `10` años en soporte físico y `15` años en soporte digital (`aud_politica_retencion`); los registros protegidos no se eliminan cuando existe investigación, reclamo o litigio abierto.
- **Sin nube en V1:** las copias se guardan en medio físico externo y en otro equipo autorizado de la red local (LAN), nunca mediante carpetas compartidas SMB sobre la base activa.

## 2. Custodia de la clave en dos custodios (`SICAFIN-K1:`)

1. La clave operativa de `SICAFIN.Servicio` permanece protegida en `Datos:ClaveBase` con Windows DPAPI (`DataProtectionScope.CurrentUser`) bajo la cuenta dedicada `sicafin-srv` (`LoadUserProfile = true`).
2. Para contingencias y restauración en un equipo alterno, la clave de recuperación se divide en **dos custodios distintos** mediante partición XOR criptográfica (`RespaldoBase.PartirClaveEnDosCustodios`).
3. Cada custodio recibe exclusivamente un fragmento con el prefijo versionado `SICAFIN-K1:`; ningún fragmento revela la clave ni su resumen criptográfico por separado.
4. En una restauración de emergencia, ambos custodios entregan sus fragmentos y el administrador reconstruye la clave mediante `RespaldoBase.ReconstruirClaveDesdeCustodios`, que valida automáticamente la integridad con SHA-256 en tiempo constante.

## 3. Verificación de cabecera cifrada y huella SHA-256

Antes de aceptar cualquier respaldo (`RespaldoBase.GenerarCopia` y `RespaldoBase.VerificarCopia`):

1. **Cabecera sin texto plano:** se leen los primeros `16` bytes del archivo con `FileStream` y se comprueba que **no** inicien con la firma `SQLite format 3`.
2. **Huella SHA-256:** se calcula el resumen SHA-256 en minúsculas y se compara con la huella registrada al emitir el respaldo.
3. **Contenido y clave:** se abre el respaldo en solo lectura y se comprueba que `PRAGMA integrity_check` devuelve `ok`, `PRAGMA foreign_key_check` y `v_aud_cadena_rota` no devuelven filas y la versión de esquema es válida. Se confirma también que una clave distinta no abre la copia.
4. **Vigencia:** además de la ventana de tiempo, se exige que el SHA-256 coincida con el registrado y se vuelve a comprobar el contenido. Una cabecera cifrada y un archivo presente no bastan.

## 4. Procedimiento paso a paso de restauración en equipo alterno (`SCRUM-87/CA-1`)

1. Detener el servicio `SICAFIN` y cerrar todas las herramientas externas que usen la base. La fábrica usa el archivo auxiliar `caja.db.sicafin.lease` para coordinar sus conexiones con el mantenimiento. No borrar ese archivo para forzar acceso: el bloqueo lo mantiene Windows mientras el proceso tiene un descriptor abierto. Si no se adquiere exclusión o SQLite no confirma el checkpoint, la restauración no reemplaza la base activa. Si la base original no abre, conservarla y usar un destino alterno controlado.
2. En el equipo alterno, configurar la clave de la base (desde DPAPI de `sicafin-srv` o reconstruida desde los dos custodios `SICAFIN-K1:`).
3. Ejecutar `IRespaldoBase.VerificarCopia(rutaRespaldo, huellaEsperada)` para comprobar cabecera cifrada, SHA-256, integridad, llaves foráneas, cadena de bitácora y rechazo de clave incorrecta.
4. Ejecutar `IRespaldoBase.Restaurar(rutaRespaldo, huellaEsperada)`:
   - El sistema trabaja sobre una imagen temporal, cifrada y autónoma. Verifica la huella de esa misma imagen y la usa para restaurar; no incorpora archivos auxiliares del medio de origen.
- El procedimiento requiere espacio libre para una copia cifrada del respaldo y para la base temporal de restauración. No usar la base activa ni sus rutas operativas como destino del respaldo.
- El sistema comprueba `PRAGMA wal_checkpoint(TRUNCATE);` antes de reemplazar una base existente. SQLite gestiona los archivos auxiliares `-wal` y `-shm` de la base.
   - Copia mediante `SqliteConnection.BackupDatabase` hacia un archivo temporal cifrado, valida integridad y realiza el reemplazo atómico con respaldo `.restore.bak` ante fallos.
5. Verificar el arranque (`FabricaConexiones.VerificarArranque() == Operativo`), `PRAGMA user_version` y que la consulta `SELECT count(*) FROM v_aud_cadena_rota;` devuelva `0`.
6. Si el equipo alterno tiene una versión de esquema anterior (`Restringido`), ejecutar `IActualizadorBase.AplicarMigraciones(versionObjetivo)` solo después de confirmar un respaldo vigente (`IRespaldoBase.HayRespaldoVigente()`).

## 5. Rotación de clave y recuperación al reiniciar (`PRAGMA rekey`, `ADR-031`)

La ruta con persistencia de configuración recupera una interrupción del proceso sin volver a cifrar la base durante el arranque. Requiere Windows, la misma identidad que usa DPAPI `CurrentUser`, una copia cifrada verificada y una configuración JSON que aporte la clave efectiva.

1. Conservar un respaldo cifrado verificado antes de rotar.
2. La rotación adquiere exclusión, publica el registro protegido `caja.db.sicafin.rotacion-pendiente.dpapi` antes de cambiar la clave y guarda el JSON mediante sustitución atómica. El registro se retira cuando la configuración y la clave quedan verificadas.
3. Si el proceso se interrumpe, no borrar el registro ni volver a rotar. El siguiente arranque prueba las claves en modo de solo lectura. Si exactamente una abre y la base pasa la verificación de integridad, concilia el JSON con esa clave; no vuelve a ejecutar `rekey`.
4. Si el registro no se puede autenticar, la ruta o fuente del JSON no coincide, o la comprobación no identifica una sola clave válida, el arranque se detiene. Conservar la base y el registro para diagnóstico. Una anulación en memoria, en variables de entorno o por línea de comandos no se atribuye a un JSON anterior.

No editar ni reemplazar el JSON o los archivos de la base con herramientas externas mientras se ejecuta la rotación o la recuperación. La exclusión de SICAFIN coordina sus propias aperturas; no es un bloqueo para editores externos.

Las pruebas locales terminan procesos hijos antes y después de `rekey` sobre copias sintéticas. No acreditan recuperación tras un corte eléctrico ni sustituyen el ensayo operativo autorizado.

## 6. Verificación automatizada en repositorio

Ejecutar la suite de pruebas reales sobre copias cifradas con SQLite3 Multiple Ciphers:

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=SCRUM-87"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=SCRUM-140"
```

## 7. Verificación externa de emergencia (`PEN-96`)

Queda abierta la comprobación manual periódica con un binario CLI externo comunitario de **SQLCipher 4.x** en equipo alterno aislado (`PEN-96`):

1. No instalar ni ejecutar binarios CLI no verificados dentro del servidor productivo; realizar la comprobación únicamente sobre una copia de prueba fuera de producción.
2. Abrir la copia exportada pasando la clave cruda de `256` bits (`PRAGMA key = "x'...'"` o la clave derivada según corresponda al perfil `cipher=sqlcipher&legacy=4`) en modo SQLCipher 4 (`PRAGMA cipher_compatibility = 4;`).
3. Confirmar lectura de `PRAGMA integrity_check;`, `PRAGMA user_version;` y `SELECT count(*) FROM aud_bitacora_auditoria;`, destruyendo de forma segura la copia temporal y las variables de clave al concluir.

## 8. Registro de ejecuciones de prueba (`SCRUM-87` CA-1 a CA-4)

| Hito | Criterio | Fecha (UTC) | Resultado | Observaciones |
|---|---|---|---|---|
| Cierre Sprint 4 (suite cifrada automatizada) | `SCRUM-87/CA-1`, `CA-5`, `CA-6`, `CA-7` | Pendiente de registro en CI | Pendiente | Ejecutar `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=SCRUM-87"` |
| Ventanilla integrada (depósito, retiro y cierre de turno) | `SCRUM-87/CA-2` | Pendiente | Pendiente | Repetir `Criterio=SCRUM-87/CA-1` con datos de ventanilla |
| Sellado de bitácora y cuadre contable | `SCRUM-87/CA-3` | Pendiente | Pendiente | Verificar `v_aud_cadena_rota` vacía y cuadre de auxiliares |
| Piloto en caja real (`SCRUM-88`) | `SCRUM-87/CA-4` | Pendiente | Pendiente | Repetir en equipo alterno y registrar evidencia `PEN-96` |
