# 04.1 — Mapa Conceptual: Apache Fineract a SICAFIN

Este documento define la correspondencia técnica y funcional entre **Apache Fineract** (estándar abierto de core bancario y microfinanzas) y **SICAFIN** (implementación en C# 14 / .NET 10 con Clean Architecture).

---

## 1. Mapeo de Conceptos Core

| Concepto Apache Fineract | Concepto SICAFIN | Implementación y Tratamiento en SICAFIN |
| :--- | :--- | :--- |
| **`Client` (`m_client`)** | `Cliente` (técnico) / `Socio` (UI) | Agregado con ciclo de vida completo (Pendiente, Activo, Cerrado, Rechazado, Suspendido, Retirado), oficial asignado y validación algorítmica de cédula/RUC (personas naturales y jurídicas, provincia 30). |
| **`ClientIdentifier`** | `IdentificadorCliente` | Múltiples identificadores por cliente, unicidad global tipo+número (`unique_identifier_key`). |
| **`ClientAddress` + `Address`** | `DireccionCliente` | Una dirección activa por tipo (domicilio, negocio, referencia). |
| **`ClientFamilyMembers`** | `FamiliarCliente` | Familiares, referencias personales y garantes directos. |
| **`ClientCharge` + `ClientTransaction`** | `CargoCliente` + `AbonoCargo` | Cargos aplicados al cliente (pendiente/pagado/exonerado/anulado); cobro en ventanilla con fecha valor. |
| **`Office`** | `Sucursal` | Sede jerárquica (`01 Matriz`) con subordinación sin ciclos. |
| **`GLAccount`** | `CuentaContable` | Catálogo SEPS (63 cuentas), jerarquía tipada en el código; solo cuentas de nivel Detalle reciben movimientos. |
| **`GLClosure`** | `PeriodoContable` + `CierreContable` | Candado contable mensual sin reapertura y candado por sucursal y fecha valor. |
| **`Staff`** | `Personal` + `Cliente.OficialId` | Empleado con bandera de oficial de crédito; cartera protegida sin desasignación huérfana. |
| **`Holiday` + `WorkingDays`** | `Feriado` + `CalendarioLaboral` | Días laborables LUN–VIE y feriados nacionales; `EsInhabil` traslada vencimientos de cuotas al siguiente día hábil. |
| **`TaxComponent` + `TaxGroup`** | `TramoImpuesto` + `GrupoImpuesto` | Impuestos con vigencia histórica (IVA 15%, Retención 2%) con cuentas contables validadas. |
| **`Teller` / `Cashier` / `CashierTxn`** | `Caja` / `TurnoCaja` / `MovimientoCaja` | Ventanilla física con turno de cajero abierto; regla de ventanilla: todo efectivo exige turno abierto en el mismo `SaveChanges`. Cierre con arqueo de diferencias. |
| **`AppUser` + `Role` + `Permission`** | `Usuario` + `Rol` + `Permisos` | Autenticación multiusuario local, bloqueo preventivo por intentos fallidos y 19 permisos granulares. |
| **`LoanProduct`** | `ProductoCredito` | Tasa de interés, mora con base 360/365, plazos mínimos/máximos y requerimiento de garante. |
| **`Loan` (`m_loan`)** | `Credito` | Ciclo: Solicitado → Aprobado → Activo → Pagado / Rechazado. Foto inmutable de tasa, plazo y base de mora. |
| **`LoanSchedule`** | `CuotaCredito` | Tabla francesa generada al aprobar, calculada en decimal puro con el redondeo HALF_EVEN de Fineract (`Redondeo`). |
| **`LoanTransaction`** | `TransaccionCredito` | Desembolsos y pagos con orden de imputación: Mora → Cargos → Interés → Capital. |
| **`LoanTransactionRelation` (Reverso)** | Reversión del último pago | Reversión exclusiva del último pago realizado; reversa efectivo, cargos en orden LIFO y genera asiento espejo. |
| **`Guarantor`** | `GaranteCredito` | Socio activo garante; facultad de ejecutar amortización imputada directamente a la deuda. |
| **`LoanCollateral`** | `GarantiaCredito` | Garantía prendaria con avalúo comercial y cobertura mínima exigible. |
| **`SavingsProduct`** | `ProductoAhorro` | Modalidades a la vista, programado y plazo fijo (DPF), con saldo mínimo y tasa anual. |
| **`SavingsAccount`** | `CuentaAhorro` | Cuenta con tasa pactada e interés devengado diario (base 365 días). |
| **`SavingsTransaction`** | `MovimientoAhorro` | Depósito, retiro, interés capitalizado, cargo y retención fiscal, con turno de caja y fecha valor. |
| **`ShareProduct` / `ShareAccount`** | `ProductoAporte` / `CuentaAporte` | Certificados de aportación de capital cooperativo; distribución de dividendos con movimiento de pago. |
| **`PaymentType` / `PaymentDetail`** | `MedioPago` + Referencia/Banco | Efectivo (exige turno de caja) vs. Transferencia/Cheque (exigen referencia y banco). |
| **`DelinquencyBucket` / `DelinquencyRange`**| `CanastaMora` / `RangoMora` | Calificación de mora en peldaños SEPS A1–E (rango E abierto) con cálculo diario de provisión de cartera. |
| **`JournalEntry` (`m_acc_gl_journal_entry`)**| `AsientoContable` + `Partida` | Partida doble estricta; contabilización automática por rol del producto y actividad financiera (`MapeoRolProducto`, `MapeoRolCredito`, `MapeoRolAporte`, `MapeoActividadFinanciera`). |
| **`PortfolioCommandSource` (Auditoría)** | `AuditoriaComando` + `AuditBehavior` | Pipeline transversal de MediatR que registra quién ejecutó cada comando, fecha UTC, comando y payload. |
| **`DataValidatorBuilder` (Validación)** | `ValidationBehavior` + `FluentValidation` | Pipeline de validación de entrada previo a la ejecución de la lógica del negocio. |
| **`ReadPlatformService` vs `WritePlatform`**| CQRS (Consultas DTO vs Repositorios) | Separación entre consultas directas con `.AsNoTracking()` para UI y repositorios de dominio para mutación de agregados. |
| **`Business Date`** | `IFechaOperativa` (`Hoy`) | Fechas financieras independientes del reloj de la estación de trabajo. |
| **`Database at Rest`** | SQLite + SQLCipher AES-256 | Cifrado completo del archivo `sicafin.db` en reposo mediante `SQLitePCLRaw.bundle_e_sqlcipher`. |

---

## 2. Invariantes Clave Heredados de Fineract

1. **Inmutabilidad Contable**: Los asientos contables publicados son estrictamente de solo lectura. Prohibido el `UPDATE` o `DELETE`; cualquier ajuste se efectúa mediante un contra-asiento de reverso.
2. **Integridad de Partida Doble**: Todo asiento contable debe tener al menos una partida al debe y una al haber, y la sumatoria de débitos debe ser exactamente igual a la de créditos (`TotalDebe == TotalHaber`).
3. **Regla de Ventanilla Obligatoria**: Ningún movimiento de dinero en efectivo puede registrarse en el sistema si no está respaldado por un turno de cajero abierto en una caja física autorizada.
4. **Desacoplamiento Read/Write**: Las consultas de lectura de la interfaz de usuario no cargan entidades completas de dominio a memoria; leen directamente proyecciones DTO de alto rendimiento.
