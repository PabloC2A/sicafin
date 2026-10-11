# 04.3 — Políticas alineadas con Apache Fineract

SICAFIN replica el comportamiento de Fineract «tal cual». Este documento fija las políticas en las que esa alineación es explícita, con la fuente en el código de Fineract (clon de 2026-10-09) y el lugar donde vive la regla en SICAFIN. Las reglas de SICAFIN que son distintas a propósito se listan en la sección 5, cada una con su razón.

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

## 4. Producto de ahorro (`SavingsProduct`)

Fuente en Fineract: `SavingsProduct`, `SavingsProductDataValidator`, `SavingsProductAssembler`,
`SavingsProductWritePlatformServiceJpaRepositoryImpl` y, para la foto en la cuenta, `SavingsAccountAssembler` y
`SavingsAccount` (líneas 398-460, 1887 y 3160).

### 4.1 Datos y términos

| Fineract | Regla | SICAFIN |
| :--- | :--- | :--- |
| `name` | obligatorio, ≤100, único | `ProductoAhorro.Nombre` |
| `shortName` | obligatorio, ≤4, único | `NombreCorto`: se guarda en mayúsculas y la unicidad no distingue mayúsculas |
| `description` | ≤500 | `Descripcion` |
| `nominalAnnualInterestRate` | ≥0 | `TasaInteresAnual` (ver sección 5) |
| `interestCompoundingPeriodType` | diaria, mensual, trimestral, semestral, anual | `TerminosAhorro.Capitalizacion` (mismos valores numéricos) |
| `interestPostingPeriodType` | diario, mensual, trimestral, semestral, anual y cuatro de aniversario | `TerminosAhorro.Abono` |
| `interestCalculationType` | saldo diario o saldo promedio diario | `TerminosAhorro.MetodoSaldo` |
| `interestCalculationDaysInYearType` | 360 o 365 | `TerminosAhorro.DiasDelAnio`: 360, 364 o 365 |
| `minRequiredOpeningBalance` | ≥0 | `TerminosAhorro.SaldoMinimoApertura` (columna y campo del producto de siempre) |
| `lockinPeriodFrequency` y `lockinPeriodFrequencyType` | ≥0 y días, semanas, meses, años; van juntos; frecuencia en cero = sin bloqueo | `BloqueoFrecuencia` y `BloqueoUnidad` |
| `withdrawalFeeForTransfers` | booleano | `ComisionRetiroEnTransferencias` |
| `allowOverdraft`, `overdraftLimit`, `nominalAnnualInterestRateOverdraft`, `minOverdraftForInterestCalculation` | ≥0; sin permiso se limpian; apagado por defecto | `PermiteSobregiro`, `LimiteSobregiro`, `TasaSobregiroAnual`, `SaldoMinimoInteresSobregiro` |
| `enforceMinRequiredBalance` y `minRequiredBalance` | booleano y ≥0 | `ExigeSaldoMinimo` y `SaldoMinimoRequerido` |
| `lienAllowed` y `maxAllowedLienLimit` | booleano y ≥0; con sobregiro, `overdraftLimit` ≤ `maxAllowedLienLimit` | `PermiteGravamen` y `LimiteGravamen` |
| `minBalanceForInterestCalculation` | ≥0 | `SaldoMinimoParaInteres` |
| `withHoldTax` y `taxGroup` | con retención el grupo es obligatorio; sin ella se limpia | `RetieneImpuesto` y `GrupoImpuestoId` (fase 2) |
| `isDormancyTrackingActive`, `daysToInactive`, `daysToDormancy`, `daysToEscheat` | con seguimiento los tres son >0 y crecientes; sin él se limpian | `InactividadAhorro` (`DiasAAbandono` es el `escheat`) |
| `charges` | cargos de ahorro | `Cargos` del producto (fase 3) |
| `accountingRule` | ninguna, caja, devengo | `TipoContabilidad`: solo caja (sin asiento no hay movimiento) |

La combinación de abono y capitalización no se restringe en la libreta: el producto de ahorro de Fineract no la valida y
la cuenta solo exige un tipo de abono reconocido (`SavingsAccount.validateInterestPostingAndCompoundingPeriodTypes`
comprueba que la clave exista, nunca que la capitalización esté en su lista). La actualización es parcial, como
`SavingsProduct.update`: un dato que no llega no cambia.

#### Depósitos (plazo fijo y programado)

