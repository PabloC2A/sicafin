# Configuración inicial de una instalación limpia (guía para Desktop)

Desde el 2026-10-12 el seed de SICAFIN no trae valores que dependan de la caja: el nombre, los días de gracia, el plan de
cuentas y las tarifas los configura el contador. Esta guía dice qué trae la instalación, qué debe configurarse, con qué
comando y qué bloquea una operación si falta. Es la base para las pantallas que faltan; Desktop lo coordina el equipo de
Desktop.

## 1. Qué trae una instalación limpia

| Elemento | Estado |
| :--- | :--- |
| Roles y permisos base | Trae |
| Sucursal matriz (código 01) | Trae |
| Usuario `admin` | Lo crea el arranque de identidad con la clave de `SICAFIN_ADMIN_KEY` o `--Admin:Password`. En Development usa una clave de desarrollo. En otros entornos, sin clave el arranque se detiene. |
| Moneda USD, `INICIO_ANIO_FISCAL` | Trae |
| Fondos, canastas y rangos de mora (A1 a E), calendario | Trae |
| Procesos programados (con su expresión cron) | Trae; sus parámetros de la caja no |
| Medios de pago (Efectivo, Transferencia, Cheque, Depósito) | Trae; sin cuenta contable |
| Grupos de impuesto IVA y `RETENCION_RENTA` | Trae el grupo; **sin tramos** |
| Período contable del mes en curso | Trae |
| `NOMBRE_CAJA`, `DIAS_GRACIA_MORA` | Trae la clave con **valor vacío** |
| Plan de cuentas, mapeos contables, actividades financieras, tramos | **No trae** |
| Mapeo medio de pago → cuenta | **No trae** |
| Servicios externos (correo, SMS, almacenamiento) | **No trae** |
| Parámetros `TOLERANCIA` y `OFICINA` del proceso | **No trae**: aparecen cuando se configuran |

## 2. Qué configura el contador, en este orden

| Paso | Qué | Comando | Pantalla hoy |
| :--- | :--- | :--- | :--- |
| 1 | Cuentas del plan | `CrearCuentaContable(Codigo, Nombre, Posteable, UsuarioId, PermiteAsientoManual)` | Existe (plan de cuentas) |
| 2 | Cuenta de cada medio de pago | `CrearMapeoMedioPago(MedioPagoId, CuentaCodigo, UsuarioId)` | Existe (plan de cuentas) |
| 3 | **Retirado.** Los mapeos por código de operación ya no existen: todo asiento sale de los roles de los productos y de las actividades del paso 4 | — | Se quitó la pestaña «Equivalencias de movimientos» del plan de cuentas |
| 4 | Actividades financieras: `FondoOrigen` (cobro de cargos de cliente), `DividendosPorPagar` y `ExcedentesPorDistribuir` (excedentes de aportes) | `CrearMapeoActividadFinanciera(Actividad, CuentaCodigo, UsuarioId)` | **Falta** |
| 5 | Mapeos por rol de cada producto de ahorro | `CrearMapeoRolProducto(ProductoId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` | **Falta** |
| 5b | Habilitar el producto de ahorro (exige los roles requeridos) | `HabilitarProductoAhorro(ProductoId, UsuarioId)` | **Falta** |
| 5c | Mapeos por rol de cada producto de crédito | `CrearMapeoRolCredito(ProductoCreditoId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` y `ActualizarMapeoRolCredito(MapeoId, CuentaCodigo, UsuarioId)`; consulta `ListarMapeosRolCredito(ProductoCreditoId)` | **Falta** |
| 5d | Habilitar el producto de crédito (exige los ocho roles) | `HabilitarProductoCredito(ProductoId, UsuarioId)` | **Falta** |
| 5e | Mapeos por rol de cada producto de aporte | `CrearMapeoRolAporte(ProductoAporteId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` y `ActualizarMapeoRolAporte(MapeoId, CuentaCodigo, UsuarioId)`; consulta `ListarMapeosRolAporte(ProductoAporteId)` | **Falta** |
| 5f | Habilitar el producto de aporte (exige los dos roles) | `HabilitarProductoAporte(ProductoId, UsuarioId)` | **Falta** |
| 6 | Grupos de impuesto y sus tramos (tarifa y cuentas) | `CrearGrupoImpuesto(Nombre, Descripcion, UsuarioId)` y `AgregarTramoImpuesto(GrupoId, Nombre, Porcentaje, VigenteDesde, VigenteHasta, CuentaDebeCodigo, CuentaHaberCodigo, UsuarioId)` | **Faltan** |
| 7 | Nombre de la caja y días de gracia | `ActualizarConfiguracion` | Revisar |
| 8 | Parámetros de proceso (tolerancia de mora, oficina) | `DefinirParametroProceso` | Revisar |
| 9 | Servicios externos, si la caja los usa | `CrearServicioExterno` y `DefinirPropiedadServicio` | Revisar |

