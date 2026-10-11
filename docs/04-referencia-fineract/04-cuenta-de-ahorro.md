# Cuenta de ahorro (`SavingsAccount`): ciclo de vida, movimientos y correcciones

Fase 5 del plan. Fuente en Fineract (clon de 2026-10-09): `SavingsAccount`, `SavingsAccountAssembler`,
`SavingsApplicationProcessWritePlatformServiceJpaRepositoryImpl`, `SavingsAccountWritePlatformServiceJpaRepositoryImpl`,
`SavingsAccountTransactionDataValidator`. Las reglas de SICAFIN que son distintas a propósito están en la sección
«Diferencias que se conservan», cada una con su razón. El producto y sus términos están en
`03-politicas-alineadas-con-fineract.md`, sección 4.

---

## 1. Estados y transiciones

| Estado | Fineract | Qué admite |
| :--- | :--- | :--- |
| `PendienteAprobacion` | 100 `SUBMITTED_AND_PENDING_APPROVAL` | Aprobar, rechazar, retirar la solicitud |
| `Aprobada` | 200 `APPROVED` | Activar o deshacer la aprobación |
| `Activa` | 300 `ACTIVE` | Movimientos, cargos, cierre |
| `Desistida` | 400 `WITHDRAWN_BY_APPLICANT` | Nada: es final |
| `Rechazada` | 500 `REJECTED` | Nada: es final |
| `Cerrada` | 600 `CLOSED` | Nada: es final |

Los nombres cortos caben en la columna `Estado(20)` y los valores `Activa` y `Cerrada` son los que la base ya guardaba,
así que las cuentas existentes no cambian de estado al migrar.

Quedan fuera los estados 303 y 304 (traslado de socio entre oficinas), 700 y 800 (cierre anticipado y vencimiento del
plazo fijo, fase 7): ver «Fuera de alcance».

## 2. Solicitud, aprobación y activación

| Comando | Quién (permiso) | Regla de Fineract | En SICAFIN |
| :--- | :--- | :--- | :--- |
| `SolicitarCuentaAhorro` | `ahorros.operar` | `submitApplication` + `validateNewApplicationState` | Socio activo, producto activo y no de plazo fijo; los ajustes no pueden superar al producto |
| `AprobarCuentaAhorro` | `ahorros.aprobar` | `approveApplication`: solo pendiente; fecha ≥ solicitud | Igual; la fecha es la operativa |
| `DeshacerAprobacionCuentaAhorro` | `ahorros.aprobar` | `undoApplicationApproval`: solo aprobada | Igual |
| `RechazarCuentaAhorro` | `ahorros.aprobar` | `rejectApplication`: solo pendiente | Igual, con **motivo obligatorio** |
| `RetirarSolicitudCuentaAhorro` | `ahorros.operar` | `applicantWithdrawsFromApplication`: solo pendiente | Igual, con **motivo obligatorio** |
| `ActivarCuentaAhorro` | `ahorros.operar` | `activate`: solo aprobada; fecha ≥ aprobación | Igual; recibe el depósito de apertura y cobra los cargos de activación |
| `AbrirCuentaAhorro` | `ahorros.operar` | `approveAndActivateApplication` | Solicitud + aprobación + activación en una sola unidad de trabajo |

`AbrirCuentaAhorro` se conserva: es el camino de la ventanilla y no cambia para la pantalla. Quien quiera separar
funciones usa los comandos de a uno; `ListarSolicitudesCuentaAhorro` es la bandeja de las que esperan una decisión o una
activación.

Al activar se fijan: `FechaApertura` (desde ella corren el interés y el bloqueo), el vencimiento de un depósito a plazo
(`FechaApertura + PlazoDias`) y `BloqueadaHasta` (`calculateDateAccountIsLockedUntil`: días, semanas, meses o años; los
meses y los años se acortan al último día del mes de llegada, como `plusMonths` de Java).

