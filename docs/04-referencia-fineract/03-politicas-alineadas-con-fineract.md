# 04.3 — Políticas alineadas con Apache Fineract

SICAFIN replica el comportamiento de Fineract «tal cual». Este documento fija las políticas en las que esa alineación es explícita, con la fuente en el código de Fineract (clon de 2026-10-09) y el lugar donde vive la regla en SICAFIN. Cuando una regla de SICAFIN es distinta a propósito, se dice en la sección «Diferencias que se conservan».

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

### 1.5 Pendiente en la presentación

`SICAFIN.Desktop/ViewModels/Creditos/CreditoSolicitudViewModel.cs` calcula la cuota estimada con `MidpointRounding.AwayFromZero` por su cuenta. Debe llamar a `CalculadoraCredito.CuotaMensual` para no mostrar un centavo distinto del que generará el crédito (ver `docs/desktop-pendientes-fase1.md`).
