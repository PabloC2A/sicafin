# Desktop: cambios pendientes de la fase 1 (núcleo contable de ahorro)

> Documento para el equipo del Desktop. El backend **no modificó** `SICAFIN.Desktop`.
> Hoy el Desktop **compila sin cambios**: todos los cambios de firma son opcionales y van al final.
> Lo que sigue describe lo que hay que adaptar en las vistas y, al final, lo que deja de existir.

## 1. Qué cambió en el backend

| Caso de uso | Comando / consulta | Permiso |
|---|---|---|
| Cuenta de cada rol contable de un producto de ahorro | `CrearMapeoRolProducto` / `ActualizarMapeoRolProducto` / `ListarMapeosRolProducto` | `ContabilidadRegistrar` / `ContabilidadRegistrar` / `ContabilidadConsultar` |
| Cuenta de una actividad financiera (caja de ventanilla, etc.) | `CrearMapeoActividadFinanciera` / `ActualizarMapeoActividadFinanciera` / `EliminarMapeoActividadFinanciera` / `ListarMapeosActividadFinanciera` | `ContabilidadRegistrar` (escritura) / `ContabilidadConsultar` (lectura) |
| Tipo de contabilidad del producto | campo `TipoContabilidad` en `CrearProductoAhorro` y `ProductoAhorroDto` | `CatalogosGestionar` |
| Listar y deshacer cierres contables | `ListarCierresContables` / `EliminarCierreContable` | `ContabilidadConsultar` / `ContabilidadCerrar` |
| Cierre contable con fecha futura | `RegistrarCierreContable` ahora **rechaza** una fecha posterior a hoy | `ContabilidadCerrar` |
| Desactivar una cuenta asignada a un mapeo | `DesactivarCuentaContable` ahora **rechaza** una cuenta asignada | `ContabilidadRegistrar` |

El mapeo roles/actividades reemplaza al mapeo de **medio de pago → cuenta** (`CrearMapeoMedioPago`), que ningún flujo de contabilización consultaba.

> **Aviso para la pantalla de roles:** configurar un rol (o una actividad financiera) **todavía no gobierna ninguna
> operación**. Depósitos, retiros, interés y cargos siguen asentando por código de operación (`DEAH`, `REAH`, `INAH`,
> `NDAH`) con el mapeo global; el asiento por rol y por canal de pago llega con la fase 5. Hasta entonces la pantalla
> debe decirlo (un texto bajo el título basta) para que nadie crea que cambiar la cuenta de fondos de un canal ya
> cambia el asiento de un depósito.

## 2. Roles contables por producto

`CrearMapeoRolProducto(ProductoId, Rol, CuentaCodigo, MedioPagoId, UsuarioId)`

- `Rol` es el enum `RolContableAhorro`. La cuenta debe ser del tipo del plan que exige el rol (tabla): **un solo tipo por rol**, igual que Fineract.
- `MedioPagoId` **null = cuenta por defecto** del rol. Con un medio de pago, la cuenta aplica solo a ese canal; si el canal no tiene cuenta, la operación usa la cuenta por defecto.
- El canal de pago **solo** se admite en `ReferenciaFondos`; en otro rol el backend responde `INVALID`.
- Si una cuenta no existe, es agrupadora, está inactiva o no es del tipo exigido, el backend responde `INVALID` o `BUSINESS_RULE` con el motivo.
- Un mismo rol y canal no se puede configurar dos veces: responde `CONFLICT`. Para corregir la cuenta se usa `ActualizarMapeoRolProducto(MapeoId, CuentaCodigo, UsuarioId)`: **solo afecta a operaciones futuras**, los asientos ya publicados conservan sus cuentas.

| Rol | Tipo de cuenta exigido | Qué representa |
|---|---|---|
| `ReferenciaFondos` | Activo | Caja o banco: debita depósitos, acredita retiros. Admite canal de pago. |
| `Control` | Pasivo | Saldo que se debe a los socios. |
| `InteresSobreAhorros` | Gastos | Interés pagado a los socios. |
| `IngresosPorCargos` | Ingresos | Cargos aplicados a la cuenta. |
| `IngresosPorPenalidades` | Ingresos | Penalidades. |
| `TransferenciasEnSuspenso` | **Pasivo** | Transferencias entre cuentas en tránsito. |
| `ControlSobregiro` | Activo | Sobregiro concedido. |
| `IngresosPorInteres` | Ingresos | Interés cobrado. |
| `PerdidasDadasDeBaja` | Gastos | Saldos dados de baja. |
| `PasivoPorEscheat` | Pasivo | Cuentas inactivas que pasan al Estado. |

