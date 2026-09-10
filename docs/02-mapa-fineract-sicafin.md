# Mapa de conceptos Fineract a SICAFIN

Este documento define que se conserva como concepto financiero y que se simplifica para una aplicacion desktop.

| Fineract | SICAFIN | Tratamiento inicial |
|---|---|---|
| Client | Cliente | Agregado con ciclo de vida, historial y oficial encargado; cédula y RUC (natural/jurídica), provincia 30 |
| ClientIdentifier | IdentificadorCliente | Múltiple por cliente, UNIQUE global tipo+número |
| ClientAddress + Address | DireccionCliente | Colapsadas en una entidad, una activa por tipo |
| ClientFamilyMembers | FamiliarCliente | Familiar o referencia/garante |
| ClientCharge + ClientTransaction | CargoCliente + AbonoCargo | Pendiente/pagado/exonerado/anulado; efectivo por ventanilla; abono con fecha valor |
| Office | Sucursal | Oficina única `01 Matriz`; modelo listo multi-oficina; subordinación sin ciclos |
| GLAccount | CuentaContable | Plan SEPS 63, jerarquía en el código, solo Detalle mueve; desactivar exige cero movimientos |
| GLClosure | PeriodoContable + CierreContable | Candado mensual sin reapertura, con quién cerró; más candado por agencia+fecha |
| Staff | Personal + Cliente.OficialId | Empleado con flag oficial de crédito; cartera no huérfana (jefe/foto diferidos) |
| Holiday | Feriado | Rangos + traslado de vencimientos; crear/desactivar, sin edición |
| OfficeTransaction | No | Remesa inmutable; puerta: agencia 02 (origen/destino distintos) |
| TaxComponent | TramoImpuesto | % + historia + cuentas debe/haber Detalle validadas (IVA 15%, Retención 2%) |
| TaxGroupMappings | TramoEn(fecha) | start<=hoy<=end decide qué se cobra; sin tramo vigente sale sin impuesto |
| Teller/Cashier/CashierTxn | Caja/TurnoCaja/MovimientoCaja | Una caja = un turno abierto; vigencia exigida al abrir; cierre con diferencia |
| AppUser | Usuario | Multiusuario real: sesión local, bloqueo, roles |
| Role/Permission | Rol/Permisos | 19 permisos en catálogo |
| LoanProduct | ProductoCredito | Tasa interés+mora con base 360/365, montos, plazo, garante |
| Loan | Credito | Solicitado/Aprobado/Activo/Pagado/Rechazado; foto de base de mora; cuotas retiradas con historia |
| LoanSchedule | CuotaCredito | Tabla francesa en decimal puro generada al aprobar |
| LoanTransaction | TransaccionCredito | Desembolso/pago/reversión con desglose validado capital/interés/mora/cargos |
| LoanTransactionRelation | Reversión del último pago | Solo último pago; desembolso nunca; asiento espejo; cargos en LIFO |
| Guarantor | GaranteCredito | Socio activo distinto al solicitante; ejecuta e imputa a la deuda |
| LoanCollateral | GarantiaCredito | Prenda con avalúo y cobertura mínima exigible |
| SavingsProduct | ProductoAhorro | Vista/PlazoFijo/Programado |
| SavingsAccount | CuentaAhorro | Con tasa pactada en foto e interés base 365 |
| SavingsTransaction | MovimientoAhorro | Depósito/retiro/interés/cargo/retención con turno/medio/referencia y fecha valor |
| ShareProduct/ShareAccount | ProductoAporte/CuentaAporte | Certificados de aportación; dividendo con movimiento de pago |
| PaymentType/PaymentDetail | MedioPago + referencia/banco | Efectivo exige turno; no-efectivo lleva comprobante |
| GlobalConfiguration | ConfiguracionSistema | Clave/valor (MONEDA=USD, ...) + gracia mora e inicio fiscal |
| Currency | Moneda | USD fijo, 2 decimales, múltiplo 0.01 |
| Fund | Fondo | Aportes socios vs financiamiento externo (reporte, no contabilidad) |
| TaxGroup | GrupoImpuesto + TramoImpuesto | IVA 15% / Retención 2% con historia, sin borrar |
| DelinquencyRange/Bucket | RangoMora/CanastaMora | Escalera SEPS A1–E seed (E abierto); provisión editable de asiento único |
| WorkingDays | CalendarioLaboral | LUN–VIE + traslado; feriados en Feriado; `EsInhabil` combina ambos |
| ExternalService | ServicioExterno | Endpoint/parámetros; secretos en BD enmascarados |
| ExternalServiceProperties | PropiedadServicioExterno | Clave/valor hijas; secreto enmascarado, `****` conserva |
| Job/JobRunHistory | ProcesoProgramado/EjecucionProceso | Sin motor: corrida manual + bitácora solo-insert; parámetros JSON para reproceso parcial |
| JobParameter | ParametroProceso | Ingredientes hijos (tolerancia, moneda, cierre, oficina) |
| Code/CodeValue | Enums del dominio | Sin tablas: cada enum ES el code_value |
| Office (jerarquía) | Sucursal.PadreId | `null` = matriz; 01 matriz, agencias futuras |
| Address | DireccionCliente | Calle/líneas/recinto/ciudad/provincia/país/postal/GPS en una entidad |
| BucketMappings | RangoMora.CanastaId | El FK es el mapeo; provisión editable por caja |
| FloatingRatePeriods | No | Sin tasa variable (tasa fija pactada) |
| CalendarInstance | No | Sin banca comunal; puerta: crédito grupal |
| PPI likelihoods | No | Sin poverty lines; puerta: ficha CONAFIPS si la exigen |
| TableColumnCodeMapping | No | Sin x_tables; desplegables son enums validados en factory |
| GLAnnualSummary | ResumenAnual | Inmutable (año+cuenta+oficina); cálculo auto en el cierre real |
| FloatingRate | Tasa fija por producto | Sin tasas ajustables |
| Cache | Sin caché | Saldos siempre calculados, maestros estáticos en memoria |
| Datatable (x_registered) | No | Fichas específicas cuando el regulador las pida |
| Holiday | Feriado | Rangos + traslado de vencimientos |
| Charge | Cargo | Definición de monto fijo USD (aplicación: cargos al cliente) |
| GLAccount | CuentaContable | Plan SEPS, jerarquía en el código, descripción |
| JournalEntry | AsientoContable | Manual + automático (Contabilizador por MapeoContable) |
| ProductToGLAccountMapping | MapeoContable | 22 mapeos seed (producto → global); debe ≠ haber |
| Rate | Tasa | Fija por producto (francesa mensual); sin flotantes |
| Business date | FechaOperativa | Servicio de aplicación (`Hoy`) |
| Command handler | Caso de uso | Comandos/consultas y handlers tipados (MediatR) |
| Tenant context | Contexto de instalacion | Una instalación desktop = una caja |
| COB jobs | Procesos operativos | Manuales por caso de uso (sin scheduler) |
| Domain events | Eventos internos | Publicados por UnitOfWork post-commit, sin broker |
| REST API resource | ViewModel / comando UI | Interacción desktop |
| Liquibase | EF Core Migrations | 5 migraciones (`Inicial`, `Fase5`, `FaseD3Mora`, `FaseD4Cartera`, `FaseD6Cierre`) |
| EclipseLink/JPA | EF Core | Persistencia .NET + SQLite |
| OAuth/OIDC/JWT | Sesión y roles locales | Multiusuario sin servidor de identidad |

