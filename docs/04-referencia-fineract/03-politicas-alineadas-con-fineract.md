# 04.3 — Políticas alineadas con Apache Fineract

SICAFIN replica el comportamiento de Fineract «tal cual». Este documento fija las políticas en las que esa alineación es explícita, con la fuente en el código de Fineract (clon de 2026-10-09) y el lugar donde vive la regla en SICAFIN. Las reglas de SICAFIN que son distintas a propósito se listan en la sección 4, cada una con su razón.

---

## 1. Redondeo: HALF_EVEN (redondeo bancario)

### 1.1 Qué hace Fineract

Fineract no fija el modo en el código: lo toma de la configuración del tenant.

| Pieza | Dónde | Qué hace |
| :--- | :--- | :--- |
| Valor por defecto | `fineract-provider/src/main/resources/application.properties` | `fineract.tenant.config.rounding-mode=${FINERACT_CONFIG_ROUNDING_MODE:6}` |
| Conversión | `MoneyHelper.validateAndConvertRoundingMode` | `RoundingMode.valueOf(6)` = **HALF_EVEN** |
| Uso | `Money.of`, `TaxUtils.splitTax`, `SavingsAccountCharge.calculateWithdralFeeAmount`, `EndOfDayBalance` | Todo importe se redondea con `MoneyHelper.getRoundingMode()` |

HALF_EVEN manda el punto medio al dígito par: `0,125 → 0,12`, `0,135 → 0,14`, `0,145 → 0,14`. Compensa el sesgo acumulado de redondear siempre hacia arriba.

### 1.2 Qué hace SICAFIN

Un único lugar, `SICAFIN.Domain.Common.Redondeo` (`Redondeo.ADosDecimales`), con `MidpointRounding.ToEven`. Lo usan todos los cálculos que producen un importe o un porcentaje:

| Cálculo | Clase |
| :--- | :--- |
| Interés del período | `CalculadoraInteres.InteresPeriodo` |
| Comisión porcentual de un evento | `CargoCuentaAhorro.CalcularComisionPorEvento` |
| Impuesto / retención | `TramoImpuesto.CalcularImpuesto` |
| Cuota y tabla de amortización | `CalculadoraCredito` |
| Mora de una cuota | `Credito.MoraCuota` |
| Cobertura de garantías | `Credito`, `GarantiaCredito` |
| Provisión de cartera | `ProvisionCartera` |

| Valor | HALF_EVEN (SICAFIN y Fineract) | HALF_UP (antes) |
| :--- | :--- | :--- |
| 0,125 | 0,12 | 0,13 |
| 0,135 | 0,14 | 0,14 |
| 15,365 | 15,36 | 15,37 |
| 5,025 | 5,02 | 5,03 |

### 1.3 Lo que no es política de redondeo

- La comprobación `Math.Round(monto, 2) != monto` valida que una entrada no traiga más de dos decimales; no redondea nada.
- El reparto de excedentes de aportes trunca a centavos (`Math.Floor`) a propósito: nunca debe repartir más de lo disponible.

### 1.4 Cómo se cuida

- La prueba `RedondeoTests.ElCodigoDeNegocio_NoEligeUnModoDeRedondeoPropio` falla si en Domain, Application o Infrastructure reaparece `MidpointRounding` o un `Math.Round` con modo propio.
- En Fineract el modo se cambia por configuración del tenant; en SICAFIN es la constante `Redondeo.Modo`: cambiarlo es una decisión de producto, no un ajuste local.

---

## 2. Asientos manuales y reverso

Fuente en Fineract: `JournalEntryWritePlatformServiceImpl` (`createJournalEntry`, `revertJournalEntry`, `validateBusinessRulesForJournalEntries`, `validateGLAccountForTransaction`) y `AccountingProcessorHelperImpl.checkForBranchClosures`.

| # | Regla | Fineract | SICAFIN |
| :--- | :--- | :--- | :--- |
| 1 | La fecha no puede ser futura | `FUTURE_DATE` | `RegistrarAsientoManualHandler`, contra `IFechaOperativa.Hoy` |
| 2 | La fecha debe ser posterior al último cierre de la agencia (la fecha de cierre está incluida) | `ACCOUNTING_CLOSED` | `CandadoDeCierre`, compartido por los asientos automáticos, los manuales y los reversos |
| 3 | La cuenta no está desactivada y admite asientos manuales | `GL_ACCOUNT_DISABLED`, `GL_ACCOUNT_MANUAL_ENTRIES_NOT_PERMITTED` | `CuentaContable.Activa` y `CuentaContable.PermiteAsientoManual` |
| 4 | El asiento pertenece a una oficina | `officeId` obligatorio | `AsientoContable.SucursalId`; en el comando es opcional y, sin ella, se usa la matriz |
| 5 | Solo se reversan los asientos manuales | `findUnReversedManualJournalEntriesByTransactionId` (`manualEntry = true`) | `AsientoContable.EsManual`; el de una operación se corrige deshaciendo la operación |
| 6 | El reverso conserva la fecha del original | `revertJournalEntry` usa `journalEntry.getTransactionDate()` | `AsientoContable.Reversar` |
| 7 | El reverso se bloquea si el cierre es igual o posterior a esa fecha | `ACCOUNTING_CLOSED` | `ReversarAsientoHandler` |
| 8 | El reverso es un asiento manual sin reversar: se puede reversar a su vez | nace con `manualEntry = true` y `reversed = false` | `Reversar` no rechaza un asiento de reverso |