`ListarMapeosRolProducto(ProductoId)` devuelve `MapeoRolProductoDto(Id, ProductoId, Rol, MedioPagoId?, CuentaCodigo)`.
En `MedioPagoId`, `null` significa cuenta por defecto. El `Id` es el que recibe `ActualizarMapeoRolProducto`.

> Hoy no se valida que un producto tenga **todos** los roles configurados. Si falta alguno, la operación que lo necesita se
> rechaza con «El producto no tiene cuenta para el rol …». La verificación de completitud llega con el producto completo (fase 4).

## 3. Actividades financieras

- `CrearMapeoActividadFinanciera(Actividad, CuentaCodigo, UsuarioId)`: una sola cuenta por actividad (`CONFLICT` si ya existe).
- `ActualizarMapeoActividadFinanciera(MapeoId, CuentaCodigo, UsuarioId)`: cambia la cuenta; solo afecta a operaciones futuras.
- `EliminarMapeoActividadFinanciera(MapeoId, UsuarioId)`: quita la cuenta. Mientras no se vuelva a configurar, las operaciones que dependen de esa actividad se rechazan.
- `ListarMapeosActividadFinanciera()` devuelve `MapeoActividadFinancieraDto(Id, Actividad, CuentaCodigo)`.

Hoy la única actividad sembrada es `EfectivoVentanilla` → `1.1.01.05.05`. Las demás no tienen cuenta hasta que se configuren.

| Actividad | Tipo de cuenta exigido |
|---|---|
| `EfectivoBovedaPrincipal`, `EfectivoVentanilla`, `ActivoTransferencia`, `FondoOrigen` | Activo |
| `PasivoTransferencia`, `DividendosPorPagar` | Pasivo |
| `BalanceInicialContra` | Patrimonio |

## 4. Pasos para el Desktop

### Paso 1. Reemplazar la sección de medio de pago por cuentas por producto

Archivos:
- `SICAFIN.Desktop/ViewModels/Contabilidad/PlanCuentasViewModel.cs`: línea 325 (`CrearMapeoMedioPago`) y línea 359 (`ListarMapeosMediosPago`).
- `SICAFIN.Desktop/Views/Contabilidad/PlanCuentasView.axaml`: plantilla `cont:MapeoMedioPagoDto` (línea 253).

Qué hacer:
- Sustituir la sección por un selector de **producto de ahorro** y una lista de sus roles (`ListarMapeosRolProducto`).
- Alta: rol (`RolContableAhorro`), cuenta del plan que cumpla el tipo de la tabla de la sección 2, y canal de pago opcional (solo si el rol es `ReferenciaFondos`).
- Edición: `ActualizarMapeoRolProducto` con el `Id` de la fila; la lista de cuentas candidatas se filtra por el mismo tipo.
- Mostrar `MedioPagoId` vacío como «Por defecto».

### Paso 2. Opcional: actividades financieras

Una pantalla de configuración de las actividades de la sección 3 (alta, edición, baja). No bloquea nada del resto.

### Paso 3. Opcional: mostrar el tipo de contabilidad

`ProductoAhorroDto` tiene `TipoContabilidad` (texto; por defecto `"Caja"`). El alta actual no lo envía y el backend usa `Caja`.

Valores del enum `TipoContabilidadAhorro`: `Ninguna`, `Caja`, `DevengoPeriodico`. Hoy solo se admite **Caja**; los otros dos responden `INVALID` porque:
- `Ninguna` dejaría dinero sin asiento, y el backend no lo permite.
- El devengo llega con el motor de interés (fase 6).

Si la vista ofrece otra opción, debe mostrarla como no disponible.

### Paso 4. Cierre contable

Archivo: `SICAFIN.Desktop/ViewModels/Contabilidad/PeriodoContableViewModel.cs`, línea 160 (`RegistrarCierreContable`).

