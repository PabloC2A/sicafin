# 01.3 — Servicios Transversales, Seguridad e Inmutabilidad

Este documento define la arquitectura de los servicios transversales de **SICAFIN**: seguridad perimetral y de acceso (RBAC), auditoría regulatoria, inmutabilidad de hechos económicos, integridad contable y respaldo físico de la base de datos.

---

## 1. Seguridad y Control de Acceso (RBAC)

El sistema financiero exige autenticación, autorización y no repudio estrictos, garantizando que cada mutación operativa sea atribuible a un operador con permisos válidos.

### 1.1 Hash Criptográfico de Contraseñas
- **Algoritmo**: PBKDF2 (Password-Based Key Derivation Function 2) con HMAC-SHA256.
- **Parámetros**: Salt criptográfico aleatorio de 16 bytes y mínimo 100,000 iteraciones.
- **Prevención de Ataques de Tiempo**: La comparación de hashes se realiza obligatoriamente mediante `CryptographicOperations.FixedTimeEquals(...)` para neutralizar ataques de canal lateral (*timing attacks*).
- **Abstracción e Implementación**:
  - Contrato de dominio: `ICifradorClaves` en `SICAFIN.Domain.Seguridad`.
  - Implementación concreta: `CifradorClavesPbkdf2` en `SICAFIN.Infrastructure.Seguridad`.

### 1.2 Catálogo Canónico de 19 Permisos Atómicos
Definidos centralmente como constantes en `SICAFIN.Domain.Seguridad.Permisos`:

| Categoría | Permiso | Código Canónico | Descripción |
| :--- | :--- | :--- | :--- |
| **Socios / Clientes** | Crear | `clientes.crear` | Registro de nuevos socios y personas naturales/jurídicas. |
| | Editar | `clientes.editar` | Modificación de datos generales, direcciones y familiares. |
| | Aprobar | `clientes.aprobar` | Aprobación del ingreso del socio a la cooperativa. |
| | Cerrar | `clientes.cerrar` | Cierre o desafiliación de socios. |
| | Consultar | `clientes.consultar` | Búsqueda y visualización de padrón y expedientes. |
| **Ahorros / DPF** | Operar | `ahorros.operar` | Apertura, depósitos, retiros, retención SRI, constitución y liquidación de DPF. |
| | Consultar | `ahorros.consultar` | Consulta de libretas, saldos y certificados DPF. |
| **Créditos** | Solicitar | `creditos.solicitar` | Registro y simulación de solicitudes de crédito y garantes. |
| | Aprobar | `creditos.aprobar` | Aprobación de créditos y emisión de tabla francesa definitiva. |
| | Desembolsar | `creditos.desembolsar` | Entrega de fondos y activación del crédito. |
| | Consultar | `creditos.consultar` | Consulta de saldos, cuotas, mora y estados de cuenta. |
| **Contabilidad** | Registrar | `contabilidad.registrar` | Creación y asentamiento de asientos contables por partida doble. |
| | Cerrar | `contabilidad.cerrar` | Cierre mensual y anual de periodos fiscales. |
| | Consultar | `contabilidad.consultar` | Consulta del plan de cuentas (SEPS) y balance de comprobación. |
| **Reportes** | Ver | `reportes.ver` | Visualización y exportación de reportes PDF y hojas Excel. |
| **Administración** | Usuarios | `admin.usuarios` | Alta, bloqueo y reseteo de credenciales de operadores. |
| | Roles | `admin.roles` | Mantenimiento de roles y asignación de permisos. |
| **Catálogos** | Consultar | `catalogos.consultar` | Lectura de monedas, sucursales, medios de pago y cargos. |
| | Gestionar | `catalogos.gestionar` | Configuración y actualización de productos financieros y tasas. |

### 1.3 Roles Estructurales Sembrados (`SeedRoles`)
La infraestructura inicializa deterministamente 4 roles canónicos (`SICAFIN.Infrastructure.Seeds.SeedRoles`):
1. **`Administrador`**: Control total del sistema (`Permisos.Todos()`).
2. **`Gerente`**: Operación general financiera y aprobación de cartera sin administración de usuarios (16 permisos).
3. **`Contador`**: Operación financiera y contable sin atribución de aprobar créditos ni cerrar socios (11 permisos).
4. **`Cajero`**: Operación de ventanilla: depósitos, cobro de cuotas, retiros y consulta (8 permisos).

### 1.4 Autorización y Anti-Suplantación en Pipeline (`AutorizacionBehavior`)
La seguridad no se confía a la interfaz de usuario. Cada comando o consulta pasa por `AutorizacionBehavior<TRequest, TResponse>` en `SICAFIN.Application.Common.Behaviors`:

1. **Permitir Anónimo**: Si la petición tiene el atributo `[PermitirAnonimo]`, se ejecuta sin sesión (ej. `IniciarSesionComando`).
2. **Verificación de Autenticación**: Si no es anónimo y `usuarioActual.Autenticado` es falso, rechaza de inmediato con `DomainError.Forbidden(...)`.
3. **Comprobación de Permiso**: Si el comando está decorado con `[RequierePermiso("permiso.codigo")]`, valida que la sesión posea dicho permiso.
4. **Validación Anti-Suplantación**: Si el comando declara propiedades de autor (`UsuarioId` o `EjecutadoPor`), el pipeline verifica estrictamente que coincidan con `usuarioActual.Codigo`. De existir discordancia, la operación se aborta.

---

## 2. Auditoría Transaccional Regulatoria

Para cumplir con las normas de control interno de la SEPS y auditoría forense externa, toda mutación sobre el estado del sistema queda registrada de manera no repudiable.

