# Desktop: cambios pendientes de la fase 2 (impuestos y retención)

> Documento para el equipo del Desktop. El backend **no modificó** `SICAFIN.Desktop`.
> Hoy el Desktop **compila y funciona sin cambios**: todos los cambios de firma son opcionales y van al final.
> Los pasos de abajo son trabajo de pantallas que ahora se puede hacer; ninguno es obligatorio para seguir operando.

## 1. Qué cambió en el backend

Antes, la retención del impuesto sobre el interés era **global**: todas las cuentas retenían con el grupo `RETENCION_RENTA`,
buscado por su nombre. Ahora la configuran el **producto** y la **cuenta**, como `withHoldTax` y `taxGroup` de Fineract.

| Caso de uso | Comando / campo | Permiso |
|---|---|---|
| Retención de un producto | `RetieneImpuesto` y `GrupoImpuestoId` en `CrearProductoAhorro` y en `ProductoAhorroDto`; `ActualizarRetencionProductoAhorro` | `CatalogosGestionar` |
| Retención de una cuenta | `RetieneImpuesto` y `GrupoImpuestoId` en `CuentaAhorroDto`; `ActualizarRetencionCuentaAhorro` | `ContabilidadRegistrar` |
| Cambiar la tarifa de un impuesto | `CambiarTarifaImpuesto` | `CatalogosGestionar` |

## 2. Reglas

**Producto**
- `RetieneImpuesto` es **verdadero por omisión**: un producto creado como hoy lo crea el Desktop (sin indicar nada) retiene con el
  grupo `RETENCION_RENTA`, igual que hasta ahora. Para un producto sin retención hay que enviar `RetieneImpuesto: false`.
- Si retiene, el grupo debe existir, estar **activo** y tener **al menos un tramo**. Si no se indica, se usa `RETENCION_RENTA`.
- Si no retiene, el producto no guarda grupo (aunque se envíe uno).

**Cuenta**
- Al abrirse (`AbrirCuentaAhorro` y `ConstituirDpf`) la cuenta **copia** la retención del producto. Cambiar el producto después **no
  toca las cuentas ya abiertas**, igual que la tasa pactada.
- `ActualizarRetencionCuentaAhorro(CuentaId, RetieneImpuesto, UsuarioId)` apaga o enciende la retención de **esa** cuenta (exonerarla).
  Solo una cuenta **activa** admite el cambio (`BUSINESS_RULE` si está cerrada). Apagarla no pide nada más; encenderla exige que la cuenta
  tenga grupo, es decir, que su producto retuviera al abrirla, y que ese grupo siga activo y con tarifa (`BUSINESS_RULE` si no). Pide
  permiso contable, no el de caja.
- El interés mensual, la capitalización suelta y la liquidación de plazo fijo usan la configuración **de la cuenta**. Si una cuenta dice
  que retiene y su grupo ya no existe, está inactivo o **no tiene tarifa vigente a la fecha**, la operación se rechaza con ese motivo en
  lugar de pagar el interés sin retención. Para seguir operando hay que agregar la tarifa o exonerar la cuenta.
- El corte mensual valida antes de tocar nada y, si hay cuentas con la retención sin resolver, rechaza el lote completo pero
  **lista todas** (hasta 20, con un resumen del resto). Las cuentas que no generan interés (sin saldo o sin tasa) no se validan.

**Tarifa**
- `CambiarTarifaImpuesto(GrupoId, Nombre, Porcentaje, VigenteDesde, UsuarioId, CuentaDebeCodigo?, CuentaHaberCodigo?)` cierra la tarifa
  abierta el día anterior a `VigenteDesde` y abre la nueva desde esa fecha. Las cuentas contables se heredan salvo que se indiquen otras.
