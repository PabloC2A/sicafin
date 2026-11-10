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

## 4. Libro de movimientos, piso, sobregiro y asientos (subfases 5.2 y 5.3)

El comportamiento de referencia guarda en cada transacción su saldo corriente y su sobregiro, y valida cada débito contra
un piso: el saldo mínimo requerido si se exige, menos el límite de sobregiro si se permite. SICAFIN replica esas reglas así:

- **Renglón.** `MovimientoAhorro` es una entidad que se asienta una vez y no cambia. Guarda el `SaldoPosterior`, la parte de
  sobregiro (`MontoSobregiro`) y la `OperacionId` que la une con su asiento (los asientos de una operación comparten `GrupoTransaccionId`). El movimiento de caja se enlaza con ella en la subfase 5.4, que lo necesita para reversarlo.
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

### Asientos por rol y canal de pago (subfase 5.3)

Cada renglón tiene dos lados y cada lado sale de su rol:

- **Rol del producto.** Los roles de ahorro son fondos (referencia), control del ahorro, interés sobre ahorros, interés
  causado por pagar, ingresos por cargos y control de sobregiro. El producto tiene una cuenta por rol.
- **Canal de pago.** Solo el rol de fondos admite una cuenta por canal. Si el canal no tiene cuenta, se usa la del producto
  por defecto.
- **Sin respaldo.** Cada rol sale de la cuenta del producto. Si el producto no tiene el rol, el renglón se rechaza y el mensaje
  nombra el rol que falta. No hay operaciones globales por tipo de movimiento: los códigos de operación del sistema anterior
  no se usan en la contabilidad de ahorro.
- **Origen del asiento.** Cada asiento se identifica por su tipo de movimiento: `AHORRO_DEPOSITO`, `AHORRO_RETIRO`,
  `AHORRO_INTERES`, `AHORRO_CARGO`, `AHORRO_RETENCION` y `AHORRO_DEVENGO` para el devengo diario.
- **Referencia de cuentas.** Las cuentas que encajan con cada rol según el catálogo de la SEPS están en
  `docs/referencia-cuc-roles-de-ahorro.md`. El contador elige las cuentas; el código no trae ninguna.

Sin cuenta para uno de los lados, el renglón se rechaza con el nombre del rol que falta y no deja asiento; la operación no
se guarda.

| Renglón | Debe | Haber |
| :--- | :--- | :--- |
| Depósito | Fondos (canal) | Control del ahorro |
| Retiro | Control del ahorro | Fondos (canal) |
| Devengo diario (cada noche) | Interés sobre ahorros | Interés causado por pagar |
| Abono de interés | Interés causado por pagar | Control del ahorro |
| Cargo | Control del ahorro | Ingresos por cargos, o la cuenta de ingreso del cargo si la tiene |
| Retención de impuesto | Control del ahorro | Cuenta del tramo de impuesto |

- **Sobregiro.** La parte de sobregiro de un renglón va contra el control de sobregiro, no contra el control del ahorro. Un
  abono que repaga el sobregiro lo acredita a esa misma cuenta.
- **Cuenta explícita.** La cuenta de ingreso del cargo y la del tramo de la retención prevalecen sobre el rol. Una retención
  sin cuenta de tramo no se asienta. La cuenta de débito del tramo no interviene: el débito de la retención es siempre el
  control del ahorro.
- **Operación.** Los asientos de un mismo movimiento comparten `GrupoTransaccionId`. El interés y su retención en una
  capitalización son una sola operación.
- **Fecha y cierres.** El asiento toma la fecha valor del renglón. Se rechaza si el cierre contable de la agencia o el
  período cubren esa fecha.
- **Validación previa.** El cobro de cargos vencidos comprueba el asiento de cada cargo sin crearlo y omite el que se
  rechazaría, sin frenar el resto del lote.

### Corregir un depósito o un retiro (subfase 5.4)

`DeshacerMovimientoAhorro(CuentaId, MovimientoId, Motivo, UsuarioId)` y `AjustarMovimientoAhorro(CuentaId, MovimientoId,
NuevoMonto, Motivo, UsuarioId)` corrigen un depósito o un retiro de ventanilla sin reescribir el libro:

- **Un renglón de sentido contrario** (`ReversoDeposito` o `ReversoRetiro`), en la fecha operativa, que referencia al
  original (`ReversaMovimientoId`). El original no cambia; que esté reversado se sabe porque algún renglón lo referencia.
