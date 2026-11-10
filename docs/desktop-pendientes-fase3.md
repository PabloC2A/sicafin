# Desktop: cambios pendientes de la fase 3 (cargos de ahorros)

> Documento para el equipo del Desktop. El backend **no modificó** `SICAFIN.Desktop`.
> Hoy el Desktop **compila y funciona sin cambios**: todos los cambios de firma son opcionales y van al final.
> Los pasos de abajo son trabajo de pantallas que ahora se puede hacer; ninguno es obligatorio para seguir operando.

## 1. Qué cambió en el backend

Los cargos de ahorros siguen el modelo de `fineract-charge`: el **catálogo** define cuándo y cómo se cobra, el **producto**
lista los cargos que sus cuentas llevan, y cada **cuenta** toma una foto de ellos al abrirse y los cobra, exonera o da de baja.

| Caso de uso | Comando / consulta | Permiso |
|---|---|---|
| Alta y edición del cargo con los datos de ahorros | `CrearCargo` y `ActualizarCargo` (parámetros nuevos al final) | `CatalogosGestionar` |
| Cargos de un producto | `AsociarCargoAProductoAhorro`, `QuitarCargoDeProductoAhorro`, y `CargoIds` en `ProductoAhorroDto` | `CatalogosGestionar` |
| Asignar un cargo a una cuenta | `AsignarCargoACuentaAhorro` | `AhorrosOperar` |
| Cobrar un cargo de la cuenta | `PagarCargoCuentaAhorro` | `AhorrosOperar` |
| Perdonar lo pendiente de un cargo | `ExonerarCargoCuentaAhorro` | `ContabilidadRegistrar` |
| Dar de baja un cargo recurrente | `InactivarCargoCuentaAhorro` | `ContabilidadRegistrar` |
| Ver los cargos de una cuenta | `ListarCargosCuentaAhorro` → `CargoCuentaAhorroDto` | — |
| Cobrar los cargos vencidos | `PagarCargosVencidosAhorro` (el cierre diario ya lo ejecuta) | `ContabilidadRegistrar` |

`AplicarCargoAhorro` (cargo suelto con monto libre) **se mantiene** tal cual: sigue sirviendo para un cobro puntual sin catálogo.

## 2. El catálogo de cargos

`CrearCargo(Nombre, Monto, AplicaA, Momento, UsuarioId, EsMulta, Descripcion, TipoCalculo, MesCobro, DiaCobro, Intervalo, CuentaIngresoCodigo)`.

**Momentos nuevos** (solo con `AplicaA = "Ahorro"`; los de siempre — `Inscripcion`, `Manual`, `Mora` — siguen valiendo):

| `Momento` | Cuándo se cobra | Datos extra |
|---|---|---|
| `ActivacionCuenta` | Al abrir la cuenta, contra el depósito inicial | — |
| `Retiro` | En cada retiro, en la misma operación | `TipoCalculo` fijo o porcentaje del retiro |
| `FechaEspecifica` | En la fecha que se indica al asignarlo a la cuenta | — |
| `Anual` | Una vez al año | `MesCobro` y `DiaCobro` |
| `Mensual` | Cada `Intervalo` meses (1 a 12) | `MesCobro` (mes de partida), `DiaCobro` e `Intervalo` |
| `Semanal` | Cada `Intervalo` semanas | `Intervalo`; sin mes ni día |
| `CierreCuenta`, `SinActividad`, `Sobregiro` | **Aún no se disparan solos** (ver sección 5) | `SinActividad` admite porcentaje |

Reglas (Fineract):
- `TipoCalculo` es `Fijo` (por omisión) o `PorcentajeDelMonto`; el porcentaje **solo** vale para `Retiro` y `SinActividad`, y va de 0 a 100 con 2 decimales.
- El intervalo de un cargo `Semanal` va de 1 a 520 semanas (diez años); fuera de ese rango se rechaza como regla de negocio.
- Un día que no existe en el mes (30 de febrero, 31 de abril) se rechaza; el 29 de febrero se admite (en años no bisiestos vence el 28).
- Un cargo mensual con día 31 vence el último día de los meses cortos y vuelve al 31 en los largos.
- `CuentaIngresoCodigo` es la cuenta de ingreso propia del cargo: debe existir, ser de detalle y estar activa, y ser de ingresos o de pasivo. Sin ella el cobro se acredita en la cuenta de ingresos de la operación (`NDAH`).
- Un cargo asociado a un producto **no se puede desactivar**: primero se quita del producto.
- `ActualizarCargo` cambia el monto, la descripción, la cuenta de ingreso y el calendario. Las cuentas que ya tienen el cargo conservan lo pactado (foto); solo la cuenta de ingreso se lee al cobrar. El momento y el tipo de cálculo no se cambian: se crea otro cargo.

