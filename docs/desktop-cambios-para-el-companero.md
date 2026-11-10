# Cambios del núcleo que afectan a Desktop

Resumen de lo que cambió en Domain, Application e Infrastructure con el paso de la contabilidad a **roles por producto**, y de
lo que Desktop tiene que hacer. Para el orden de configuración de una caja nueva, ver `desktop-configuracion-inicial.md`; para
las cuentas del catálogo de la SEPS que encajan en cada rol, `referencia-cuc-roles-de-ahorro.md`,
`referencia-cuc-roles-de-credito.md` y `referencia-cuc-roles-de-aporte.md`.

## 1. Lo que ya se tocó en Desktop

Un solo cambio, para que la solución compile:

| Archivo | Cambio |
| :--- | :--- |
| `Views/Contabilidad/PlanCuentasView.axaml` | Se quitó la pestaña «Equivalencias de movimientos» y se ajustó el subtítulo |
| `ViewModels/Contabilidad/PlanCuentasViewModel.cs` y `.Estados.cs` | Se quitaron `Mapeos`, los campos `NuevoMapeo*` de operación, `CrearMapeoCommand`, `CargarMapeosAsync` y los estados de equivalencias |
| `Presentation/Converters/AlcanceMapeoConverter.cs` | Eliminado (solo lo usaba esa pestaña) |

Quedan la pestaña de cuentas y la de formas de pago, sin cambios. Si tienes trabajo en curso en esos archivos, el conflicto es
una remoción limpia: se puede resolver conservando solo lo que no sea de equivalencias.

## 2. Lo que desaparece de Application

Ya no existen y no se deben usar:

| Quitado | Motivo |
| :--- | :--- |
| `CrearMapeoContable` (comando) y su validador y handler | Ninguna operación asienta por código de operación |
| `ListarMapeosContables` (consulta) y `MapeoContableDto` | Ídem |

La tabla vieja de mapeos no se borró: se renombró a `MapeosContablesRetirados` y la aplicación no la lee.

## 3. Los productos nacen sin habilitar

`CrearProductoAhorro`, `CrearProductoCredito` y `CrearProductoAporte` crean el producto con `Activo = false`. Un producto
opera solo cuando está habilitado, y se habilita únicamente si tiene todos sus roles contables.

| Producto | Comando | Permiso |
| :--- | :--- | :--- |
| Ahorro | `HabilitarProductoAhorro(ProductoId, UsuarioId)` | `catalogos.gestionar` |
| Crédito | `HabilitarProductoCredito(ProductoId, UsuarioId)` | `catalogos.gestionar` |
| Aporte | `HabilitarProductoAporte(ProductoId, UsuarioId)` | `catalogos.gestionar` |

Si faltan roles, el resultado es un `BusinessRule` con el mensaje «No se puede habilitar el producto: faltan las cuentas
contables de …» y la lista de roles por nombre en español. Es el texto para mostrar al usuario tal cual.

Consecuencias en pantallas:

- `ProductoAhorroDto.Activo`, `ProductoCreditoDto.Activo` y `ProductoAporteDto.Activo` pasan a significar «habilitado».
  Un producto recién creado aparece como inactivo. Conviene un estado distinto para «sin habilitar» (nunca operó) y para
  «desactivado» (se retiró a mano); hoy el DTO no los distingue.
- Los selectores de apertura (`ListarProductos…(SoloActivos: true)`) no lo muestran hasta que se habilita. Es lo esperado.
- `DesactivarProducto…` sigue igual. Para volver a operar el producto se usa `HabilitarProducto…`.
- Al arrancar la aplicación, los productos activos que no tienen todos sus roles quedan sin habilitar (el motivo queda en la
  bitácora). Una instalación existente verá sus productos sin habilitar hasta configurar los roles.

## 4. Pantallas nuevas que faltan

### 4.1 Roles de cada producto