- **Fecha futura:** el backend responde `BUSINESS_RULE` («La fecha de cierre no puede ser futura»). La vista ya muestra los errores del resultado; conviene además limitar el selector de fecha a hoy como máximo.
- **Listar cierres:** `ListarCierresContables(SucursalId)` devuelve `CierreContableDto(Id, SucursalId, FechaCierre, CerradoPor, Comentario)`, del más reciente al más antiguo.
- **Deshacer el último cierre:** `EliminarCierreContable(CierreId, UsuarioId)`. Solo se admite sobre el **primero de la lista** (el más reciente de la agencia); sobre otro responde `BUSINESS_RULE`. Pedir confirmación al usuario: reabre la contabilidad desde esa fecha.

### Paso 5. Desactivar cuentas

Archivo: `PlanCuentasViewModel.cs`, línea 262 (`DesactivarCuentaContable`).

El backend ahora responde `BUSINESS_RULE` si la cuenta está asignada a un mapeo (rol de producto, actividad financiera u operación), es la cuenta de ingreso de un cargo o es la de un tramo de impuesto: «Reasigne el mapeo antes de desactivarla». La vista ya muestra los errores; no requiere cambios, pero se puede avisar antes.

### Paso 6. Retirar el mapeo de medio de pago (después del paso 1)

Cuando el paso 1 esté en `master`, quitar:
- `PlanCuentasViewModel.cs`: propiedad `MapeosMedios` (línea 38), llamada `CrearMapeoMedioPago` (línea 325) y carga `ListarMapeosMediosPago` (línea 359).
- `PlanCuentasView.axaml`: plantilla de `MapeoMedioPagoDto` (línea 253).
- Pruebas:
  - `SICAFIN.Tests/Desktop/ViewModels/PlanCuentasViewModelTests.cs` líneas 24-25.
  - `SICAFIN.Tests/Desktop/E2EJourneys23Tests.cs` líneas 211-212.
  - `SICAFIN.Tests/Desktop/DatabaseInfrastructureTests.cs` línea 106 (`IMapeoMedioPagoCuentaRepositorio`).

**Aviso al backend antes de quitarlo.** El backend entonces eliminará `MapeoMedioPagoCuenta`, su repositorio, su configuración EF, su tabla (con migración), `CrearMapeoMedioPago`, `ListarMapeosMediosPago`, `MapeoMedioPagoDto` y la siembra de `SeedCatalogos`. No debe quedar ninguna referencia en el Desktop.

## 5. Compatibilidad hasta entonces

- `CrearProductoAhorro` acepta `TipoContabilidad` como último parámetro opcional: las llamadas actuales compilan.
- `ProductoAhorroDto` tiene `TipoContabilidad` como último parámetro con valor por defecto: las construcciones actuales compilan.
- `CrearMapeoMedioPago` y `ListarMapeosMediosPago` siguen funcionando hasta el paso 6.
- Las dos reglas nuevas (cierre con fecha futura y desactivación de cuentas asignadas) son rechazos con mensaje: no cambian ninguna firma.

## 6. Alineación con Fineract del 2026-10-10

Detalle y fuentes en `docs/04-referencia-fineract/03-politicas-alineadas-con-fineract.md`.

### 6.1 Redondeo HALF_EVEN

Todo importe calculado se redondea ahora con el modo por defecto de Fineract (redondeo bancario: el empate va al centavo par, `0,125 → 0,12`), no con `AwayFromZero`.

- `SICAFIN.Desktop/ViewModels/Creditos/CreditoSolicitudViewModel.cs`, líneas 97 y 107: calcula la cuota estimada con `MidpointRounding.AwayFromZero`. Debe llamar a `CalculadoraCredito.CuotaMensual(monto, tasaAnual, cuotas)` (o a una consulta de Application que la envuelva) para no mostrar un centavo distinto del que generará el crédito.
- No se debe redondear en la presentación ningún importe que venga del backend: se muestra tal cual.

### 6.2 Asientos manuales

Archivo: `SICAFIN.Desktop/ViewModels/Contabilidad/AsientoManualViewModel.cs`, líneas 148 y 291.