## Conceptos que no se portan inicialmente

- Multi-tenancy por datasource (una instalación = una caja, **multiusuario** sí).
- REST y clientes Java.
- Feign y OpenAPI generado.
- Kafka, Avro y mensajeria distribuida.
- Scheduler/batch (jobs, COB): procesos por caso de uso.
- Caché distribuida, S3/SMS/Email externos.
- Tasas flotantes, datatables dinámicas.
- Creditos progresivos.
- Creditos de capital de trabajo.
- Inversionistas y transferencia de activos.
- OAuth/OIDC y doble factor.
- Crédito grupal y tramos de desembolso.
- Despliegue WAR/Tomcat.

## Regla de migracion

No se traducira una clase Java en una clase C# automaticamente. Cada elemento se analizara en este orden:

1. Que regla de negocio representa.
2. Que datos necesita.
3. Que estado modifica.
4. Que asiento contable produce.
5. Que caso de uso lo invoca.
6. Que parte es irrelevante para una app desktop.

## Dependencias funcionales

```mermaid
flowchart TD
    Clientes --> Ahorros
    Clientes --> Creditos
    Ahorros --> Contabilidad
    Creditos --> Amortizacion
    Creditos --> Contabilidad
    Cargos --> Ahorros
    Cargos --> Creditos
    Tasas --> Ahorros
    Tasas --> Creditos
    Contabilidad --> Reportes
    Ahorros --> Reportes
    Creditos --> Reportes
```