Para cada tipo de producto hay un par de comandos y una consulta. Todos los comandos exigen `contabilidad.registrar` y la
consulta `contabilidad.consultar`.

| Producto | Crear | Cambiar la cuenta | Listar |
| :--- | :--- | :--- | :--- |
| Ahorro | `CrearMapeoRolProducto(ProductoId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` | `ActualizarMapeoRolProducto(MapeoId, CuentaCodigo, UsuarioId)` | `ListarMapeosRolProducto(ProductoId)` |
| Crédito | `CrearMapeoRolCredito(ProductoCreditoId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` | `ActualizarMapeoRolCredito(MapeoId, CuentaCodigo, UsuarioId)` | `ListarMapeosRolCredito(ProductoCreditoId)` |
| Aporte | `CrearMapeoRolAporte(ProductoAporteId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` | `ActualizarMapeoRolAporte(MapeoId, CuentaCodigo, UsuarioId)` | `ListarMapeosRolAporte(ProductoAporteId)` |

Reglas que la pantalla puede dar por sabidas (el comando las valida y devuelve el error):

- Cada rol exige **una sola clase** de cuenta del plan (activo, pasivo, patrimonio, gasto o ingreso). El selector de cuentas de
  un rol debe filtrar por esa clase.
- Solo el rol de **fondos** admite `MedioPagoId` (una cuenta por canal de pago). Los demás van sin canal.
- La cuenta por defecto (sin canal) del rol de fondos es obligatoria para habilitar; las de canal son opcionales y
  prevalecen sobre ella.
- Cambiar la cuenta de un rol solo afecta a las operaciones futuras.
- Una cuenta asignada a un rol no se puede desactivar (`DesactivarCuentaContable` lo rechaza).
- El DTO devuelve `Rol` con el nombre del enum; el nombre para el usuario sale de las tablas siguientes.

### 4.2 Roles de ahorro

| Rol (enum) | Para el usuario | Clase | Requerido |
| :--- | :--- | :--- | :--- |
| `ReferenciaFondos` | Fondos de ahorro (caja o bancos) | Activo | Sí (admite canal) |
| `Control` | Depósitos de socios | Pasivo | Sí |
| `InteresSobreAhorros` | Intereses sobre ahorros | Gastos | Sí |
| `InteresCausadoPorPagar` | Intereses causados por pagar | Pasivo | Sí |
| `IngresosPorCargos` | Ingresos por cargos | Ingresos | Sí |
| `ControlSobregiro` | Sobregiros concedidos | Activo | Solo si el producto permite sobregiro |
| `IngresosPorPenalidades`, `TransferenciasEnSuspenso`, `IngresosPorInteres`, `PerdidasDadasDeBaja`, `PasivoPorEscheat` | — | — | No: sin flujo que los use todavía |

### 4.3 Roles de crédito (los ocho son requeridos)

| Rol (enum) | Para el usuario | Clase |
| :--- | :--- | :--- |
| `ReferenciaFondos` | Fondos de crédito (caja o bancos), admite canal | Activo |
| `CarteraDeCreditos` | Cartera de créditos | Activo |
| `InteresSobreCreditos` | Intereses sobre créditos | Ingresos |
| `InteresDeMora` | Intereses de mora | Ingresos |
| `IngresosPorComisiones` | Ingresos por cargos de crédito | Ingresos |
| `SobrepagoAFavorDelSocio` | Valores a favor del socio | Pasivo |
| `GastoPorProvision` | Gasto por provisión de cartera | Gastos |
| `ProvisionAcumulada` | Provisión acumulada de cartera | Activo |

La provisión se asienta por producto. Para ver separado cada tipo de cartera (productivo, consumo, inmobiliario,
microcrédito, vivienda) en el catálogo, la caja crea un producto de crédito por tipo, cada uno con sus cuentas.

### 4.4 Roles de aporte (los dos son requeridos)

