# Arquitectura del MVP de SICAFIN

## 1. Limite del sistema

SICAFIN sera una aplicacion de escritorio local para una caja de ahorro. El MVP no incluira API web, multi-tenancy distribuido, OAuth/OIDC, Kafka, microservicios ni banca movil.

Es **multiusuario**: inicio de sesión local con roles y permisos (Administrador, Gerente, Contador, Cajero), bloqueo por intentos fallidos y auditoría por usuario en cada operación (quién creó, modificó, aprobó o cobró). Lo que no hay es multi-tenant: una instalación = una caja (oficina única `01 Matriz`, moneda única USD).

La base de datos inicial sera SQLite. La aplicacion podra evolucionar a un escenario cliente-servidor sin trasladar reglas de negocio a la interfaz.

## 2. Capas

### SICAFIN.Domain

Contiene reglas financieras puras y modelos del negocio:

```text
Common
Clientes
Productos
Ahorros
Aportes
Creditos
Caja
Catalogos
Personal
Seguridad
Contabilidad
```

No referencia UI, EF Core, SQLite, MediatR ni proveedores externos.

### SICAFIN.Application

Implementa casos de uso y coordina el dominio:

```text
Clientes
Productos
Ahorros
Aportes
Creditos
Caja
Catalogos
Personal
Contabilidad
Seguridad
Notificaciones
```

Cada caso de uso recibe un comando o consulta tipado, valida la entrada y usa puertos definidos por la aplicacion.

### SICAFIN.Infrastructure

Implementa los puertos:

```text
Persistence       EF Core + SQLite (5 migraciones)
Security          hash de credenciales y sesion
Reporting         QuestPDF y ClosedXML
Auditing          bitacora de operaciones
Logging           pendiente (sin Serilog aún)
```

### SICAFIN.Desktop

Es la aplicacion Avalonia. Usa MVVM y CommunityToolkit.Mvvm. Sus ViewModels llaman casos de uso; no contienen calculos financieros ni consultas directas a EF Core.

### SICAFIN.Tests

Contiene pruebas de dominio, aplicacion, infraestructura y arquitectura.

## 3. Modulos del MVP

### Clientes

Entidades principales:

```text
Cliente (ciclo de vida + OficialId del encargado)
IdentificadorCliente (cédula/RUC/pasaporte, UNIQUE global)
DireccionCliente (domicilio/negocio/referencia, una activa por tipo)
FamiliarCliente (familiar o referencia/garante)
CargoCliente (cargo aplicado: pendiente/pagado/exonerado/anulado)
Sucursal (oficina única 01 Matriz)
```

Casos de uso:

```text
RegistrarCliente / ActualizarCliente / ConsultarCliente / ListarClientes
AprobarCliente / RechazarCliente / CerrarCliente
SuspenderCliente / ReactivarCliente / RetirarCliente
AsignarOficialCliente
AgregarIdentificador / DesactivarIdentificador
AgregarDireccion / DesactivarDireccion
AgregarFamiliar / EliminarFamiliar
AplicarCargo / PagarCargo / ExonerarCargo / AnularCargo / ListarCargosCliente
CrearSucursal / ListarSucursales (reservado multi-oficina)
```

### Productos y catálogos

```text
ProductoAhorro (Vista/PlazoFijo/Programado, tasa anual, saldo mínimo)
ProductoCredito (tasa interés + mora con base 360/365, montos min/max, plazo máximo, garante)
ProductoAporte (certificados de aportación, valor nominal)
Cargo (inscripción/multa, monto fijo USD)
MedioPago (Efectivo/Transferencia/Cheque/Depósito)
ConfiguracionSistema (MONEDA=USD, NOMBRE_CAJA, ...)
Feriado (rangos no laborables + traslado de vencimientos)
```

### Ahorros

Entidades principales:

```text
CuentaAhorro (AHO-01-XXXXXX, tasa pactada en foto, saldo)
MovimientoAhorro (depósito/retiro/interés/cargo/retención, con turno/medio/referencia y fecha valor)
```

Casos de uso:

```text
AbrirCuentaAhorro
DepositarAhorro / RetirarAhorro (efectivo exige turno abierto)
CapitalizarInteres (tasa pactada, base 365, prorrateo diario)
CerrarCuentaAhorro (solo en cero)
ListarCuentasAhorro
```

### Aportes

```text
CuentaAporte (APO-01-XXXXXX, valor nominal en foto, certificados)
AbrirCuentaAporte / ComprarCertificados / CerrarCuentaAporte (devuelve el total)
```

### Creditos

Entidades principales:

```text
Credito (CRE-01-XXXXXX, foto de tasa/monto/plazo/base de mora)
CuotaCredito (tabla francesa: capital/interés/pagados/mora)
GaranteCredito (socio activo distinto al solicitante; ejecuta y amortiza)
GarantiaCredito (prenda: descripción + valor declarado)
TransaccionCredito (desembolso/pago/reversión con desglose validado capital/interés/mora/cargos)
CuotaRetirada (foto de pendientes al reestructurar)
```