Roles de cada producto que usa el paso 5: `ReferenciaFondos` (puede tener una cuenta por canal de pago), `Control`,
`InteresSobreAhorros` (gasto del devengo), `InteresCausadoPorPagar` (intereses causados por pagar), `IngresosPorCargos`,
`IngresosPorPenalidades` y `ControlSobregiro`. Cada producto necesita sus roles: no hay cuentas de respaldo. Un producto que
permita sobregiro debe tener el rol de sobregiro. La referencia de cuentas del catálogo de la SEPS está en
`referencia-cuc-roles-de-ahorro.md`.

Roles de cada producto de aporte que usa el paso 5e: `ReferenciaFondos` (puede tener una cuenta por canal de pago) y
`CapitalSocial` (patrimonio: aportes de socios). La declaración del excedente debita `ExcedentesPorDistribuir` y acredita
`DividendosPorPagar`; el pago del excedente debita `DividendosPorPagar` y acredita los fondos del producto por el canal de
pago. La referencia de cuentas está en `referencia-cuc-roles-de-aporte.md`.

Roles de cada producto de crédito que usa el paso 5c: `ReferenciaFondos` (puede tener una cuenta por canal de pago),
`CarteraDeCreditos`, `InteresSobreCreditos`, `InteresDeMora`, `IngresosPorComisiones`, `SobrepagoAFavorDelSocio`,
`GastoPorProvision` y `ProvisionAcumulada`. Los ocho son obligatorios para habilitar el producto. La provisión se asienta por
producto: para separar la de cada tipo de cartera (productivo, consumo, inmobiliario, microcrédito, vivienda) se crea un
producto por tipo con sus cuentas de gasto y de provisión acumulada. La referencia de cuentas está en
`referencia-cuc-roles-de-credito.md`.

## 3. Qué bloquea una operación si falta

- **Sin pasos 1 y 2:** no hay asientos. El sistema rechaza el depósito, el retiro, el interés y el cargo sin crear nada.
- **Paso 4:** `FondoOrigen` bloquea el cobro de cargos de cliente, y `DividendosPorPagar` y `ExcedentesPorDistribuir`
  bloquean la declaración y el pago de excedentes. Las actividades de efectivo de ventanilla no las consulta todavía
  ninguna operación.
- **Sin paso 5:** el producto no tiene el rol y el renglón se rechaza, nombrando el rol que falta. No hay respaldo global.
- **Sin paso 5b:** el producto nace sin habilitar y no abre cuentas. `HabilitarProductoAhorro` lo rechaza si falta algún rol requerido y el mensaje los lista. Roles requeridos: `ReferenciaFondos`, `Control`, `InteresSobreAhorros`, `InteresCausadoPorPagar`, `IngresosPorCargos`, y `ControlSobregiro` si el producto permite sobregiro.
- **Sin paso 4 (`FondoOrigen`):** el cobro de un cargo de cliente se rechaza nombrando la actividad. El cargo del catálogo
  debe tener además su cuenta de ingreso: sin ella el cobro se rechaza.
- **Sin paso 5c:** el desembolso, el pago de cuotas, su reverso, la devolución del valor a favor, la ejecución del garante y la
  provisión diaria se rechazan nombrando el rol de crédito que falta. No hay respaldo global. Un producto con créditos que no
  tenga los roles de provisión detiene la provisión de la noche (se descarta el lote y queda en bitácora).