| Rol (enum) | Para el usuario | Clase |
| :--- | :--- | :--- |
| `ReferenciaFondos` | Fondos de aportes (caja o bancos), admite canal | Activo |
| `CapitalSocial` | Capital social (aportes de socios) | Patrimonio |

### 4.5 Actividades financieras (cuentas de la organización)

Se configuran con los comandos que ya existen: `CrearMapeoActividadFinanciera(Actividad, CuentaCodigo, UsuarioId)`,
`ActualizarMapeoActividadFinanciera(MapeoId, CuentaCodigo, UsuarioId)` y `EliminarMapeoActividadFinanciera(MapeoId,
UsuarioId)`; la consulta es `ListarMapeosActividadFinanciera`. Hay una actividad nueva en el enum y tres que ahora bloquean
operaciones si faltan:

| Actividad | Clase | La necesita |
| :--- | :--- | :--- |
| `FondoOrigen` | Activo | El cobro de un cargo de cliente |
| `DividendosPorPagar` | Pasivo | La declaración y el pago de excedentes |
| `ExcedentesPorDistribuir` (nueva) | Patrimonio | La declaración de excedentes |

El enum `ActividadFinanciera` ya trae `TiposPermitidos()`; si la pantalla enumera las actividades, debe incluir la nueva.

## 5. Cambios de comportamiento que el usuario va a ver

| Situación | Antes | Ahora |
| :--- | :--- | :--- |
| Abrir cuenta, solicitar crédito, comprar certificados con un producto sin habilitar | Funcionaba | Se rechaza («no está activo»); el producto no aparece en los selectores |
| Operar con un producto al que le falta un rol | Usaba una cuenta global de respaldo | Se rechaza nombrando el rol; sin asiento no hay movimiento |
| Cobrar un cargo de cliente | Usaba la equivalencia `PGCA` | Exige la actividad `FondoOrigen` y que el cargo del catálogo tenga **cuenta de ingreso**. `CrearCargo` ya recibe `CuentaIngresoCodigo`: el formulario de cargos debe pedirla para los de cliente |
| Ejecutar a un garante | Todo se asentaba como cargo de crédito cobrado | Se reparte en capital, interés, mora, cargos y valor a favor, como un pago |
| Repartir excedentes dos veces el mismo ejercicio | Se pagaba dos veces | Se rechaza («ya se distribuyeron») |
| Compra y devolución de certificados, cobro de cargos de cliente | No respetaban el cierre contable de la agencia | Lo respetan |
| Desactivar una cuenta contable usada por un rol de crédito o de aporte | Se permitía | Se rechaza («asignada a un mapeo contable») |
| Reversar un asiento manual (`ReversarAsiento`) | El reverso conservaba la fecha del original y lo bloqueaba el cierre de ese día | El reverso se asienta en la **fecha operativa**, con referencia al original; solo lo bloquea el cierre o el período de hoy. Se puede corregir un asiento de un día cerrado. El texto de confirmación de «Anular» debe decir que se registrará hoy |
| Cierre nocturno con un producto sin roles | No aplicaba | Se detiene en ese paso y queda en la bitácora; las partes que no dependen de roles ya corrieron |

Los orígenes de los asientos tienen ahora nombre de operación (`CREDITO_DESEMBOLSO`, `CREDITO_PAGO`, `APORTE_COMPRA`,
`EXCEDENTE_PAGO`, `AHORRO_DEPOSITO`…). Si alguna pantalla o reporte filtra por el código anterior (`DECR`, `PCCR`, `DEAH`…),
debe cambiarse.

## 5 bis. Corregir un depósito o un retiro (subfase 5.4)

Dos comandos nuevos, con el permiso `ahorros.corregir` (Administrador, Gerente y Cajero):