Un producto que no es de ahorro a la vista sigue las reglas de `FixedDepositProduct`, no las de `SavingsProduct`
(`DepositProductDataValidator` rechaza como parámetros no soportados todo lo que no figura en
`DepositsApiConstants.DEPOSIT_PRODUCT_REQUEST_DATA_PARAMETERS`). `ProductoAhorro` las aplica cuando `Tipo` no es `Vista`
(`TerminosAhorro.ExigirAptoParaDeposito` y `ProductoAhorro.ValidarDeposito`):

| Regla de Fineract | En SICAFIN |
| :--- | :--- |
| No admite sobregiro, saldo mínimo requerido, gravamen, saldo mínimo para interés, comisión de retiro en transferencias ni seguimiento de inactividad | Se rechazan al crear y al actualizar. Sin esta regla, la fase 5 habría tenido que decidir un sobregiro en un plazo fijo |
| El abono no es diario y no es más corto que la capitalización (`FixedDepositProduct.validateInterestPostingAndCompoundingPeriodTypes`) | Mismo mapa: mensual admite capitalización diaria o mensual, trimestral hasta trimestral, y así hasta anual. Los de aniversario siguen a su período |
| La tasa nominal es obligatoria y mayor a cero si no hay tabla de tasas (`validateDomainRules`: `interest.chart.or.nominal.interest.rate.required`) | Tasa mayor a cero al crear, al actualizar y al cambiar la tasa. La tabla de tasas llega con la fase 7 |
| Admite bloqueo (`lockinPeriod`), días del año, capitalización, abono, método de saldo y retención | Se conservan |
| El monto del depósito va en `depositAmount`, `minDepositAmount` y `maxDepositAmount`, no en `minRequiredOpeningBalance` | `SaldoMinimoApertura` sigue haciendo de monto mínimo del plazo fijo hasta la fase 7 |

Un plazo fijo tampoco se abre como libreta: `AbrirCuentaAhorro` rechaza un producto de plazo fijo y `ConstituirDpf` rechaza
uno que no lo es. Antes lo impedía solo el filtro de la pantalla, así que una llamada directa abría una cuenta a la vista
con la tasa de un depósito.

### 4.2 La cuenta copia los términos

`SavingsAccountAssembler` toma de cada dato el que llegue en la solicitud y, si falta, el del producto; el resultado
queda en la cuenta. `CuentaAhorro.Terminos` es esa foto: `AbrirCuentaAhorroHandler` y `ConstituirDpfHandler` la copian del
producto y cambiar el producto después no la toca. La tasa pactada y la retención ya se copiaban de esta forma. Lo que
Fineract no copia —la inactividad y la contabilidad— se lee del producto, igual que aquí.

Lo que aún no existe es el **ajuste por cuenta en la solicitud**: en Fineract cada término de la cuenta puede venir
distinto del producto (tasa, capitalización, abono, bloqueo, sobregiro, saldo mínimo, gravamen) y
`validateAccountValuesWithProduct` exige que el límite de sobregiro de la cuenta no supere el del producto. SICAFIN abre
la cuenta en un solo paso con los términos del producto. Los ajustes llegan con el flujo solicitud → aprobación → activación
de la fase 5, porque es la aprobación la que revisa lo pactado; un ajuste sin esa revisión dejaría a una ventanilla fijar
tasa o sobregiro de una cuenta.

### 4.3 Rige desde

Los términos se guardan y se validan desde la fase 4. El depósito mínimo de apertura rige hoy; el bloqueo, el saldo mínimo
requerido, el sobregiro, el gravamen (retención de fondos: solo con gravamen permitido y hasta su límite), la comisión de
retiro en transferencias y la inactividad rigen con la cuenta de la fase 5; la capitalización, el abono, el método, los días
del año y el saldo mínimo para interés, con el motor de interés de la fase 6.

### 4.4 Qué se retiró

Fineract no tiene tramos de tasa por saldo en el ahorro (`SavingsProduct.applicableChart` devuelve nulo). Se retiraron
`AgregarTramoTasaAhorro`, `TramosTasa` y `TasaPara` y la migración elimina la tabla, con sus datos (decisión del
2026-10-11). Si el contraste con el legacy (fase 10) los necesita, vuelven entonces; el plazo fijo (fase 7) trae su propia
tabla de tasas por monto y plazo.

---
## 5. Diferencias que se conservan