- **Sin paso 5e:** la compra de certificados, la devolución de aportes y el pago de excedentes se rechazan nombrando el rol
  que falta. No hay respaldo global.
- **Sin paso 5f:** el producto de aporte nace sin habilitar y no abre cuentas. `HabilitarProductoAporte` lo rechaza si falta
  algún rol y el mensaje los lista.
- **Excedentes:** un ejercicio no se reparte dos veces; el segundo reparto del mismo ejercicio se rechaza. Los ejercicios
  repartidos antes de esta versión no tienen ejercicio guardado y no quedan protegidos.
- **Sin paso 5d:** el producto de crédito nace sin habilitar y no recibe solicitudes. `HabilitarProductoCredito` lo rechaza si
  falta algún rol y el mensaje los lista.
- **Sin paso 6:** no hay IVA ni retención. Un producto que retiene no puede crearse con un grupo sin tramo.

El mensaje de rechazo siempre nombra la cuenta o el rol que falta: «El producto no tiene cuenta para el rol '…' y no hay
Configúrela antes de operar.»

## 4. Lo que hay que resolver en el primer arranque

- **Clave del administrador:** en Production el arranque necesita `SICAFIN_ADMIN_KEY` o `--Admin:Password`. Una caja que
  instala la aplicación sin esa variable no puede arrancar. Propuesta: pantalla de primer arranque que pida la clave del
  administrador y la guarde con el mismo cifrador.
- **Sin valores de la caja en el seed:** el nombre de la caja, los días de gracia y los servicios externos llegan vacíos.
  Mientras no se configuren, el sistema usa sus valores de respaldo: días de gracia 0 y tolerancia 0. El interés no depende de
  ningún día configurado: cada producto fija su periodo de abono.
- **Instalaciones existentes (migración de esta versión):** las operaciones de ahorro ya no usan los mapeos globales (DEAH,
  REAH, INAH, NDAH, RTAH, DVAH). Cada producto de ahorro necesita sus roles (paso 5) antes de operar. Hasta configurarlos, sus
  movimientos se rechazan nombrando el rol que falta, y el cierre nocturno se detiene en el interés, sin asentar nada. Es la
  regla de «sin asiento no hay movimiento», no un error silencioso. Los mapeos globales antiguos no se perdieron: su tabla se
  renombró a `MapeosContablesRetirados` y ninguna parte de la aplicación la lee; sirve de consulta para definir los roles.
  Al arrancar, los productos activos que no tienen los roles requeridos quedan sin habilitar (se registra el motivo); los que
  los tienen completos siguen operando. Un producto desactivado a mano no se reactiva solo.
- **Instalaciones existentes (créditos):** las operaciones de crédito ya no usan los mapeos globales (DECR, PCCR, INCR, MOCR,
  CGCR, SBCR, PRCR, PGCA). Cada producto de crédito necesita sus ocho roles (paso 5c). Al arrancar, los productos de crédito
  activos sin los ocho roles quedan sin habilitar y se registra el motivo; los créditos ya desembolsados siguen existiendo,
  pero no se les puede cobrar ni provisionar hasta configurar los roles.
- **Instalaciones existentes (aportes):** las operaciones de aportes ya no usan los mapeos globales (DECE, DVAP, EXAP, PGEX).
  Cada producto de aporte necesita sus dos roles (paso 5e) y el contador configura las actividades del paso 4. Al arrancar,
  los productos de aporte activos sin los dos roles quedan sin habilitar y se registra el motivo; las cuentas de aporte
  existentes siguen existiendo, pero no se les puede comprar certificados, devolver aportes ni pagar excedentes hasta
  configurar los roles.
- **Provisión de cartera:** corre cada noche y ajusta la provisión acumulada de cada crédito a su base del día. Las provisiones
  mensuales anteriores ya están en la acumulada, así que la primera corrida ajusta solo la diferencia.

## 5. Qué no hacer

- No copiar un plan de cuentas de otra instalación ni de un sistema anterior como valor por defecto. El plan lo decide el
  contador.
- No crear cuentas de prueba en una instalación de producción. Las pruebas usan su propio plan (`PlanContablePrueba`).
