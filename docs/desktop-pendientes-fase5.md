# Desktop: cambios pendientes de la fase 5 (cuenta de ahorro y sus transacciones)

> Documento para el equipo del Desktop. El backend **no modificó** `SICAFIN.Desktop`: sigue compilando y funcionando sin
> cambios. Nada de lo que sigue es obligatorio para que la pantalla de hoy opere; es lo que hay que hacer para aprovechar
> cada subfase. Se va completando con cada subfase de la fase 5; la referencia de reglas es
> `docs/04-referencia-fineract/04-cuenta-de-ahorro.md`.

## 1. Subfase 5.1: ciclo de vida de la cuenta (solicitud, aprobación, activación)

### Qué cambió en el backend

| Caso de uso | Comando / consulta | Permiso |
|---|---|---|
| Abrir la libreta en un paso (la pantalla de hoy) | `AbrirCuentaAhorro` (sin cambios de firma) | `ahorros.operar` |
| Solicitar | `SolicitarCuentaAhorro(ClienteId, ProductoAhorroId, UsuarioId, Ajustes?, SaldoMinimoApertura?, TasaInteresAnual?, RetieneImpuesto?)` | `ahorros.operar` |
| Aprobar | `AprobarCuentaAhorro(CuentaId, UsuarioId)` | `ahorros.aprobar` (nuevo) |
| Deshacer la aprobación | `DeshacerAprobacionCuentaAhorro(CuentaId, UsuarioId)` | `ahorros.aprobar` |
| Rechazar | `RechazarCuentaAhorro(CuentaId, UsuarioId, Motivo)` | `ahorros.aprobar` |
| Retirar la solicitud | `RetirarSolicitudCuentaAhorro(CuentaId, UsuarioId, Motivo)` | `ahorros.operar` |
| Activar (con depósito de apertura) | `ActivarCuentaAhorro(CuentaId, UsuarioId, DepositoInicial?, MedioPagoId?, TurnoId?, Referencia?, Banco?)` | `ahorros.operar` |
| Bandeja de solicitudes | `ListarSolicitudesCuentaAhorro(Estado?)`: sin estado trae pendientes y aprobadas | `ahorros.consultar` |

`CuentaAhorroDto` suma al final, todos con valor por defecto: `FechaSolicitud`, `FechaAprobacion`, `AprobadaPor`,
`FechaCierre`, `MotivoCierre`, `BloqueadaHasta`, `Terminos` y `SaldoMinimoApertura`, y las propiedades
`EstaPendienteAprobacion` y `EstaAprobada`.

### Lo que la pantalla de hoy debe tener presente

- **`Estado` ya no es solo `Activa` o `Cerrada`:** puede ser `PendienteAprobacion`, `Aprobada`, `Rechazada` o `Desistida`.
  `AhorroFichaViewModel` (líneas 63-64) pinta solo `Activa` y `Cerrada`; los demás caen en el valor por defecto.
- **Filtrar las cuentas con las que se opera por `EstaActiva`.** `ListarCuentasAhorro` devuelve las cuentas del socio en
  cualquier estado; operar sobre una pendiente responde `BUSINESS_RULE` («La cuenta está pendiente de aprobación; no
  admite operaciones»).
- Una solicitud pendiente o aprobada **impide cerrar o retirar al socio** (igual que una cuenta activa).

### Pantallas nuevas (opcionales)

1. **Solicitud de cuenta** con los ajustes por cuenta: los mismos campos de `TerminosAhorroDto` que el editor de productos
   (`docs/desktop-pendientes-fase4.md`, sección 3) más el saldo mínimo de apertura, la tasa y la retención. Todo campo
   que no se llena toma el valor del producto. El producto es el techo del sobregiro y del gravamen.
2. **Bandeja de aprobación:** `ListarSolicitudesCuentaAhorro`, con aprobar, rechazar (motivo obligatorio) y deshacer la
   aprobación. El permiso `ahorros.aprobar` lo tienen el Administrador y el Gerente.
