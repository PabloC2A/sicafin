# SCRUM-83 · SD-C1 Contabilizar una transacción

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 3 · 5 · Highest |

## Objetivo

Secuencia común: la matriz contable decide las cuentas, el asiento se aprueba en la misma unidad de trabajo y la transacción se confirma con él.

Para conciliar la contabilización automática con las reglas de sesión activa (`__actor_sesion_*`), origen automático reservado al usuario técnico (`trg_con_asiento_contable__origen_automatico_sistema`) y separación de funciones en asientos manuales (`R-05`), `Contabilizar` ejecuta la creación y aprobación del asiento `AUTOMATICO` dentro de la **misma transacción `BEGIN IMMEDIATE … COMMIT`** de `IUnidadDeTrabajo`, conmutando temporalmente el contexto de sesión `ctx_sesion()` a la sesión técnica interna de `sistema` (`01920000-0000-7000-8000-000000000001`, usuario `4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`) mediante `ISesion` / `SesionActual.AmbitoSistema()` protegido en un bloque `try … finally` que restablece incondicionalmente la sesión del usuario humano que invocó la operación (por ejemplo, el cajero):

1. Con la sesión humana activa (`ctx_sesion() = ses_usuario`), el caso de uso inicia la unidad de trabajo y construye la transacción de tesorería con `registrado_por = sesion.UsuarioId`.
2. Dentro de `using var _ = sesion.AmbitoSistema()` (exclusivamente interno en `SICAFIN.Servicio`, nunca aceptado por gRPC), `ctx_sesion()` cambia a la sesión técnica de `sistema`; `GeneradorAsientos` inserta `con_asiento_contable` (`estado = 'BORRADOR'`, `origen = 'AUTOMATICO'`, `elaborado_por = USUARIO_SISTEMA`), inserta sus líneas cuadradas en `con_asiento_detalle` y aprueba el asiento (`estado = 'APROBADO'`, `aprobado_por = USUARIO_SISTEMA`).
3. Al salir del ámbito (`finally`), `ctx_sesion()` se restablece obligatoriamente a `ses_usuario` incluso ante error o rechazo de la base.
4. Bajo la sesión humana restablecida, se inserta `tes_transaccion` vinculada al asiento (`asiento_id = asiento.Id`, `registrado_por = sesion.UsuarioId`) y los movimientos operativos asociados (ahorro, cartera, inversión), y se ejecuta `COMMIT` atómico. De este modo la bitácora atribuye el asiento automático a `sistema` y la transacción operativa al cajero, sin romper `R-05` ni los disparadores de actor.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Aplicacion/Comun/Contabilizar.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable` e incluye detalle `con_asiento_detalle` como parte del agregado) · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Comun/ContabilizarPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-83/CA-n")]`. Dado que `SCRUM-83` pertenece al Sprint 3 y precede a `SCRUM-50` (Sprint 4), esta unidad crea `AsientoContable`, `Transaccion`, sus repositorios y sus pruebas de dominio para garantizar compilación y verificación autónomas.

- **CA-1.** En la unidad del comando, insertar asiento BORRADOR y partidas, aprobar bajo sesión técnica, restaurar la sesión anterior e insertar la transacción vinculada antes de sus efectos. Se confirma el conjunto y el resultado del comando, con v_tes_no_contabilizadas vacía.
- **CA-2.** Si no cuadra o el período está cerrado, no se graba nada y el bloque `finally` restablece igualmente `ctx_sesion()` a la sesión humana original antes de revertir la unidad de trabajo.
- **CA-3.** Con un usuario humano (cajero) en sesión activa, `Contabilizar` conmuta temporalmente `ctx_sesion()` a la sesión técnica interna de `sistema` únicamente durante el alta y aprobación del asiento (`origen = 'AUTOMATICO'`, `elaborado_por = aprobado_por = 4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`), restablece la sesión del cajero en `finally` y persiste `tes_transaccion` bajo la sesión del cajero (`registrado_por = cajero`), todo en una única transacción `BEGIN IMMEDIATE … COMMIT`.
- **CA-4.** Prueba de integración de extremo a extremo en `ContabilizarPruebas.cs`: un cajero autenticado registra un depósito → se aprueba el asiento `AUTOMATICO` de `sistema` vinculado por `asiento_id` en la misma unidad de trabajo → `tes_transaccion.registrado_por` es el cajero, `v_tes_no_contabilizadas` y `v_aud_cadena_rota` quedan vacías, y `aud_bitacora_auditoria` atribuye `con_asiento_contable` a la sesión técnica de `sistema` y `tes_transaccion` a la sesión del cajero.

## Depende de o invoca

U-01, SCRUM-80, SCRUM-81, SCRUM-37, U-02