### 2.1 Raíz Agregada `AuditoriaComando`
Equivalente funcional a `m_portfolio_command_source` de Apache Fineract, modelado en `SICAFIN.Domain.Auditoria.AuditoriaComando`:
- `Id`: Identificador único UUIDv7 (`Guid.CreateVersion7()`).
- `CreadoEn`: Marca de tiempo UTC (`DateTime.UtcNow`).
- `UsuarioId`: Identificador del operador autenticado.
- `Accion`: Nombre de la operación ejecutada (ej. `AprobarCredito`, `LiquidarDpf`, `RegistrarAsiento`).
- `Entidad`: Nombre del agregado o bounded context afectado (ej. `Credito`, `CuentaAhorro`).
- `EntidadId`: Identificador opcional del registro intervenido.
- `Trama`: Representación serializada JSON de los parámetros y datos del comando.
- `AgenciaCodigo`: Código de la agencia física desde donde se originó la operación.
- `FechaOperativa`: Fecha del calendario de negocio de la institución (`DateOnly`).
- `Exitoso`: Indicador booleano del resultado.
- `Error`: Mensaje de excepción o rechazo en caso de fallo.

### 2.2 Registro Automático vía `AuditLoggingBehavior`
El registro se realiza como el primer eslabón del pipeline MediatR (`AuditLoggingBehavior<TRequest, TResponse>`). Al registrarse antes de `AutorizacionBehavior` y `ValidationBehavior`, garantiza que incluso los intentos de acceso no autorizado queden auditados en la base de datos con su respectivo motivo de rechazo.

---

## 3. Inmutabilidad Financiera

En un sistema financiero contable, **está terminantemente prohibido el borrado físico (`DELETE`) o la edición arbitraria (`UPDATE`) de hechos económicos pasados**.

### 3.1 Bajas Lógicas y Métodos Verbo
- Toda baja o retiro es lógico mediante transiciones de estado: `Desactivar()`, `Suspender()`, `Cerrar()`, `Anular()`.
- Los registros preservan su histórico íntegro para inspecciones tributarias o judiciales.

### 3.2 Corrección Exclusiva por Reverso
- Un pago de crédito, depósito de ahorros o movimiento de caja liquidado no se edita.
- Para subsanar un error operativo, se ejecuta una operación de **Reverso**, la cual:
  1. Marca la transacción original como reversada.
  2. Genera un contra-asiento contable espejo que anula el impacto financiero del asiento original.
  3. Reestablece los saldos y cuotas a su estado anterior en una sola transacción atómica.

### 3.3 Interceptor de Inmutabilidad (`InmutabilidadFinancieraInterceptor`)
A nivel de Entity Framework Core, un interceptor inspecciona el `ChangeTracker` antes de guardar cambios:
```csharp
if (entry.State is EntityState.Modified or EntityState.Deleted)
{
    throw new InvalidOperationException("Violación de inmutabilidad: las transacciones financieras confirmadas no pueden ser alteradas.");
}
```

---

## 4. Integridad Contable y Partida Doble

### 4.1 Regla Sagrada de Cuadratura
Ningún asiento contable publicado puede registrarse si la sumatoria de débitos difiere de la de créditos:
$$\sum \text{Debe} = \sum \text{Haber}$$

### 4.2 Interceptor de Integridad (`IntegridadContableInterceptor`)
Antes de persistir cualquier asiento contable con estado `Publicado`:
1. Verifica que el asiento contenga al menos dos partidas (al menos una al debe y una al haber).
2. Comprueba que `TotalDebe == TotalHaber` utilizando aritmética exacta `decimal`.
3. Si el asiento está desbalanceado, aborta la transacción y lanza una excepción de integridad contable.

---

## 5. Respaldo Físico de Base de Datos (`IServicioRespaldo`)

Para salvaguardar la información contra fallos de disco o incidentes operativos:

### 5.1 Mecanismo Online `VACUUM INTO`
El contrato `IServicioRespaldo` (en `SICAFIN.Application.Respaldo`) es implementado en `SICAFIN.Infrastructure.Respaldo.ServicioRespaldo`.
- **Comando SQL**: Ejecuta la instrucción nativa de SQLite:
  ```sql
  VACUUM INTO '{destino}/sicafin-yyyyMMdd-HHmmss.db'
  ```
- **Garantías Técnicas**:
  1. **Consistencia ACID**: Genera una copia compacta, completa y libre de bloqueos sin interrumpir las operaciones de ventanilla concurrentes.
  2. **Timestamped**: Cada respaldo incluye marca de tiempo UTC en el nombre de archivo.
  3. **Invocación al Cierre**: El proceso de cierre operativo o el administrador pueden dispararlo de manera programada o bajo demanda.

---

## 6. Logging Estructurado con Serilog

- **Plantillas de Mensaje Semánticas**: En lugar de concatenar cadenas, se utilizan parámetros con nombre:
  ```csharp
  logger.LogInformation("Crédito {CreditoId} aprobado por {Usuario} por un monto de {Monto}", creditoId, usuario, monto);
  ```
- **Niveles de Severidad**:
  - `Information`: Transacciones y eventos de negocio exitosos.
  - `Warning`: Intentos de acceso denegados, validaciones de negocio rechazadas, reintentos.
  - `Error`: Fallos de base de datos, violaciones de integridad o errores no controlados.
- **Sin Swallow de Excepciones**: Toda excepción capturada en infraestructura debe registrarse con su stack trace completo (`logger.LogError(ex, "Mensaje...")`).
