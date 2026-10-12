# Cuenta de ahorro: ciclo de vida, libro de movimientos y correcciones

Fase 5 del plan. Las reglas de la cuenta se contrastan con el comportamiento de referencia del sistema de cuentas de
ahorro: la verificación se lleva fuera de este repositorio. Las reglas de SICAFIN que son distintas a propósito están en
la sección «Diferencias que se conservan», cada una con su razón. El producto y sus términos están en
`03-politicas-alineadas-con-fineract.md`, sección 4.

---

## 1. Estados y transiciones

| Estado | Código | Qué admite |
| :--- | :--- | :--- |
| `PendienteAprobacion` | 100 | Aprobar, rechazar, retirar la solicitud |
| `Aprobada` | 200 | Activar o deshacer la aprobación |
| `Activa` | 300 | Movimientos, cargos, cierre |
| `Desistida` | 400 | Nada: es final |
| `Rechazada` | 500 | Nada: es final |
| `Cerrada` | 600 | Nada: es final |

Los nombres cortos caben en la columna `Estado(20)` y los valores `Activa` y `Cerrada` son los que la base ya guardaba,
así que las cuentas existentes no cambian de estado al migrar.

Quedan fuera los estados 303 y 304 (traslado de socio entre oficinas), 700 y 800 (cierre anticipado y vencimiento del
plazo fijo, fase 7): ver «Fuera de alcance».

## 2. Solicitud, aprobación y activación

| Comando | Quién (permiso) | Regla | En SICAFIN |
| :--- | :--- | :--- | :--- |
| `SolicitarCuentaAhorro` | `ahorros.operar` | Validación de la nueva solicitud | Socio activo, producto activo y no de plazo fijo; los ajustes no pueden superar al producto |
| `AprobarCuentaAhorro` | `ahorros.aprobar` | Solo pendiente; fecha ≥ solicitud | Igual; la fecha es la operativa |
| `DeshacerAprobacionCuentaAhorro` | `ahorros.aprobar` | Solo aprobada | Igual |
| `RechazarCuentaAhorro` | `ahorros.aprobar` | Solo pendiente | Igual, con **motivo obligatorio** |
| `RetirarSolicitudCuentaAhorro` | `ahorros.operar` | Solo pendiente | Igual, con **motivo obligatorio** |
| `ActivarCuentaAhorro` | `ahorros.operar` | Solo aprobada; fecha ≥ aprobación | Igual; recibe el depósito de apertura y cobra los cargos de activación |
| `AbrirCuentaAhorro` | `ahorros.operar` | Aprobación y activación en un solo paso | Solicitud + aprobación + activación en una sola unidad de trabajo |

`AbrirCuentaAhorro` se conserva: es el camino de la ventanilla y no cambia para la pantalla. Quien quiera separar
funciones usa los comandos de a uno; `ListarSolicitudesCuentaAhorro` es la bandeja de las que esperan una decisión o una
activación.

Al activar se fijan: `FechaApertura` (desde ella corren el interés y el bloqueo), el vencimiento de un depósito a plazo
(`FechaApertura + PlazoDias`) y `BloqueadaHasta` (días, semanas, meses o años; los meses y los años se acortan al último
día del mes de llegada, como `plusMonths` de Java).

## 3. Lo que la cuenta puede pactar al solicitarse

Cada término del pedido se toma de la solicitud y, si falta, del producto. La cuenta no puede pactar un límite de
sobregiro mayor que el del producto. SICAFIN lo hace así:

- Los ajustes (`TerminosAhorroDto`, más `SaldoMinimoApertura`, `TasaInteresAnual` y `RetieneImpuesto`) son opcionales; un
  dato nulo toma el valor del producto.
- **El producto es el techo:** una cuenta no puede pactar sobregiro ni gravamen que su producto no admita, ni un límite
  mayor que el suyo. El comportamiento de referencia compara el límite de sobregiro solo cuando el producto tiene uno; por
  eso, allí, una cuenta podía activar un sobregiro que el producto no admitía.
- La retención solo se puede encender si el producto tiene grupo de impuesto; si no, se rechaza con un error de parámetro
  no soportado. Apagarla no deja grupo en la cuenta.
- El saldo mínimo de apertura que rige es el **de la cuenta**: lo que se aprobó, no lo que diga hoy el producto.
- La tasa, el saldo mínimo, los períodos y el método no tienen techo: la aprobación es el control de lo pactado, y por eso
  solicitar y aprobar son permisos distintos.

## 4. Libro de movimientos, piso y sobregiro (subfase 5.2)

El comportamiento de referencia guarda en cada transacción su saldo corriente y su sobregiro, y valida cada débito contra
un piso: el saldo mínimo requerido si se exige, menos el límite de sobregiro si se permite. SICAFIN replica esas reglas así:

- **Renglón.** `MovimientoAhorro` es una entidad que se asienta una vez y no cambia. Guarda el `SaldoPosterior`, la parte de
  sobregiro (`MontoSobregiro`) y la `OperacionId` que la une con su asiento y con su movimiento de caja (subfase 5.3).
- **Sobregiro por renglón.** El abono primero repaga el saldo negativo: `MontoSobregiro` es lo repagado. El débito que lleva
  el saldo a cero o por debajo registra como sobregiro lo que cruza el cero; un débito con el saldo ya negativo es sobregiro
  completo. El signo lo da el tipo del renglón, no el número.
- **Piso.** `Piso` = saldo mínimo requerido − límite de sobregiro, y `SaldoDisponible` = saldo − piso. El retiro, el cargo y
  la retención se rechazan si dejan el saldo debajo del piso. Un retiro con comisión exige que la suma quepa en lo
  disponible, no en el saldo total: la comisión no puede saltarse el piso.
- **Fechas.** Toda operación se fecha en el día operativo. El libro no admite una fecha anterior a la activación ni a la del
  último renglón (el mismo día sí). El corte del interés es su fecha valor y dos cortes no se repiten.
- **Migración.** Los renglones que ya existían recuperan su saldo corriente en centavos, en orden de registro (fecha y
  `rowid`, que desempata los de un mismo instante). Ninguno tuvo sobregiro, así que `MontoSobregiro` queda en cero y
  `OperacionId` nulo. La prueba de migración verifica que el último renglón de cada cuenta iguale su saldo.

## 5. Cierre

El cierre exige cuenta activa, fecha no anterior a la activación ni al último movimiento, y saldo cero. SICAFIN guarda la
fecha, quién cerró y el motivo (`FechaCierre`, `CerradaPor`, `MotivoCierre`). Los cargos vencidos sin cobrar siguen
impidiendo el cierre (fase 3).

## 6. Permisos

`ahorros.aprobar` es nuevo: aprobar, deshacer la aprobación y rechazar. Lo reciben el Administrador y el Gerente, también
en las bases existentes (la migración lo agrega a esos dos roles una sola vez).

## 7. Diferencias que se conservan

| Diferencia | Razón |
| :--- | :--- |
| El libro se lee en orden de registro y toda operación se fecha en el día operativo; no hay saldos recalculados por una fecha valor anterior | El comportamiento de referencia recalcula los saldos diarios al retroceder una fecha. Sin fechas retroactivas hasta la fase 6, el orden de registro y el de fecha coinciden |
| El piso se valida al asentar cada débito, no con todo el historial | Con fechas que no retroceden el resultado es el mismo. Deshacer un movimiento (subfase 5.4) revalida el historial, como la referencia |
| La retención de fondos (holds) todavía no entra al piso | Llega con la retención de fondos (subfase 5.5), que en la referencia ajusta el mínimo con las retenciones vigentes |
| El motivo de rechazo y de retiro de la solicitud es obligatorio (la referencia lo deja opcional) | Es lo único que explica al socio y a la auditoría por qué no se abrió; misma regla que el motivo del reverso |
| El depósito mínimo de apertura lo entrega el socio por ventanilla; la referencia lo acredita solo al activar | En una caja real el dinero entra con su turno y su asiento |
| El producto es el techo del sobregiro y del gravamen de la cuenta | La validación de los valores de la cuenta contra el producto solo compara cuando el producto tiene límite |
| Las operaciones corren a la fecha operativa: no hay fecha por transacción | La fecha del sistema es la que controla la caja y el cierre contable; retroceder la fecha operativa es una acción de administración |
| El socio activo se exige al solicitar y al activar; la fecha de alta del socio no se compara con la de la solicitud | Sin fecha por operación esa comparación no puede fallar, y el socio activo ya la implica |
| `FechaApertura` pasa a ser la fecha de activación (antes era la de apertura de una sola vez) | Para las cuentas existentes es el mismo día; evita dos fechas que decir iguales |

## 8. Fuera de alcance (con motivo)

- **Traslado del socio entre oficinas** (estados 303 y 304 y las transacciones iniciar, aprobar, retirar y rechazar
  traslado): el MVP opera una sola oficina y SICAFIN no tiene el traslado de socios.
- **Ahorro de grupo, oficial de ahorro, notas, tablas de datos, instrucciones permanentes y retiro forzoso.**
- **Cierre anticipado y vencimiento del plazo fijo** (700 y 800): fase 7.
- **Interés de sobregiro:** fase 6.

## 9. Pendiente

Las subfases siguientes de la fase 5 (asientos por rol, deshacer y ajustar, retención de fondos y bloqueos, transferencias,
inactividad y abandono) se documentan aquí al implementarse. El libro de movimientos está en la sección 4.
