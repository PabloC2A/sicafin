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

## 2. Pendiente de las subfases siguientes

Se completa al implementarlas: libro de movimientos y reglas de saldo (5.2), asientos por rol y canal de pago (5.3),
deshacer y ajustar (5.4), retención de fondos y bloqueos (5.5), transferencias entre cuentas (5.6), inactividad y abandono
(5.7).