Estados reales:

```text
Solicitado
Aprobado (genera la tabla francesa, primera cuota a 30 días)
Activo (desembolsado)
Pagado
Rechazado
```

Casos de uso:

```text
SolicitarCredito (valida rango/plazo del producto, hereda base de mora)
AgregarGarante / AgregarGarantia
AprobarCredito (exige garante si el producto lo pide)
RechazarCredito
DesembolsarCredito (efectivo sale de la ventanilla)
PagarCuota (orden mora -> cargos -> interés -> capital, con excedente opcional a favor)
ReversarPagoCredito (solo el último pago; devuelve efectivo + asiento espejo, cargos en LIFO)
EjecutarGarante (imputa a la deuda) / RegistrarPausaMora
CalificarMoraDiaria / GenerarProvisionMensual (asiento único)
SolicitarReestructura / AplicarReestructura (con foto de cuotas retiradas)
ListarCreditos / ListarCarteraVencida
```

### Caja (ventanilla)

```text
Caja (ventanilla física: Ventanilla 1, ...)
TurnoCaja (apertura con fondo, movimientos, cierre con conteo y diferencia)
AbrirTurno (una caja = un turno abierto) / CerrarTurno (sobrante/faltante auditado)
RegistrarMovimientoTurno / ListarCajas / ListarTurnos
```

Regla de ventanilla: todo movimiento en efectivo pasa por un turno abierto
(depósitos, retiros, pagos, desembolsos, compras de certificados); el turno
registra la entrada/salida en el mismo SaveChanges. Transferencia/cheque llevan
referencia y banco (el efectivo los rechaza).

### Personal

```text
Personal (cédula/celular UNIQUE, EsOficialCredito, enlace opcional a Usuario)
CrearPersonal / DesactivarPersonal (bloqueado con cartera vigente) / ListarPersonal
```

### Seguridad (multiusuario)

```text
Usuario (código, clave PBKDF2, bloqueo a 5 intentos, rol)
Rol (Administrador/Gerente/Contador/Cajero + roles propios)
Permisos (19: clientes.*, ahorros.*, creditos.*, contabilidad.*, reportes.ver, admin.*, catalogos.*)
AutenticarUsuario (sesión local) / RegistrarUsuario
BloquearUsuario / DesbloquearUsuario / DesactivarUsuario / CambiarClave / AsignarRol
CrearRol / DesactivarRol / ListarUsuarios / ListarRoles
```

Toda operación guarda quién la hizo (`CreadoPor/ModificadoPor` y campos
`AprobadoPor/CerradoPor/...` por agregado); el seed crea la sucursal `01`,
los roles base y el admin inicial.

### Amortizacion

El calculo se mantiene aislado del resto del sistema (solo sistema francés;
la alemana no se implementó):

```text
CalculadoraCredito (cuota fija en decimal puro, tasa mensual nominal, última cuota paga el saldo con interés devengado, AwayFromZero)
CalculadoraInteres (interés simple base 365 para capitalización de ahorros, AwayFromZero)
```

Las calculadoras no persisten informacion y no conocen clientes, usuarios ni reportes.

### Contabilidad

Entidades principales:

```text
CuentaContable
AsientoContable
Partida
PeriodoContable
CierreContable (candado por agencia + fecha)
```

Reglas:

- Cada asiento debe tener al menos un debito y un credito.
- El total de debitos debe ser igual al total de creditos.
- Los asientos publicados son inmutables.
- Una correccion se hace por reverso.
- La operacion financiera y su asiento se confirman en una misma transaccion.
- **Contabilidad automática**: cada operación de dinero genera su asiento
  publicado vía `Contabilizador` + `MapeoContable` (22 mapeos seed:
  DEAH/REAH/INAH/RTAH/DECE/DVAP/DECR/PCCR/INCR/MOCR/CGCR/PGCA/PGEX/PRCR/SBCR/EXAP/...), con
  `Origen` = operación y `OrigenId` = la cuenta/cargo/crédito.
  Sin mapeo o con período cerrado la caja sigue (asiento manual posterior);
  mapeo a cuenta inválida falla (config por corregir).
- **Cierres**: período mensual sin reapertura + candado por agencia y fecha
  (`CierreContable`); la fecha valor bloqueada devuelve error.

### Reportes

Implementados con QuestPDF (PDF) y ClosedXML (XLSX), con exportación desde ventanilla:

```text
LibroDiario (PDF + Excel)
BalanceComprobacion (PDF + Excel)
CarteraVencida (PDF)
TablaAmortizacion (PDF)
```

## 4. Dependencias permitidas