- **Agencia.** `RegistrarAsientoManual` recibe un último parámetro opcional `SucursalId`. Sin él, el backend toma la matriz activa; si la cooperativa tiene más de una matriz activa responde `BUSINESS_RULE` («Indique la agencia del asiento»). La vista debe mandar la agencia del usuario o dejar elegirla.
- **Cuentas que se ofrecen.** `ListarPlanCuentas` devuelve `CuentaDto.PermiteAsientoManual` (último parámetro, por omisión `true`). El selector de la línea 148 no debe ofrecer las cuentas con `false`: el backend las rechaza.
- **Rechazos nuevos** (`BUSINESS_RULE`; la vista ya muestra los errores del resultado):
  - fecha futura («La fecha del asiento no puede ser futura»);
  - fecha anterior o igual al último cierre contable de la agencia («La fecha valor … está bloqueada por el cierre contable del …»);
  - cuenta que no admite asientos manuales.
- Conviene limitar el selector de fecha a hoy como máximo.

### 6.3 Plan de cuentas

Archivo: `SICAFIN.Desktop/ViewModels/Contabilidad/PlanCuentasViewModel.cs`, líneas 225 y 262.

- `CrearCuentaContable` recibe un último parámetro opcional `PermiteAsientoManual` (por omisión `true`): las llamadas actuales compilan. Si la pantalla lo ofrece, es un interruptor «Admite asientos manuales».
- Comandos nuevos, opcionales para la pantalla:
  - `ActualizarCuentaContable(Codigo, UsuarioId, Nombre?, Descripcion?, PermiteAsientoManual?)`: cambia nombre, descripción o la bandera; un dato nulo no se toca y debe venir al menos uno.
  - `ReactivarCuentaContable(Codigo, EjecutadoPor)`: devuelve la cuenta a activa.
- `DesactivarCuentaContable` ya **no** rechaza una cuenta con movimientos (Fineract solo lo impide si está asignada a un producto); el historial queda. Sigue rechazando la que está asignada a un mapeo. La vista puede avisar «La cuenta tiene movimientos; se conservan» antes de confirmar.
- Se recomienda apagar la bandera, con `ActualizarCuentaContable`, en las cuentas que mueven las operaciones (control de ahorros, cajas y bancos): ningún asiento a mano debe descuadrarlas frente a las libretas. Ninguna cuenta del plan sembrado viene apagada.

### 6.4 Libro diario y reverso

Archivo: `SICAFIN.Desktop/ViewModels/Contabilidad/LibroDiarioViewModel.cs`, líneas 215-244 (`ReversarAsync`).

- `LineaDiarioDto` trae `EsManual` y `EsReversado` (últimos parámetros, por omisión `true` y `false`). El botón «Anular» solo corresponde cuando `EsManual && !EsReversado`; el asiento de una operación se corrige deshaciendo la operación (llega con la fase 5).
- **Actualización:** el reverso queda con la **fecha operativa** (hoy), no con la del asiento original, y referencia al original. Así se corrige un asiento de un día ya cerrado sin reabrir ese día. El texto de confirmación puede decir «se registrará hoy, con referencia al asiento original».
- El reverso es a su vez un asiento manual sin reversar: se puede anular otra vez para volver a dejar vigente el original.
- Rechazos (`BUSINESS_RULE`): asiento de una operación, asiento ya reversado, fecha operativa bloqueada por un cierre contable o período de la fecha operativa no abierto. El cierre del día del asiento original ya no lo impide.

### 6.5 Cierre y retiro del socio

Archivo: `SICAFIN.Desktop/ViewModels/Socios/SocioFichaViewModel.cs`, líneas 523 y 533 (`CerrarCliente` y `RetirarCliente`).

El backend rechaza ambos (`BUSINESS_RULE`) mientras el socio tenga créditos abiertos, por aprobar o por desembolsar, créditos con saldo a favor sin devolver, cuentas de ahorro o cuentas de aportes vigentes. El mensaje nombra cada impedimento con los números de las cuentas: «No se puede cerrar al socio: tiene cuentas de ahorro abiertas (AHO-01-000001); …». La vista ya muestra los errores del resultado; no cambia ninguna firma. Se puede deshabilitar el botón cuando la ficha ya muestre productos abiertos.