- **Asiento inverso** con origen `AHORRO_REVERSO_DEPOSITO` o `AHORRO_REVERSO_RETIRO`, por los mismos roles y el canal del
  medio de pago original. Respeta el candado de cierre y el período de la fecha operativa.
- **Efectivo en el mismo turno.** Si el movimiento fue en efectivo, el reverso mueve la caja del turno donde se hizo, que
  debe seguir abierto y ser del mismo cajero. Un turno cerrado es inmutable: se corrige con una operación compensatoria. El
  movimiento de caja lleva la `OperacionId` de su operación.
- **El piso rige:** deshacer un depósito es un débito, y no puede dejar la cuenta bajo el piso si el dinero ya se retiró.
- **Mientras el interés no lo haya contado.** El interés de un día usa los movimientos con fecha valor hasta ese día. Si
  algún día posterior a la apertura ya se devengó y es igual o posterior a la fecha del movimiento, no se deshace: se corrige
  con una operación compensatoria. Un error del mismo día, antes del proceso nocturno, siempre se puede corregir.
- **No arrastra otros cobros.** Un retiro que cobró comisión comparte su operación con la comisión; no se deshace solo el
  principal (queda pendiente deshacer también el cobro por evento).
- Solo depósitos y retiros, no reversados, de una cuenta activa y que no sea un depósito a plazo. Un reverso no se deshace.
- **Ajustar** deshace y registra de nuevo, en una sola operación, con el nuevo monto y el mismo medio: pasa por las
  mismas reglas que un movimiento nuevo (piso, comisiones de retiro, caja y asiento). Si algo falla no queda nada a medias.

### Bloqueos y retención de fondos (subfase 5.5)

**Bloqueos** (`block`, `blockCredits` y `blockDebits` de la referencia). La cuenta activa se bloquea con un alcance:
`Creditos`, `Debitos` o `Total` (los dos). La referencia los guarda como un solo sub-estado que mezcla bloqueo e
inactividad; SICAFIN los guarda como dos marcas (`BloqueoDeCreditos`, `BloqueoDeDebitos`) con su motivo, y el bloqueo total
es tener las dos. El motivo es obligatorio (hasta 100 caracteres).

- Bloquear exige cuenta activa y que ese alcance no esté ya puesto; el total bloquea lo que falte y conserva el motivo del
  bloqueo que ya había. Desbloquear exige que el bloqueo exista (el total, que existan los dos).
- **Qué frenan:** solo la ventanilla. El bloqueo de créditos frena el depósito y el deshacer un retiro; el de débitos, el
  retiro y el deshacer un depósito. El interés, los cargos y la retención de impuesto son del sistema y no se frenan: la
  referencia tampoco los valida contra el bloqueo (solo `handleDeposit` y `handleWithdrawal`).
- Cerrar la cuenta se rechaza con un bloqueo puesto.

**Retención de fondos** (`holdAmount` y `releaseAmount`). Reserva una parte del saldo: no mueve el saldo ni asienta, baja lo
disponible (`SaldoDisponible = Saldo - Piso - FondosRetenidos`). Cada retención lleva monto, motivo, quién y cuándo, si
es gravamen y su liberación.

- **Sin gravamen** no puede superar lo disponible. **Con gravamen** la cuenta debe haberlo pactado (término del producto,
  fotografiado en la cuenta) y puede superar lo disponible, hasta el límite de gravamen.
- Un retiro, un cargo o deshacer un depósito no pueden dejar el saldo debajo del piso más los fondos retenidos. La
  retención de impuesto sobre el interés no cuenta los fondos retenidos: sale del interés recién abonado y un gravamen no
  puede detener el abono de interés del lote.
- Liberar una retención vigente la baja del total; se libera una sola vez. Cerrar se rechaza con fondos retenidos.
- La fecha de una retención no puede ser anterior a la activación ni al último movimiento.

### Transferencia entre cuentas de ahorro (subfase 5.6)

La transferencia (`AccountTransfersWritePlatformServiceImpl.create`, de ahorro a ahorro) es un retiro de la cuenta de
origen y un depósito en la de destino, en una sola operación y sin caja. SICAFIN la replica con dos movimientos nuevos del
libro, `TransferenciaSalida` y `TransferenciaEntrada`, que comparten el identificador de la operación.

