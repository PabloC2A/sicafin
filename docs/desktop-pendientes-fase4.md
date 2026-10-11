# Desktop: cambios pendientes de la fase 4 (producto de ahorro)

> Documento para el equipo del Desktop. El backend **no modificó** `SICAFIN.Desktop`: sigue compilando sin cambios.
> **Hay un cambio que sí hay que hacer ya:** crear un producto de ahorro exige un nombre corto. El editor de hoy no lo
> envía, así que el backend rechaza el alta con «El nombre corto del producto de ahorro es obligatorio» hasta que se
> agregue (sección 2). Todo lo demás es opcional y va al final de las firmas.

## 1. Qué cambió en el backend

El producto de ahorro sigue a `SavingsProduct` de Fineract: además de la tasa y el depósito mínimo, lleva un **nombre corto
único** y un conjunto de **términos** (capitalización, abono, saldos mínimos, bloqueo, sobregiro, gravamen) que cada
cuenta **copia al abrirse**. Cambiar el producto después no toca las cuentas que ya existen.

| Caso de uso | Comando / consulta | Permiso |
|---|---|---|
| Crear un producto | `CrearProductoAhorro` (parámetros nuevos al final: `NombreCorto`, `Terminos`, `Inactividad`) | `CatalogosGestionar` |
| Cambiar datos y términos | `ActualizarProductoAhorro` (nuevo, parcial: un dato nulo no cambia nada) | `CatalogosGestionar` |
| Listar | `ListarProductosAhorro` → `ProductoAhorroDto` con `NombreCorto`, `Terminos` e `Inactividad` al final | — |
| Cambiar la tasa | `ActualizarTasaAhorro` (sin cambios) | `CatalogosGestionar` |
| Retención de impuesto y cargos | `ActualizarRetencionProductoAhorro`, `AsociarCargoAProductoAhorro`, `QuitarCargoDeProductoAhorro` (sin cambios) | `CatalogosGestionar` |
| Desactivar | `DesactivarProductoAhorro` (sin cambios) | `CatalogosGestionar` |
| **Quitado** | `AgregarTramoTasaAhorro` y los tramos de tasa por saldo | — |

## 2. Paso obligatorio: enviar el nombre corto

Archivo: `SICAFIN.Desktop/ViewModels/Configuracion/Productos/EditorProductoAhorroViewModel.cs`, líneas 154-161
(`new CrearProductoAhorro(...)`), y la vista que lo edita.

- Agregar un campo «Nombre corto» (hasta 4 caracteres) y pasarlo como último argumento: `NombreCorto: NuevoAhorroNombreCorto.Trim()`.
- Es único entre los productos y se guarda en mayúsculas; el backend compara sin distinguir mayúsculas. Un repetido
  responde `CONFLICT` («Ya existe un producto de ahorro con el nombre corto …»).
- Los productos que ya existían recibieron `P001`, `P002`… en el orden en que se crearon. Se pueden renombrar con
  `ActualizarProductoAhorro(ProductoId, UsuarioId, NombreCorto: …)`.
- `PrepararEdicion` (línea 74) puede cargar `item.NombreCorto` de `ProductoAhorroDto`.

## 3. Los términos del producto

`TerminosAhorroDto` y `InactividadAhorroDto` van en `CrearProductoAhorro` y en `ActualizarProductoAhorro`. **Todos sus campos
son opcionales:** al crear, un campo nulo toma el valor por defecto; al actualizar, uno nulo se deja como está. Los valores de
enumeración son los nombres que muestra la tabla.

| Campo | Valores | Por defecto | Reglas (las de Fineract) |
|---|---|---|---|
| `Capitalizacion` | `Diaria`, `Mensual`, `Trimestral`, `Semestral`, `Anual` | `Mensual` | Cada cuánto el interés se suma al saldo |
| `Abono` | `Diario`, `Mensual`, `Trimestral`, `Semestral`, `Anual`, `AniversarioMensual`, `AniversarioTrimestral`, `AniversarioSemestral`, `AniversarioAnual` | `Mensual` | Cualquier combinación con la capitalización vale |
| `MetodoSaldo` | `SaldoDiario`, `SaldoPromedioDiario` | `SaldoDiario` | |
| `DiasDelAnio` | 360, 364, 365 | 365 | |
| `SaldoMinimoApertura` (campo del producto, no del DTO) | USD ≥ 0, 2 decimales | 0 | Se exige al abrir la cuenta |
| `BloqueoFrecuencia` y `BloqueoUnidad` | entero ≥ 0 y `Dias`, `Semanas`, `Meses`, `Anios` | sin bloqueo | Van juntos; una frecuencia en 0 quita el bloqueo |
| `ComisionRetiroEnTransferencias` | verdadero o falso | falso | |
| `PermiteSobregiro` | verdadero o falso | falso | Sin permiso, `LimiteSobregiro`, `TasaSobregiroAnual` y `SaldoMinimoInteresSobregiro` quedan en 0 |
| `LimiteSobregiro`, `SaldoMinimoInteresSobregiro` | USD ≥ 0 | 0 | |
| `TasaSobregiroAnual` | 0 a 100, 3 decimales | 0 | |
| `ExigeSaldoMinimo` y `SaldoMinimoRequerido` | verdadero o falso y USD ≥ 0 | falso y 0 | |
| `PermiteGravamen` y `LimiteGravamen` | verdadero o falso y USD ≥ 0 | falso y 0 | Con sobregiro y gravamen a la vez, el límite de sobregiro no puede superar el de gravamen |
| `SaldoMinimoParaInteres` | USD ≥ 0 | 0 (todo el saldo) | |
| `InactividadAhorroDto`: `SeguimientoActivo`, `DiasAInactiva`, `DiasADormida`, `DiasAAbandono` | verdadero o falso y días > 0 | sin seguimiento | Con seguimiento los tres son obligatorios y crecientes; sin seguimiento se descartan |