| Diferencia | Razón |
| :--- | :--- |
| El motivo del reverso es obligatorio (en Fineract el comentario es opcional) | Regla previa del dominio: el motivo queda en el detalle del asiento de reverso y es lo único que explica por qué se anuló lo que la contabilidad inmutable no permite editar (`docs/01-arquitectura/03-servicios-transversales.md`, 3.2) |
| El asiento exige que el período contable esté abierto | El período mensual no existe en Fineract; es el candado del cierre de mes heredado del legacy y rige también a los asientos automáticos |
| Los asientos manuales solo admiten cuentas de detalle (posteables) | El plan de cuentas distingue agrupadoras y de detalle; Fineract lo respeta al actualizar, al borrar y al configurar impuestos, pero no lo comprueba al asentar. SICAFIN conserva la regla del plan |
| Una partida en cero se rechaza | El modelo Debe/Haber no dice a qué lado pertenece una línea en cero; Fineract la admite porque lleva los débitos y los créditos en listas separadas |
| El asiento automático rechaza una cuenta desactivada | Fineract solo lo comprueba en el asiento manual; aquí «sin asiento no hay movimiento», y por eso desactivar revisa todos los mapeos (producto, actividad, operación, cargo e impuesto) |
| La tasa nominal del producto va de 0 a 100 % y con 3 decimales (Fineract: ≥0, escala 6); la tasa de sobregiro igual | Es la regla de siempre del producto y de la cuenta, y el legacy guarda la tasa con 3 decimales. Ninguna tasa real la supera |
| Un importe con más de dos decimales se rechaza (Fineract lo redondea a los decimales de la moneda) | La moneda es solo USD con dos decimales y el resto del sistema rechaza el exceso en lugar de redondear en silencio |
| Los días del año admiten también 364 (Fineract: 360 y 365) | Está en el plan de la fase 4; el validador de este clon de Fineract solo trae 360 y 365 |
| El producto no se borra: se desactiva | Inmutabilidad financiera (`docs/01-arquitectura/03-servicios-transversales.md`, 3.1); Fineract borra el producto si ninguna cuenta lo usa |
| No se guarda código de moneda ni decimales por producto | Moneda única USD con dos decimales |
| Las cuentas contables del producto no se exigen completas al crearlo | Se mantiene el respaldo global de la fase 1; la operación se rechaza si falta un rol |
| Capitalización, abono, método de saldo y días del año tienen valor por defecto al crear el producto (Fineract los exige) | Hasta la fase 6 el motor no los usa: obligar a elegir entre opciones que no hacen nada engañaría. Los defaults reproducen el cierre mensual de hoy. Cuando el motor los respete se podrán volver obligatorios |
| El depósito mínimo de apertura lo entrega el socio en ventanilla y la apertura se rechaza si no lo cubre; Fineract lo acredita solo al activar la cuenta (`activateWithBalance`) | En una caja real el dinero entra por ventanilla, con su turno y su asiento; acreditarlo sin efectivo crearía saldo sin respaldo |
| Se validan datos que Fineract deja pasar: el saldo mínimo requerido negativo (no lo valida) y el período de abono al actualizar (no lo valida) | Una regla de dominio no debe depender de por dónde llega el dato; un saldo mínimo negativo no significa nada |
| Sin gravamen o sin sobregiro se descartan sus importes al guardar (Fineract guarda el límite de gravamen aunque el gravamen esté apagado) | Un importe de algo apagado no se usa y obligaría a mirar la bandera cada vez que se lee |

---

## 6. Pendiente

- `undoTransaction` y ajuste de movimientos de ahorro (fase 5). Hasta entonces un asiento de operación no tiene vía de corrección.
- Los estados de ahorro pendiente de aprobación y aprobada entran en la regla del socio cuando existan (fase 5).
- Hacer cumplir los términos del producto en la cuenta: bloqueo, saldo mínimo requerido, sobregiro, gravamen e inactividad (fase 5) y los de interés (fase 6).
- Ajuste de los términos por cuenta en la solicitud y su validación contra el producto (sección 4.2): con el flujo solicitud → aprobación (fase 5).
- Tabla de tasas por monto y plazo, monto mínimo, por defecto y máximo, y penalidad por cierre anticipado del plazo fijo (fase 7): hasta entonces `SaldoMinimoApertura` y la tasa nominal del producto cumplen esos papeles.

---

## 7. Pendiente en la presentación

Detalle por pantalla en `docs/desktop-pendientes-fase1.md`, sección 6: cuota estimada con `CalculadoraCredito`, agencia y bandera en las pantallas contables, reverso solo de asientos manuales y mensajes del cierre de socio. En `docs/desktop-pendientes-fase4.md`: el nombre corto obligatorio del producto (el editor de hoy no lo envía y el alta se rechaza hasta agregarlo) y la pantalla de términos.