| Comando | Para qué | Devuelve |
| :--- | :--- | :--- |
| `DeshacerMovimientoAhorro(CuentaId, MovimientoId, Motivo, UsuarioId)` | Deja el movimiento sin efecto con un renglón contrario y su asiento inverso | El id del movimiento de reverso |
| `AjustarMovimientoAhorro(CuentaId, MovimientoId, NuevoMonto, Motivo, UsuarioId)` | Deshace y registra de nuevo con el monto correcto, en una sola operación | El id del movimiento nuevo |

Lo que la pantalla debe saber:

- **Dónde ofrecerlo:** en la fila de un depósito o retiro de la libreta, solo si `Tipo` es `Deposito` o `Retiro` y
  `Reversado` es falso. El motivo es obligatorio.
- **`MovimientoAhorroDto` trae dos campos nuevos al final:** `ReversaMovimientoId` (el movimiento que deshace un reverso) y
  `Reversado` (el movimiento ya fue deshecho). Los tipos nuevos son `ReversoDeposito` y `ReversoRetiro`.
- **Reglas que el servidor valida** (mostrar el mensaje tal cual): el turno donde se hizo el efectivo debe seguir abierto y
  ser del mismo cajero; el interés no debe haber contado el movimiento (en la práctica, el mismo día antes del proceso
  nocturno); un depósito no se deshace si su dinero ya se retiró; no se deshace dos veces; un retiro que cobró comisión
  no se puede deshacer todavía; no aplica a depósitos a plazo.
- **Si no se puede deshacer**, el mensaje ya dice qué hacer: una operación compensatoria (un depósito o un retiro nuevo).
- **El efectivo** se corrige solo en el turno original; si ese turno está cerrado, no hay forma de corregirlo desde aquí.
- La caja (`MovimientoCaja`) ahora lleva `OperacionId`, la misma del movimiento de la cuenta: sirve para el comprobante y
  para mostrar a qué operación pertenece una entrada o salida de la cinta.

## 5 ter. Avisar los productos pendientes y el cierre detenido

- **Consulta nueva:** `ListarProductosPendientesDeHabilitar` (permiso `catalogos.consultar`) devuelve, por cada producto de
  ahorro, crédito y aporte que no está habilitado, un `ProductoPendienteDto(Tipo, ProductoId, Nombre, RolesFaltantes,
  ListoParaHabilitar)`. `Tipo` es `Ahorro`, `Credito` o `Aporte`; `RolesFaltantes` trae los nombres en español de los roles
  sin cuenta; `ListoParaHabilitar` es verdadero cuando solo falta pulsar «Habilitar». Con ella la portada o el cierre del día
  pueden mostrar «Productos pendientes de habilitar» y llevar a la pantalla de roles del producto.
- **Estado del producto (campo nuevo `Estado`):** los DTO `ProductoAhorroDto`, `ProductoCreditoDto` y `ProductoAporteDto`
  suman al final `Estado` con tres valores: `SinHabilitar` (nace así, o el sistema lo dejó así al arrancar por no tener todos
  sus roles), `Activo` y `Desactivado` (lo retiró una persona). `Activo` (bool) no cambia. La lista de pendientes solo incluye
  `SinHabilitar`: un producto desactivado a propósito ya no aparece. El listado de productos puede usar `Estado` para
  mostrar «Sin habilitar» en lugar de «Inactivo».
- **Descartar un producto que nunca se habilitó:** `DesactivarProducto*` sobre un producto sin habilitar ahora lo deja
  `Desactivado` (antes no hacía nada), y así sale del aviso. `Habilitar` lo vuelve a poner activo si tiene sus roles.
- **Mensajes del cierre nocturno:** cuando un rol no tiene cuenta, el mensaje ahora nombra el producto y el rol («El
  producto «Ahorro a la vista» no tiene cuenta contable para el rol «intereses causados por pagar»…»). Si el cierre se
  detiene por eso, la bitácora (`CIERRE-DIARIO`) y el resultado agregan: «El cierre quedó detenido en este paso: configure
  la cuenta que falta en el producto … y vuelva a ejecutarlo; lo ya procesado no se duplica». Mostrar el texto tal cual.