Los asientos que ya existían y no tienen agencia se toman de la matriz, la única oficina que había. El libro diario informa `EsManual` y `EsReversado` en cada línea (el `manualEntry` y el `reversed` de Fineract) para que la vista sepa qué se puede anular.

### 2.1 Cuentas contables

| Regla | Fineract | SICAFIN |
| :--- | :--- | :--- |
| Bandera por cuenta | `GLAccount.manualEntriesAllowed` | `CuentaContable.PermiteAsientoManual` (por omisión verdadera; se cambia con `ActualizarCuentaContable`) |
| Desactivar una cuenta | solo lo impide que esté asignada a un producto (`PRODUCT_MAPPING`); con asientos se puede | `DesactivarCuentaContableHandler`: solo lo impide un mapeo; con movimientos se puede |
| Reactivar | `disabled = false` en la actualización | `ReactivarCuentaContable` |

La bandera la consulta solo el asiento manual: los que generan las operaciones no pasan por ella. Para que un asiento a mano no descuadre el libro frente a las libretas, se apaga en las cuentas que mueven las operaciones (control de ahorros, fondos de caja); ninguna cuenta del plan sembrado viene apagada.

---

## 3. Cierre y retiro del socio (`closeClient`)

Fuente: `ClientWritePlatformServiceJpaRepositoryImpl.closeClient`. El cierre se rechaza si el socio tiene:

| Impedimento | Fineract | SICAFIN |
| :--- | :--- | :--- |
| Crédito abierto, por aprobar o por desembolsar | `isOpen`, `isPendingApproval`, `isAwaitingDisbursal` | `Activo`, `Solicitado`, `Aprobado` |
| Crédito con saldo a favor sin devolver | `isOverpaid` | `Credito.SaldoAFavor > 0` |
| Cuenta de ahorro activa, pendiente o aprobada | `isActive`, `isSubmittedAndPendingApproval`, `isApproved` | cuenta vigente; los estados pendiente y aprobada llegan con el flujo de aprobación de la fase 5 |

`ProductosAbiertosDelSocio` aplica la regla. Dos precisiones:

- Los depósitos a plazo fijo son cuentas de ahorro de un producto de plazo fijo, así que entran en la regla igual que en Fineract, donde también son `SavingsAccount`.
- Las cuentas de aportes cuentan como ahorro: el plan las modela como cuenta de ahorros con términos (fase 8) y su saldo es del socio.
- El retiro voluntario termina la membresía igual que el cierre, así que tiene la misma salvaguarda; sin ella se esquivaría la regla retirando al socio en lugar de cerrarlo. En Fineract «retirar» (`withdrawClient`) solo existe para solicitudes pendientes de activar.

---

## 4. Diferencias que se conservan

| Diferencia | Razón |
| :--- | :--- |
| El motivo del reverso es obligatorio (en Fineract el comentario es opcional) | Regla previa del dominio: el motivo queda en el detalle del asiento de reverso y es lo único que explica por qué se anuló lo que la contabilidad inmutable no permite editar (`docs/01-arquitectura/03-servicios-transversales.md`, 3.2) |
| El asiento exige que el período contable esté abierto | El período mensual no existe en Fineract; es el candado del cierre de mes heredado del legacy y rige también a los asientos automáticos |
| Los asientos manuales solo admiten cuentas de detalle (posteables) | El plan de cuentas distingue agrupadoras y de detalle; Fineract lo respeta al actualizar, al borrar y al configurar impuestos, pero no lo comprueba al asentar. SICAFIN conserva la regla del plan |
| Una partida en cero se rechaza | El modelo Debe/Haber no dice a qué lado pertenece una línea en cero; Fineract la admite porque lleva los débitos y los créditos en listas separadas |
| El asiento automático rechaza una cuenta desactivada | Fineract solo lo comprueba en el asiento manual; aquí «sin asiento no hay movimiento», y por eso desactivar revisa todos los mapeos (producto, actividad, operación, cargo e impuesto) |

---

## 5. Pendiente

- `undoTransaction` y ajuste de movimientos de ahorro (fase 5). Hasta entonces un asiento de operación no tiene vía de corrección.
- Los estados de ahorro pendiente de aprobación y aprobada entran en la regla del socio cuando existan (fase 5).

---

## 6. Pendiente en la presentación

Detalle por pantalla en `docs/desktop-pendientes-fase1.md`, sección 6: cuota estimada con `CalculadoraCredito`, agencia y bandera en las pantallas contables, reverso solo de asientos manuales y mensajes del cierre de socio.