- **Salida:** las reglas de un retiro: cuenta activa, piso, fondos retenidos, bloqueo de débitos y bloqueo de plazo (la
  referencia también aplica el bloqueo de plazo a las transferencias). **Entrada:** las de un depósito: cuenta activa y
  bloqueo de créditos.
- **Un depósito a plazo no transfiere ni recibe** (la referencia rechaza el depósito y el retiro regulares de un depósito a
  plazo).
- **Comisión de retiro:** solo si el producto de la cuenta de origen la cobra en transferencias (`ComisionRetiroEnTransferencias`,
  `withdrawalFeeForTransfers`). Se calcula antes de mover nada, el saldo disponible debe cubrir el monto y la comisión, y la
  comisión pertenece a la misma operación.
- **Asientos:** la salida debita el control de la cuenta de origen y acredita el pasivo de transferencias; la entrada
  debita ese pasivo y acredita el control de la cuenta de destino (`LIABILITY_TRANSFER` de la referencia, actividad
  financiera `PasivoTransferencia`). La parte que cae en sobregiro va contra el control de sobregiro, como en un retiro. El
  pasivo de transferencias debe estar configurado: sin él la transferencia se rechaza nombrando la actividad.
- Cada lado se asienta con el producto de su cuenta, así que una transferencia entre productos distintos usa los roles de
  cada uno. Los dos asientos comparten grupo de transacción.
- **No se deshace por un solo lado**: deshacer o ajustar rechaza los movimientos de transferencia; se corrige con otra
  transferencia en sentido contrario.

### Inactividad, abandono, cierre con retiro de saldo y dividendo (subfase 5.7)

**Inactividad** (`UpdateSavingsDormantAccountsTasklet`). El producto fija los días (inactiva < dormida < abandonada) y las
cuentas los cuentan desde su última actividad: el depósito, el retiro o la transferencia más reciente que no fue
deshecho; sin ninguno, la activación. El interés, los cargos y los dividendos no cuentan. El proceso corre cada noche en el
cierre diario (paso INACTIVIDAD-AHORRO, antes del interés):

- Normal → **inactiva** al cumplir los días del producto; se cobran los cargos «sin actividad» sobre el saldo (cada uno
  independiente: el que no tiene saldo o cuyo asiento se rechazaría se omite).
- Inactiva → **dormida** al cumplir los días de dormida.
- Dormida → **abandonada** (`escheat`) al cumplir los días de abandono: se abona el interés causado, todo el saldo pasa al
  pasivo por cuentas inactivas con un movimiento `Abandono` (débito al control, crédito al rol `PasivoPorEscheat`), los cargos
  vigentes se dan de baja y la cuenta se cierra.
- Un depósito, retiro, transferencia o dividendo devuelve una cuenta inactiva o dormida a normal. Cada paso se evalúa en orden
  para cada cuenta: una cuenta atrasada puede pasar a abandonada en la misma corrida.
- No se tocan las cuentas con bloqueo (la referencia las excluye porque su sub-estado ya no es «ninguno») ni los depósitos a
  plazo. Una cuenta dormida con fondos retenidos o en sobregiro no se abandona: sigue dormida y el resumen la cuenta.
- La actividad es independiente del bloqueo (la referencia las mezcla en un sub-estado).
- **El rol `PasivoPorEscheat` es obligatorio** para habilitar un producto que sigue la inactividad, como la referencia
  exige la cuenta de pasivo por abandono cuando la inactividad está activa.

**Cerrar entregando el saldo** (`close` con `withdrawBalance`). `CerrarCuentaAhorro` con `RetirarSaldo`: abona el interés
causado, retira todo el saldo por ventanilla (caja y asiento, sin comisión de retiro y sin el saldo mínimo requerido, como
la referencia) y cierra en la misma operación. Con fondos retenidos o bloqueo se rechaza. Sin la opción, la cuenta debe
estar en cero.

**Dividendo a la libreta** (`DIVIDEND_PAYOUT`). `PagarDividendoACuentaAhorro` paga el excedente por pagar de una cuenta de
aportes acreditándolo a una cuenta de ahorro **del mismo socio**: el pasivo de dividendos por pagar se debita y el control
del ahorro se acredita (movimiento `Dividendo`), sin caja. Respeta el bloqueo de créditos y no se deshace.