```text
Desktop -> Application
Desktop -> Infrastructure (composition root)
Application -> Domain
Application -> puertos propios
Infrastructure -> Application + Domain
Domain -> ninguna capa externa
Tests -> capas bajo prueba
```

Las dependencias se deben validar con NetArchTest.Rules (pendiente: sin paquete aún, revisión manual).

## 5. Orden de implementacion (estado)

1. Solucion y proyectos. ✅
2. Money, fechas, identificadores y errores de dominio. ✅
3. Clientes y sucursales (+ ecosistema: identificadores, direcciones,
   familiares, cargos al cliente, oficial encargado). ✅
4. Productos y cuentas de ahorro. ✅
5. Depositos, retiros y saldos (+ interés base 365). ✅
6. Productos y solicitudes de credito. ✅
7. Calculadora francesa. ✅ (alemana: no)
8. Desembolso y pagos (+ mora, reversión del último pago). ✅
9. Plan contable SEPS (49 cuentas) y asientos. ✅
10. Integracion de operaciones con contabilidad (Contabilizador). ✅
11. Reportes PDF y Excel. ✅
12. Seguridad multiusuario, auditoria y respaldos. ✅
    (seguridad, auditoría y respaldo `VACUUM INTO` listos)

## 6. Primera rebanada vertical

La primera funcionalidad completa debe ser:

```text
Registrar cliente
-> Abrir cuenta Ahorro a la vista
-> Registrar deposito
-> Generar asiento contable
-> Consultar estado de cuenta
```

Esta rebanada valida la comunicacion entre las capas antes de implementar todo credito.

## 7. Estado actual

- Build 0 errores/warnings; tests **306/306** (`dotnet test SICAFIN.Tests`).
- 5 migraciones EF Core (`Inicial`, `Fase5`, `FaseD3Mora`, `FaseD4Cartera`,
  `FaseD6Cierre`); 157 comandos/consultas con manejador; 49 registros en DI.
- Convención de código vigente en `docs/00-convencion-codigo.md`
  (POO rica + `Resultado<T>`, sin FluentValidation/Mapperly/FluentResults-lib).
- Fases de endurecimiento del dominio (F-D1 a F-D6): colecciones
  `IReadOnlyList`, auditables por verbos, dinero en `decimal` puro con
  `AwayFromZero`, mora con base configurable 360/365 y rango abierto,
  garante que amortiza, reestructura con foto histórica, RUC de naturales
  y jurídicas + provincia 30, fecha valor en movimientos, invariantes de
  cierre (mapeo, dividendo con rastro, auditoría coherente).
- Nivel 0 completo hasta persistencia: `Moneda`, `Fondo`, `GrupoImpuesto`
  (IVA 15% + Retención 2% con tramos), escalera SEPS (`CanastaMora` +
  9 `RangoMora` A1–E, E abierto), `CalendarioLaboral` (+ `EsInhabil` con
  feriados), `ServicioExterno`, `ProcesoProgramado` + `EjecucionProceso`
  (bitácora solo-insert), `ResumenAnual` inmutable; claves
  `DIAS_GRACIA_MORA=3`, `INICIO_ANIO_FISCAL=01-01` sembradas.
- Nivel 1 completo: `PropiedadServicioExterno` (secretos enmascarados,
  `****` conserva), `ParametroProceso`, `Sucursal.PadreId` con rechazo de
  ciclos (01 matriz); sin tablas nuevas para code_value (enums), bucket
  mapping (FK) ni flotantes/calendario comunal/PPI/x (diferidos).
- Nivel 2 completo: plan SEPS 63 cuentas (rama 2.5.05 impuestos SRI),
  22 mapeos, `TramoImpuesto` con cuentas debe/haber Detalle validadas,
  `Caja` con vigencia (apertura de turno la exige); cierre mensual sin
  reapertura + candado por agencia, feriado crear/desactivar (sin edición
  en activo). Diferidos: remesa entre agencias (puerta: agencia 02),
  jefe directo/foto de personal.
- Desktop: 10 pantallas (tablero, ventanilla, socios, colocaciones,
  captaciones, aportes, contabilidad, seguridad, turno, login); capa
  congelada durante las fases de backend, con conectores listos
  (comandos/consultas/DTOs vía MediatR).
- Decisiones fijas: oficina única `01`, USD, sin `CodigoLegacy` en el dominio
  (migración solo con scripts externos), enums en vez de `CodeValue`,
  sin borrado físico (desactivar/anular), dinero siempre con 2 decimales.
- Diferido con puerta definida: crédito grupal, tramos de desembolso,
  prorrateo multi-cargo, tasas variables, datatables, documentos/imágenes,
  ExternalId, transferencias entre sucursales, 2FA, SQLCipher, Serilog,
  LiveCharts2.
- Repo git en `SICAFIN/` con `.gitignore` (fuera `bin/`, `obj/`, `.idea/`,
  `*.db`/`*.sqlite`).