- **Multas:** un cargo marcado como multa exige su cuenta de ingreso, y esa cuenta debe ser de ingresos (clase 5): un cargo
  de cliente que no es multa sigue admitiendo una de pasivo. El formulario de cargos debe pedirla y filtrar por clase.

## 5 quater. Bloquear una cuenta y retener fondos (subfase 5.5)

Permiso nuevo: `ahorros.bloquear` (Administrador y Gerente; también en las bases existentes). El cajero no lo tiene.

| Comando | Para qué | Notas |
|---|---|---|
| `BloquearCuentaAhorro(CuentaId, Alcance, Motivo, UsuarioId)` | Frena la ventanilla de la cuenta | `Alcance`: `Creditos`, `Debitos` o `Total`. Motivo obligatorio, hasta 100 caracteres. Falla si ese bloqueo ya está puesto |
| `DesbloquearCuentaAhorro(CuentaId, Alcance, UsuarioId)` | Quita el bloqueo | Falla si ese bloqueo no existe (el total exige los dos) |
| `RetenerFondosCuentaAhorro(CuentaId, Monto, Motivo, UsuarioId, ConGravamen = false)` | Reserva fondos | Devuelve el id de la retención. Sin gravamen no puede superar lo disponible; con gravamen la cuenta debe haberlo pactado y no supera el límite |
| `LiberarFondosCuentaAhorro(CuentaId, RetencionId, UsuarioId)` | Libera la retención | Una retención se libera una sola vez |

`CuentaAhorroDto` suma al final (con valores por defecto, no rompe constructores): `BloqueoDeCreditos`, `BloqueoDeDebitos`,
`MotivoBloqueoDeCreditos`, `MotivoBloqueoDeDebitos`, `FondosRetenidos` y `Retenciones` (lista de `RetencionDeFondosDto` con
`Id`, `Monto`, `Motivo`, `Gravamen`, `Fecha`, `UsuarioId`, `FechaLiberacion`, `LiberadaPor`, `Vigente`).

Qué cambia para la pantalla:

- `SaldoDisponible` ya descuenta los fondos retenidos y puede ser negativo con un gravamen: mostrarlo con `max(0, …)` si
  se quiere, y mostrar `FondosRetenidos` aparte.
- Un depósito, un retiro o un deshacer sobre una cuenta bloqueada responde con el motivo del bloqueo: mostrar el mensaje.
- El bloqueo frena la ventanilla; el interés, los cargos y el cierre nocturno siguen corriendo.
- Cerrar una cuenta con fondos retenidos o bloqueada se rechaza con un mensaje que dice qué hacer.

## 5 quinquies. Transferir entre cuentas de ahorro (subfase 5.6)

| Comando | Para qué | Notas |
|---|---|---|
| `TransferirEntreCuentasAhorro(CuentaOrigenId, CuentaDestinoId, Monto, UsuarioId, Concepto = null)` | Pasa dinero de una libreta a otra sin caja | Permiso `ahorros.operar`. Devuelve el id de la operación (el mismo de los dos movimientos). Concepto opcional, hasta 200 caracteres |

- **Requisito contable:** la actividad financiera **Pasivo de transferencias** (`PasivoTransferencia`) debe tener cuenta
  (pantalla de actividades, ya listada en el punto 3 de lo que falta). Sin ella la transferencia se rechaza con un
  mensaje que la nombra.
- No usa caja, turno ni medio de pago: la pantalla pide solo origen, destino, monto y concepto.
- Los movimientos nuevos llegan en `MovimientoAhorroDto.Tipo` como `TransferenciaSalida` y `TransferenciaEntrada`; el
  concepto y la cuenta de la contraparte vienen en `Descripcion` («Transferencia a AHO-01-000123: …»). Hay que mostrarlos con
  su nombre en la libreta; ningún tipo desconocido rompe la lista, pero se vería con el nombre técnico.