### Cierre

## 6. Permisos

`ahorros.bloquear`: bloquear y desbloquear una cuenta, retener y liberar fondos. Lo reciben el Administrador y el Gerente,
también en las bases existentes; el Cajero y el Contador no.

`ahorros.aprobar` es nuevo: aprobar, deshacer la aprobación y rechazar. Lo reciben el Administrador y el Gerente, también
en las bases existentes (la migración lo agrega a esos dos roles una sola vez).

`ahorros.corregir`: deshacer o ajustar un depósito o un retiro. Lo reciben el Administrador, el Gerente y el Cajero, porque
el efectivo solo se corrige en el turno de quien lo registró; el Contador no. La migración lo agrega a esos tres roles.

## 7. Diferencias que se conservan

| Diferencia | Razón |
| :--- | :--- |
| El libro se lee en orden de registro y toda operación se fecha en el día operativo; no hay saldos recalculados por una fecha valor anterior | El comportamiento de referencia recalcula los saldos diarios al retroceder una fecha. Sin fechas retroactivas hasta la fase 6, el orden de registro y el de fecha coinciden |
| El piso se valida al asentar cada débito, no con todo el historial | Con fechas que no retroceden el resultado es el mismo. Deshacer un movimiento (subfase 5.4) revalida el historial, como la referencia |
| El gravamen se limita por la suma de los gravámenes vigentes, no por cada retención | La referencia compara cada retención con el límite: con varias retenciones el total podría superarlo, que es justo lo que el límite quiere impedir |
| Los bloqueos son dos marcas (créditos y débitos) y no un sub-estado que se mezcla con la inactividad | El comportamiento observable es el mismo y no se pierde información: un bloqueo no borra la inactividad |
| Deshacer un depósito o un retiro respeta los bloqueos; la referencia no los valida al deshacer | Deshacer un depósito saca dinero de la cuenta: un bloqueo de débitos no puede esquivarse deshaciendo un depósito |
| El motivo de rechazo y de retiro de la solicitud es obligatorio (la referencia lo deja opcional) | Es lo único que explica al socio y a la auditoría por qué no se abrió; misma regla que el motivo del reverso |
| El depósito mínimo de apertura lo entrega el socio por ventanilla; la referencia lo acredita solo al activar | En una caja real el dinero entra con su turno y su asiento |
| El producto es el techo del sobregiro y del gravamen de la cuenta | La validación de los valores de la cuenta contra el producto solo compara cuando el producto tiene límite |
| Las operaciones corren a la fecha operativa: no hay fecha por transacción | La fecha del sistema es la que controla la caja y el cierre contable; retroceder la fecha operativa es una acción de administración |
| El socio activo se exige al solicitar y al activar; la fecha de alta del socio no se compara con la de la solicitud | Sin fecha por operación esa comparación no puede fallar, y el socio activo ya la implica |
| `FechaApertura` pasa a ser la fecha de activación (antes era la de apertura de una sola vez) | Para las cuentas existentes es el mismo día; evita dos fechas que decir iguales |
| Sin respaldo: el producto debe tener cada rol que usa; si le falta, el renglón se rechaza | Cada producto refleja su propia cuenta contable en el catálogo de la SEPS; una cuenta común mezclaría las captaciones de productos distintos |

## 8. Fuera de alcance (con motivo)

- **Traslado del socio entre oficinas** (estados 303 y 304 y las transacciones iniciar, aprobar, retirar y rechazar
  traslado): el MVP opera una sola oficina y SICAFIN no tiene el traslado de socios.
- **Ahorro de grupo, oficial de ahorro, notas, tablas de datos, instrucciones permanentes y retiro forzoso.**
- **Cierre anticipado y vencimiento del plazo fijo** (700 y 800): fase 7.
- **Interés de sobregiro:** fase 6.

## 9. Pendiente

Quedan de la fase 5 el interés de sobregiro y el recálculo por fechas anteriores (fase 6) y el cierre anticipado y el
vencimiento del plazo fijo (fase 7). Deshacer y ajustar (5.4) está en la sección 4. Queda de 5.4 deshacer también la
comisión de un retiro (hoy ese retiro no se deshace) y el cobro de cargos. Pendiente de la pantalla:
`MapeoMedioPagoCuenta` (ver [pendientes de Desktop](../desktop-pendientes-fase5.md)).