## 3. Productos y cuentas

- `AsociarCargoAProductoAhorro`: el cargo debe estar activo y ser de ahorros. Un producto no admite el mismo cargo dos veces ni más de un cargo `Anual`.
- Al **abrir** una cuenta (`AbrirCuentaAhorro` y `ConstituirDpf`) la cuenta recibe una foto de cada cargo del producto, salvo los de `FechaEspecifica` (piden fecha propia), y cobra los de `ActivacionCuenta`.
  **Si el depósito inicial no cubre los cargos de activación, la cuenta no se abre** (no hay saldo negativo sin sobregiro).
- Los recurrentes calculan su primer vencimiento desde la fecha de apertura.
- `AsignarCargoACuentaAhorro(CuentaId, CargoId, UsuarioId, FechaVencimiento?, Valor?, MesCobro?, DiaCobro?, Intervalo?)`:
  los datos que no se indican salen del catálogo; `FechaVencimiento` es obligatoria en `FechaEspecifica` y es el ancla de un `Semanal`. No se asigna un cargo de activación a una cuenta ya abierta, ni el mismo cargo dos veces (salvo `FechaEspecifica`), ni un segundo `Anual`.
  **Un `Valor` distinto del monto del catálogo es un descuento (o un recargo) y exige además el permiso `ContabilidadRegistrar`**, como exonerar: con solo `AhorrosOperar` responde `BUSINESS_RULE`. La pantalla de asignar puede ocultar el campo «valor» a quien no tenga ese permiso.

## 4. Cobro, exoneración y baja

- **Retiro**: la comisión (fija, o porcentaje del retiro redondeado al centavo) se cobra con el retiro. Si el porcentaje redondea a cero no se cobra. **El saldo debe cubrir retiro + comisión**; si no, se rechaza todo con un mensaje que lo explica.
- `PagarCargoCuentaAhorro(CargoCuentaId, UsuarioId, Monto?)`: sin monto cobra todo lo pendiente. No cobra: la activación (es automática), los cargos por evento, uno ya pagado, exonerado o inactivo, ni un recurrente **antes de su vencimiento**. El saldo debe alcanzar.
- `ExonerarCargoCuentaAhorro`: exige motivo. Perdona lo pendiente del período; en un recurrente el período siguiente vuelve a cobrarse completo. La comisión de retiro no se exonera.
- `InactivarCargoCuentaAhorro`: solo recurrentes y solo si no están vencidos (hay que cobrarlos o exonerarlos antes).
- **Vencidos**: `PagarCargosVencidosAhorro` cobra los cargos de cuentas activas cuyo vencimiento llegó (el mismo día del vencimiento). Un recurrente atrasado se pone al día período por período. El cargo que no tiene saldo se cuenta en `SinSaldo` y **no frena** a los demás; tampoco los que no se pueden asentar (día cerrado por el cierre contable de la agencia, cuenta de ingreso inactiva, sin mapeo): se omiten sin mover nada, quedan vencidos para la próxima corrida y se cuentan en `Rechazados`. El cierre diario (`ProcesarCierreDiarioSistema`) lo ejecuta antes del interés y `ResumenCierreDiario` trae `CargosCobrados`, `CargosSinSaldo` y `CargosRechazados` (mostrar este último como aviso: son cargos que alguien debe corregir).
- **Interés**: el cierre diario lo corre **cada noche**, sin día de cierre configurable. Cada cuenta devenga el interés de cada día sobre su saldo de cierre (saldo diario), hasta ayer, y abona el de cada periodo cuando vence: el periodo lo fija el producto (fin de mes por omisión, como en Fineract). El abono se asienta el día después del corte. Si la app no corrió ese día, el abono se hace en la primera corrida que sí corre. Ya no existe `FECHA_CIERRE`.
- **Cerrar la cuenta / liquidar un DPF** con un cargo vencido por cobrar (o el cargo de cierre sin cobrar) se **rechaza** con `BUSINESS_RULE`: «Cóbrelos o exonérelos antes de cerrarla». Al cerrar, los cargos que siguen vigentes (por evento, vencimientos futuros) quedan inactivos. La pantalla de cierre puede ofrecer ir a la pestaña «Cargos».
- Cada cobro es un movimiento `Cargo` de la libreta, un abono del cargo y un asiento balanceado (Dr control del socio / Cr cuenta de ingreso).

