# SCRUM-85 · SD-C3 Verificar límites normativos

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 4 · 2 · High |

## Objetivo

Verificar los límites normativos y prudenciales leyendo obligatoriamente los valores vigentes desde `reg_parametro_normativo` (`v_reg_parametro_vigente`, `vigente_hasta IS NULL`) por código exacto, sin constantes ni umbrales fijos en el código: `PCT_AHO_SOCIO` sobre depósitos por socio, `PCT_CRED_SOCIO` sobre activos por deudor, `PCT_ACT_FIJO` en activos fijos sobre activo total, `TOPE_ACTIVOS` por grupo de caja y `UMBRAL_RESU` (con `DIAS_ACUMULADO_UMBRAL` y `TOPE_RESU_INCLUSIVO`) sobre el saldo de la cuenta del socio y los créditos a su favor en la ventana vigente (JPRF Art. 316 num. 6; Ley de Lavado Art. 58; DEC-42): la operación que llevaría el saldo o los créditos acumulados a `UMBRAL_RESU` se rechaza y genera la alerta `RECHAZO_TOPE_RESU` para el oficial de cumplimiento.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **crea**
- `src/SICAFIN.Aplicacion/Comun/VerificarLimites.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Comun/VerificarLimitesPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-85/CA-n")]`.

- **CA-1.** Validaciones dentro de BEGIN IMMEDIATE, sin condiciones de carrera.
- **CA-2.** Al llegar al 90 % de un límite el sistema alerta al representante legal y al oficial de cumplimiento sin bloquear; al pasarlo, bloquea la operación con mensaje (RF-27, HU021).
- **CA-3.** Todos los límites se leen exclusivamente de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, `vigente_hasta IS NULL`) por código (`TOPE_ACTIVOS`, `PCT_AHO_SOCIO`, `PCT_CRED_SOCIO`, `PCT_ACT_FIJO`, `UMBRAL_RESU`, `DIAS_ACUMULADO_UMBRAL`, `TOPE_RESU_INCLUSIVO`) vía `IParametrosVigentes`, prohibiendo constantes numéricas fijas en el código: activos ≤ `TOPE_ACTIVOS`, ahorro por socio ≤ `PCT_AHO_SOCIO` de los depósitos, crédito por socio ≤ `PCT_CRED_SOCIO` de los activos, activos fijos ≤ `PCT_ACT_FIJO` de los activos y una sola oficina.
- **CA-4.** Tope del RESU (`ValidadorLimites.verificarTopeResu`, con `v_pla_tope_resu`): con datos semilla de prueba donde `UMBRAL_RESU` = USD 10.000, `DIAS_ACUMULADO_UMBRAL` = 30 días y `TOPE_RESU_INCLUSIVO` = 1, un depósito que deja el saldo en USD 9.999,99 se registra; uno que lo deja en USD 10.000,00 se rechaza; con depósitos de USD 6.000 y USD 3.000 y un retiro de USD 5.000 dentro de la ventana vigente, los créditos a favor del socio suman USD 9.000 y el último depósito se registra, y otro depósito de USD 1.000 en la ventana los lleva a `UMBRAL_RESU` y se rechaza aunque el saldo sea menor; los débitos no suman; un crédito fuera de `DIAS_ACUMULADO_UMBRAL` ya no cuenta.
- **CA-5.** El rechazo por `UMBRAL_RESU` no crea transacción ni comprobante y deja la alerta `PENDIENTE` con la señal `RECHAZO_TOPE_RESU`, el motivo y el oficial de cumplimiento vigente.
- **CA-6.** Cambiar cualquiera de los parámetros (`TOPE_ACTIVOS`, `PCT_AHO_SOCIO`, `PCT_CRED_SOCIO`, `PCT_ACT_FIJO` o `UMBRAL_RESU`) cerrando `vigente_hasta` e insertando una nueva versión vigente en `reg_parametro_normativo` cambia inmediatamente el comportamiento de alerta y bloqueo sin tocar el código fuente.

## Depende de o invoca

U-01, SCRUM-83