## 3. Lo que la cuenta puede pactar al solicitarse

`SavingsAccountAssembler` toma cada término del pedido y, si falta, del producto, y `validateAccountValuesWithProduct`
exige que el límite de sobregiro de la cuenta no supere el del producto. SICAFIN lo hace así:

- Los ajustes (`TerminosAhorroDto`, más `SaldoMinimoApertura`, `TasaInteresAnual` y `RetieneImpuesto`) son opcionales; un
  dato nulo toma el valor del producto.
- **El producto es el techo:** una cuenta no puede pactar sobregiro ni gravamen que su producto no admita, ni un límite
  mayor que el suyo. Fineract solo compara el límite de sobregiro cuando el producto tiene uno, y por eso una cuenta
  podía activar un sobregiro que el producto no admitía.
- La retención solo se puede encender si el producto tiene grupo de impuesto (`UnsupportedParameterException` en
  Fineract); apagarla no deja grupo en la cuenta.
- El saldo mínimo de apertura que rige es el **de la cuenta**: lo que se aprobó, no lo que diga hoy el producto.
- La tasa, el saldo mínimo, los períodos y el método no tienen techo: la aprobación es el control de lo pactado, y por eso
  solicitar y aprobar son permisos distintos.

## 4. Cierre

`close` de Fineract: solo activa, fecha no anterior a la activación ni al último movimiento, saldo cero. SICAFIN lo replica y
guarda la fecha, quién cerró y el motivo (`FechaCierre`, `CerradaPor`, `MotivoCierre`). Los cargos vencidos sin cobrar
siguen impidiendo el cierre (fase 3).

## 5. Permisos

`ahorros.aprobar` es nuevo: aprobar, deshacer la aprobación y rechazar. Lo reciben el Administrador y el Gerente, también
en las bases existentes (la migración lo agrega a esos dos roles una sola vez).

## 6. Diferencias que se conservan

| Diferencia | Razón |
| :--- | :--- |
| El motivo de rechazo y de retiro de la solicitud es obligatorio (Fineract lo deja opcional) | Es lo único que explica al socio y a la auditoría por qué no se abrió; misma regla que el motivo del reverso |
| El depósito mínimo de apertura lo entrega el socio por ventanilla; Fineract lo acredita solo al activar (`activateWithBalance`) | En una caja real el dinero entra con su turno y su asiento |
| El producto es el techo del sobregiro y del gravamen de la cuenta | `validateAccountValuesWithProduct` solo compara cuando el producto tiene límite |
| Las operaciones corren a la fecha operativa: no hay fecha por transacción | La fecha del sistema es la que controla la caja y el cierre contable; retroceder la fecha operativa es una acción de administración |
| El socio activo se exige al solicitar y al activar; la fecha de alta del socio no se compara con la de la solicitud | Sin fecha por operación esa comparación no puede fallar, y el socio activo ya la implica |
| `FechaApertura` pasa a ser la fecha de activación (antes era la de apertura de una sola vez) | Para las cuentas existentes es el mismo día; evita dos fechas que decir iguales |

## 7. Fuera de alcance (con motivo)

- **Traslado del socio entre oficinas** (estados 303 y 304 y las transacciones iniciar, aprobar, retirar y rechazar
  traslado): el MVP opera una sola oficina y SICAFIN no tiene el traslado de socios.
- **Ahorro de grupo (GSIM), oficial de ahorro, notas, tablas de datos, instrucciones permanentes y retiro forzoso.**
- **Cierre anticipado y vencimiento del plazo fijo** (700 y 800): fase 7.
- **Interés de sobregiro:** fase 6.

## 8. Pendiente

Las subfases siguientes de la fase 5 (libro de movimientos y reglas de saldo, asientos por rol, deshacer y ajustar,
retención de fondos y bloqueos, transferencias, inactividad y abandono) se documentan aquí al implementarse.