Una regla incumplida responde `INVALID` con el motivo; la vista ya muestra los errores del resultado.

### 3.1 Productos de plazo fijo

Un producto `PlazoFijo` (o `Programado`) no es una libreta y el backend lo trata como `FixedDepositProduct`:

- **No admite** `PermiteSobregiro`, `ExigeSaldoMinimo` / `SaldoMinimoRequerido`, `PermiteGravamen`,
  `SaldoMinimoParaInteres`, `ComisionRetiroEnTransferencias` ni el seguimiento de inactividad. Si el editor los envía con un
  valor distinto del neutro, responde `INVALID` («Un producto PlazoFijo no admite …»). Conviene **ocultar esos campos** cuando
  el tipo no es `Vista`.
- **Admite** el depósito mínimo (`SaldoMinimoApertura`, que hace de monto mínimo del plazo), el bloqueo, los días del año, la
  capitalización, el abono y el método de saldo.
- **Abono y capitalización:** el abono no puede ser diario ni más corto que la capitalización. Mensual admite capitalización
  diaria o mensual; trimestral, hasta trimestral; semestral, hasta semestral; anual, cualquiera; los de aniversario siguen a su
  período. La combinación por defecto (mensual y mensual) vale.
- **La tasa debe ser mayor a cero** al crear, al actualizar y con `ActualizarTasaAhorro`.
- **No se abre como libreta:** `AbrirCuentaAhorro` rechaza un producto de plazo fijo («se constituye como DPF»). La pantalla
  de apertura ya envía los plazos fijos a `ConstituirDpf`; el cambio solo cierra la llamada directa.

## 4. Qué se cumple hoy y qué no

Los términos se **guardan y se validan** desde esta fase. Cada uno empieza a regir con el módulo que lo usa; hasta entonces
la pantalla debe decirlo (por ejemplo, «Se aplicará con el motor de interés»):

| Término | Rige desde |
|---|---|
| `SaldoMinimoApertura` | Hoy (al abrir la cuenta y al constituir un plazo fijo) |
| `Capitalizacion`, `Abono`, `MetodoSaldo`, `DiasDelAnio`, `SaldoMinimoParaInteres` | Fase 6: motor de interés. El cierre mensual actual sigue como hasta ahora |
| Bloqueo, `ExigeSaldoMinimo`, sobregiro, `ComisionRetiroEnTransferencias`, `Inactividad` | Fase 5: cuenta de ahorro y sus transacciones |
| `PermiteGravamen` y su límite | Fase 5: bloqueo de fondos de la cuenta (Fineract solo lo admite si el producto permite gravamen y hasta su límite). Hoy se guardan y se validan contra el sobregiro |

## 5. Lo que ya no existe: tramos de tasa por saldo

Fineract no tiene tramos de tasa en el ahorro. Se retiraron `AgregarTramoTasaAhorro`, `ProductoAhorro.TramosTasa` y
`TasaPara(saldo)`, y la migración elimina la tabla `TramoTasaAhorro` (**con sus datos**). Las cuentas nuevas toman la tasa
base del producto. El Desktop no usaba el comando. Si el contraste con el legacy (fase 10) exige volver a tener tramos, se
reponen entonces.

## 6. Compatibilidad

- `CrearProductoAhorro` y `ProductoAhorroDto` solo ganan parámetros opcionales **al final**: las llamadas actuales compilan.
- La descripción del producto admite hasta 500 caracteres (antes 200 en la base) y el nombre, hasta 100.
- `ProductoAhorroDto.SaldoMinimoApertura` sigue siendo el campo del depósito mínimo; no se repite dentro de `Terminos`.
- Aparte de esta fase: `EditorProductoAhorroViewModel.TiposAhorro` (línea 58) ofrece «Infantil», un tipo que el backend no
  conoce (`Vista`, `PlazoFijo` y `Programado`); elegirlo responde «Tipo de producto no válido».