- `VigenteDesde` debe ser **posterior a hoy** (las tarifas no se retroactivan).
- Un cambio **ya programado que todavía no rige** se corrige con otro `CambiarTarifaImpuesto`: lo reemplaza (con la misma fecha u otra
  posterior a hoy) y la tarifa errónea no queda en el historial. Una tarifa que ya rige no se reemplaza: se cierra y queda como historia.
- Las cuentas contables del tramo (`CuentaDebeCodigo` / `CuentaHaberCodigo`) se validan y se guardan, pero **hoy no gobiernan el asiento**
  de la retención, que sigue saliendo del mapeo de la operación `RTAH`. Pasan a usarse cuando los manejadores asienten por roles.
- Antes no había forma de cambiar una tarifa desde la aplicación: `AgregarTramoImpuesto` choca con la tarifa abierta. Para el primer
  tramo de un grupo se sigue usando `AgregarTramoImpuesto`.

## 3. Pasos para el Desktop (todos opcionales)

### Paso 1. Editor de producto de ahorro

Archivo: `SICAFIN.Desktop/ViewModels/Configuracion/Productos/EditorProductoAhorroViewModel.cs`, línea 154 (`CrearProductoAhorro`).

- Hoy no envía los campos nuevos, así que cada producto nuevo retiene con `RETENCION_RENTA`. Si quieren permitir otra cosa: casilla
  «Retiene impuesto» y selector de grupo, y enviar `RetieneImpuesto` y `GrupoImpuestoId` (últimos parámetros del comando).
- El selector se llena con `ListarGruposImpuestos(SoloActivos: true)`; conviene ocultar los grupos sin tramos.
- En edición (línea 142, `ActualizarTasaAhorro`) la retención se cambia con `ActualizarRetencionProductoAhorro`. Avisar al usuario de que
  **solo afecta a las cuentas que se abran desde ese momento**.

### Paso 2. Ficha de cuenta de ahorro

Archivos: `AhorroFichaViewModel.cs` y `AhorroFichaView.axaml` (plantilla de `CuentaAhorroDto`, línea 187).

- Mostrar si la cuenta retiene (`RetieneImpuesto`).
- Botón «Exonerar de retención» / «Reactivar retención» con confirmación, que llama a `ActualizarRetencionCuentaAhorro`.
  «Reactivar» solo tiene sentido si `GrupoImpuestoId` no es nulo.

### Paso 3. Catálogo de impuestos (pantalla nueva)

El Desktop no tiene ninguna pantalla de grupos de impuesto. Los comandos y consultas existen:
`ListarGruposImpuestos`, `CrearGrupoImpuesto`, `AgregarTramoImpuesto` y ahora `CambiarTarifaImpuesto`. Una pantalla con el historial de
tarifas de cada grupo y un botón «Cambiar tarifa» (fecha futura obligatoria) cubre el caso real de que el SRI cambie un porcentaje.

## 4. Períodos contables

La contabilización es estricta (sin asiento no hay movimiento). El mes que sigue al último período existente se **abre solo** con la
primera operación del mes y queda a nombre de quien la hizo; cualquier otro mes sin período (anterior o salteado) sigue exigiendo
`AbrirPeriodo`. Si una pantalla permite fecha valor atrasada, el mensaje «No existe el período contable AAAA-MM. Ábralo antes de operar»
es el que verá el usuario.

## 5. Compatibilidad

- `CrearProductoAhorro`: dos parámetros nuevos opcionales al final (`RetieneImpuesto = true`, `GrupoImpuestoId = null`).
- `ProductoAhorroDto` y `CuentaAhorroDto`: dos campos nuevos al final con valor por defecto; las construcciones existentes compilan.
- `AbrirCuentaAhorro`, `ConstituirDpf`, `EjecutarInteresMensual`, `CapitalizarInteresConRetencion` y `LiquidarDpf` no cambian de firma.
- Las bases de datos existentes se migran solas: los productos y las cuentas que ya había quedan **reteniendo con `RETENCION_RENTA`**
  (si ese grupo existe), de modo que ningún cálculo de interés cambia por actualizar.
