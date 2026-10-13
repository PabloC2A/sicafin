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
| 3 | Mapeos por operación de cargos, certificados y créditos. Las operaciones de ahorro no usan mapeos globales | `CrearMapeoContable(ProductoId, Operacion, CuentaDebeCodigo, CuentaHaberCodigo, Descripcion, UsuarioId)` | Existe |
| 4 | Actividad financiera de ventanilla | `CrearMapeoActividadFinanciera(Actividad, CuentaCodigo, UsuarioId)` | **Falta** |
| 5 | Mapeos por rol de cada producto | `CrearMapeoRolProducto(ProductoId, Rol, CuentaCodigo, MedioPagoId?, UsuarioId)` | **Falta** |
| 6 | Grupos de impuesto y sus tramos (tarifa y cuentas) | `CrearGrupoImpuesto(Nombre, Descripcion, UsuarioId)` y `AgregarTramoImpuesto(GrupoId, Nombre, Porcentaje, VigenteDesde, VigenteHasta, CuentaDebeCodigo, CuentaHaberCodigo, UsuarioId)` | **Faltan** |
| 7 | Nombre de la caja y días de gracia | `ActualizarConfiguracion` | Revisar |
| 8 | Parámetros de proceso (tolerancia de mora, oficina) | `DefinirParametroProceso` | Revisar |
| 9 | Servicios externos, si la caja los usa | `CrearServicioExterno` y `DefinirPropiedadServicio` | Revisar |

Roles de cada producto que usa el paso 5: `ReferenciaFondos` (puede tener una cuenta por canal de pago), `Control`,
`InteresSobreAhorros` (gasto del devengo), `InteresCausadoPorPagar` (intereses causados por pagar), `IngresosPorCargos`,
`IngresosPorPenalidades` y `ControlSobregiro`. Cada producto necesita sus roles: no hay cuentas de respaldo. Un producto que
permita sobregiro debe tener el rol de sobregiro. La referencia de cuentas del catálogo de la SEPS está en
`referencia-cuc-roles-de-ahorro.md`.

## 3. Qué bloquea una operación si falta

- **Sin pasos 1 a 3:** no hay asientos de ahorro. El sistema rechaza el depósito, el retiro, el interés y el cargo sin
  crear nada.
- **Paso 4:** hoy no bloquea. Ninguna operación de producción consulta la actividad de efectivo de ventanilla todavía; el
  paso queda listo para cuando se use.
- **Sin paso 5:** el producto no tiene el rol y el renglón se rechaza, nombrando el rol que falta. No hay respaldo global.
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
  regla de «sin asiento no hay movimiento», no un error silencioso. Los mapeos globales antiguos quedan en la base sin uso
  para ahorro; el contador decide si los retira.
- **Provisión de cartera:** corre cada noche y ajusta la provisión acumulada de cada crédito a su base del día. Las provisiones
  mensuales anteriores ya están en la acumulada, así que la primera corrida ajusta solo la diferencia.

## 5. Qué no hacer

- No copiar un plan de cuentas de otra instalación ni de un sistema anterior como valor por defecto. El plan lo decide el
  contador.
- No crear cuentas de prueba en una instalación de producción. Las pruebas usan su propio plan (`PlanContablePrueba`).