3. **Activación:** `ActivarCuentaAhorro` con el depósito de apertura (medio de pago y turno si es efectivo). Si el producto
   o el ajuste exigen un mínimo, el depósito lo cubre o la cuenta no se activa; los cargos de activación del producto se
   cobran contra ese depósito.

## 2. Subfase 5.2: libro de movimientos y piso del saldo

Los comandos no cambian de firma. Lo que cambia es lo que la cuenta devuelve.

### Qué cambió en el backend

- **`CuentaAhorroDto.SaldoDisponible`** (al final, con valor por defecto): lo que la cuenta puede retirar hoy, es decir el
  saldo menos el piso. El piso es el saldo mínimo requerido, si el producto lo exige, menos el sobregiro permitido.
- **`MovimientoAhorroDto`** suma al final: `FechaValor`, `SaldoPosterior` (el saldo de la cuenta justo después del
  renglón), `MontoSobregiro` (la parte del renglón que es sobregiro), `OperacionId` (une el renglón con su asiento; el movimiento de caja se enlaza en la
  subfase 5.4) e `Id`.
- Los renglones anteriores a esta versión traen `MontoSobregiro` en cero y `OperacionId` nulo.

### Lo que la pantalla de hoy debe tener presente

- **El retiro debe validarse contra `SaldoDisponible`, no contra `Saldo`.** Con el producto de hoy (sin saldo mínimo ni
  sobregiro) son iguales. Con un producto que sí los tenga, retirar `Saldo` puede fallar aunque la pantalla lo permita.
- **`Saldo` puede ser negativo solo con sobregiro.** El sobregiro está apagado por defecto, así que hoy no debería ocurrir;
  la ficha debe mostrar el signo sin ocultarlo.
- **La libreta puede mostrar el saldo corriente por renglón** con `SaldoPosterior`, sin calcularlo en pantalla. Los renglones
  se listan en el orden en que se registraron.
- **Mensajes de rechazo nuevos:** «Saldo insuficiente para el retiro (disponible X)», «... para el cargo» y «... para la
  retención», y las fechas que no pueden retroceder. Son `BUSINESS_RULE` como los demás; no hay un código nuevo que tratar.

## 3. Subfase 5.3: asientos por rol y canal de pago

Los comandos y los DTO no cambian de firma. Lo que cambia es el asiento de cada operación.

### Qué cambió en el backend

- Depósito, retiro (también la liquidación de un plazo fijo), interés, cargo y retención de impuesto se asientan por rol. El
  canal de pago elige la cuenta de fondos del producto.
- La parte de sobregiro de un renglón va a la cuenta de control de sobregiro del producto.
- Un asiento sin cuenta para uno de sus lados se rechaza con el nombre del rol que falta. Antes la cuenta salía del mapeo por
  operación, sin roles ni canal de pago.

### Lo que la pantalla de hoy debe tener presente

- **Canal de pago.** La cuenta de fondos de cada canal se configura como rol de fondos del producto (mapeo de rol con el
  medio de pago). La pantalla del plan de cuentas todavía edita `MapeoMedioPagoCuenta`, que el asiento ya no lee: hay que
  moverla a los roles del producto.
- **Producto con sobregiro.** Si el producto permite sobregiro, debe tener cuenta de control de sobregiro; si no, el
  sobregiro se rechaza.
- **Mensaje nuevo.** «El producto no tiene cuenta para el rol '...' y no hay respaldo global. Configúrela antes de operar.»
  Es `BUSINESS_RULE`, como los demás.
- **Cuenta de ingreso de un cargo.** Si el cargo tiene cuenta de ingreso, es la que se acredita; si no, el rol de ingresos por
  cargos del producto.

## 4. Pendiente de las subfases siguientes

Se completa al implementarlas: deshacer y ajustar (5.4), con el enlace del movimiento de caja, retención de fondos y
bloqueos (5.5), transferencias entre cuentas (5.6), inactividad y abandono (5.7).