## 5. Lo que todavía no hace

- **Cierre de cuenta, sin actividad y sobregiro**: el catálogo ya los admite, pero no se cobran solos. Fineract tampoco dispara el de cierre; los otros dos dependen del ciclo de vida de la cuenta y del sobregiro (fase 5). Mientras tanto un cargo de cierre se cobra a mano con `PagarCargoCuentaAhorro`.
- Retiros gratis por período, cargo según el tipo de pago, impuesto sobre el cargo y tope mínimo/máximo: no se implementaron.
- Deshacer un cobro de cargo: llega con la reversa de transacciones (fase 5).

## 6. Pasos para el Desktop (todos opcionales)

### Paso 1. Catálogo de cargos
Archivos: `ConfiguracionCatalogosViewModel.cs:80` (`MomentoCargoOpciones`, hoy `["Inscripcion", "Manual", "Mora"]`) y `ConfiguracionCatalogosViewModel.Financieros.cs:177` y `:190` (`ActualizarCargo` y `CrearCargo`).
- Mostrar los momentos de ahorros cuando `AplicaA` sea `Ahorro` y los datos que cada uno pide (mes/día/intervalo, tipo de cálculo, cuenta de ingreso).
- La edición hoy no envía los parámetros nuevos de `ActualizarCargo`; mientras no se muestren, el cargo conserva sus valores.
- `CargoDto` trae ahora `TipoCalculo`, `MesCobro`, `DiaCobro`, `Intervalo` y `CuentaIngresoCodigo`.

### Paso 2. Editor de producto de ahorro
Archivo: `EditorProductoAhorroViewModel.cs`. Lista de cargos del producto (`ProductoAhorroDto.CargoIds` contra `ListarCargos`) con «Agregar» y «Quitar»; el selector debe ofrecer solo cargos activos de ahorros.

### Paso 3. Ficha de la cuenta
Archivos: `AhorroFichaViewModel.cs` y `AhorroMantenimientoViewModel.cs:248` (hoy usa `AplicarCargoAhorro`).
- Pestaña «Cargos» con `ListarCargosCuentaAhorro`: nombre, momento, pendiente, próximo vencimiento y estado; acciones cobrar, exonerar (con motivo) e inactivar.
- Para asignar un cargo del catálogo a la cuenta, `AsignarCargoACuentaAhorro` (con selector de fecha si el cargo es de `FechaEspecifica`).

### Paso 4. Mensajes de apertura y retiro
El mensaje «el depósito inicial no cubre los cargos de activación» y el de «el saldo no cubre el retiro más las comisiones» llegan como errores de negocio (`BUSINESS_RULE`): basta mostrarlos.

## 7. Períodos y numeración (corrigen un riesgo, sin cambios de pantalla)

- La numeración de asientos ya no falla cuando una base nueva registra varios asientos en su primera operación.
- Las jornadas de pruebas E2E aseguran el período contable de su fecha operativa en vez de depender del mes real del reloj.

## 8. Compatibilidad

- `CrearCargo` y `ActualizarCargo`: parámetros nuevos opcionales al final; las llamadas existentes compilan y se comportan igual.
- `CargoDto` y `ProductoAhorroDto`: campos nuevos al final con valor por defecto. `ResumenCierreDiario`: tres campos nuevos al final (`CargosCobrados`, `CargosSinSaldo`, `CargosRechazados`); `ResumenCargosVencidos`: `Rechazados` al final.
- `MomentoCargo` gana valores nuevos; los que ya existían conservan su nombre.
- Bases existentes: los cargos que ya había quedan de monto fijo y sin calendario; ningún producto ni cuenta tiene cargos asociados hasta que se configuren.