- Una transferencia no se deshace ni se ajusta por un solo lado: la acción «Deshacer» debe ocultarse para estos tipos (el
  backend ya lo rechaza con un mensaje).
- Un depósito a plazo no transfiere ni recibe; una cuenta con bloqueo de débitos no puede ser origen y una con bloqueo de
  créditos no puede ser destino.

## 5 sexies. Inactividad, cierre entregando el saldo y dividendo a la libreta (subfase 5.7)

**Inactividad.** Nuevo paso del cierre nocturno (INACTIVIDAD-AHORRO, entre los cargos vencidos y el interés). Cada producto
ya guardaba su seguimiento de inactividad (`Inactividad`: días a inactiva, a dormida y a abandonada); ahora se hace cumplir.

- `CuentaAhorroDto` suma al final `Actividad` (`Normal`, `Inactiva`, `Dormida`, `Abandonada`) y `FechaUltimaActividad`. Mostrar
  la actividad junto al estado; una cuenta abandonada llega con `Estado = Cerrada`.
- `ResumenCierreDiario` suma al final `CuentasInactivadas`, `CuentasDormidas` y `CuentasAbandonadas`.
- Los movimientos nuevos `Abandono` y `Dividendo` llegan en `MovimientoAhorroDto.Tipo`; ninguno se deshace.
- **Cambio de habilitación:** un producto que sigue la inactividad exige además el rol **pasivo por cuentas inactivas**
  (`PasivoPorEscheat`). Un producto ya habilitado con seguimiento activo y sin ese rol queda sin habilitar al arrancar y
  aparece en «productos pendientes de habilitar». La pantalla de roles debe ofrecer ese rol (tipo de cuenta: pasivo).

**Cerrar entregando el saldo.** `CerrarCuentaAhorro` suma al final `RetirarSaldo`, `MedioPagoId`, `TurnoId`, `Referencia` y
`Banco` (con sus valores por defecto: Desktop sigue compilando). Con `RetirarSaldo = true` el medio de pago es obligatorio, y
si es efectivo, el turno. La pantalla de cierre puede mostrar «Entregar el saldo» y pedir el medio de pago.

**Dividendo a la libreta.** `PagarDividendoACuentaAhorro(CuentaAporteId, CuentaAhorroId, UsuarioId)` (permiso
`contabilidad.registrar`, como `PagarDividendo`). Devuelve el monto. La cuenta de ahorro debe ser del mismo socio; la actividad
financiera **Dividendos por pagar** debe estar configurada.

## 6. Qué falta del lado de Desktop

1. Pantalla de roles por producto (ahorro, crédito y aporte), con selector de cuentas filtrado por clase y cuenta por canal
   para los fondos.
2. Botón y estado «Habilitar» en el catálogo de productos, con el mensaje de roles faltantes.
3. Pantalla de actividades financieras (existen los comandos; falta la pantalla).
4. Campo «cuenta de ingreso» en el formulario de cargos.
5. Aviso, en la portada o en el cierre del día, de productos sin habilitar o de cierre nocturno detenido.
6. Quitar de las ayudas o textos de pantalla cualquier mención a «equivalencias de movimientos».
7. Revisar que ningún reporte dependa de los códigos de operación anteriores.
8. Acción «Deshacer» y «Corregir monto» en los movimientos de la libreta (sección 5 bis).
9. Aviso de productos pendientes de habilitar y del cierre detenido (sección 5 ter).
10. Acciones «Bloquear / Desbloquear» y «Retener / Liberar fondos» en la cuenta, con el permiso `ahorros.bloquear` (sección 5 quater).
11. Pantalla «Transferir entre cuentas» y los nombres de los dos tipos de movimiento nuevos (sección 5 quinquies).
12. Mostrar la actividad de la cuenta, el rol «pasivo por cuentas inactivas», la opción «Entregar el saldo» al cerrar y la
    acción «Pagar excedente a la libreta» (sección 5 sexies).
