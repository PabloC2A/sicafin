# 01.3 — Servicios Transversales, Seguridad e Inmutabilidad

Este documento define la arquitectura de los servicios transversales de **SICAFIN**: seguridad perimetral y de acceso, auditoría regulatoria, inmutabilidad de registros financieros e integridad de datos contables.

---

## 1. Seguridad y Control de Acceso (RBAC)

El sistema financiero exige autenticación y autorización estrictas, garantizando que cada acción operativa sea trazable a un operador identificado.

### 1.1 Hash Criptográfico de Contraseñas
- **Algoritmo**: PBKDF2 (Password-Based Key Derivation Function 2) con HMAC-SHA256.
- **Parámetros**: Salt criptográfico aleatorio de 16 bytes y mínimo 100,000 iteraciones.
- **Prevención de Ataques de Tiempo**: La comparación de hashes se realiza obligatoriamente mediante `CryptographicOperations.FixedTimeEquals(...)` para evitar ataques de canal lateral basados en tiempo de respuesta.
- **Desacoplamiento**: El contrato `ICifradorClaves` se declara en `SICAFIN.Domain.Seguridad` y se implementa en `SICAFIN.Infrastructure`.

### 1.2 Matriz de Roles y Permisos Atómicos
- Los roles de usuario (`Administrador`, `Gerente`, `Contador`, `Cajero`, `OficialCredito`) representan agrupaciones de permisos.
- El sistema cuenta con **19 permisos atómicos** (`Permisos.cs`), tales como:
  - `Clientes.Ver`, `Clientes.Crear`, `Clientes.Aprobar`, `Clientes.Desactivar`
  - `Creditos.Solicitar`, `Creditos.Aprobar`, `Creditos.Desembolsar`, `Creditos.Pagar`
  - `Ahorros.Aperturar`, `Ahorros.Depositar`, `Ahorros.Retirar`
  - `Caja.Abrir`, `Caja.Cerrar`, `Caja.Ajustar`
  - `Contabilidad.Ver`, `Contabilidad.Asentar`, `Contabilidad.CerrarPeriodo`
  - `Seguridad.AdministrarUsuarios`, `Catalogos.Administrar`

---

## 2. Auditoría Transaccional Regulatoria

Para cumplir con las normas de control interno de la SEPS y auditoría externa, toda mutación sobre el estado del sistema queda registrada de manera no repudiable.

### 2.1 Entidad `AuditoriaComando`
Equivalente funcional a `m_portfolio_command_source` de Apache Fineract, cada registro almacena:
- `Id`: Identificador único UUIDv7 (`Guid.CreateVersion7()`).
- `Usuario`: Nombre de usuario del operador que solicitó la operación.
- `Comando`: Nombre del comando ejecutado (ej. `AprobarCredito`, `PagarCuota`, `RegistrarAsientoManual`).
- `PayloadJson`: Representación JSON serializada del comando y sus parámetros.
- `FechaOperativa`: Fecha del calendario de negocio de la cooperativa (`DateOnly`).
- `EjecutadoEn`: Marca temporal técnica en UTC (`DateTime.UtcNow`).
- `EsExitoso`: Indicador booleano de éxito o fallo del comando.
- `Error`: Detalle del error o excepción en caso de rechazo.

### 2.2 Registro Automático vía `AuditLoggingBehavior`
El registro no se programa manualmente en los handlers. Se ejecuta automáticamente en el pipeline de MediatR mediante `AuditLoggingBehavior<TRequest, TResponse>`, asegurando que ningún comando que modifique el estado omita la auditoría.

---

## 3. Inmutabilidad Financiera

En un sistema financiero contable, **está terminantemente prohibido el borrado físico (`DELETE`) o la edición arbitraria (`UPDATE`) de hechos económicos pasados**.

### 3.1 Bajas Lógicas y Métodos Verbo
- Toda baja o retiro es lógico mediante transiciones de estado: `Desactivar()`, `Suspender()`, `Cerrar()`, `Anular()`.
- Los registros preservan su histórico íntegro para inspecciones tributarias o judiciales.

### 3.2 Corrección Exclusiva por Reverso
- Un pago de crédito o movimiento de caja liquidado no se edita.
- Para subsanar un error operativo, se ejecuta una operación de **Reverso**, la cual:
  1. Marca la transacción original como reversada.
  2. Genera un contra-asiento contable espejo que anula el impacto financiero del asiento original.
  3. Reestablece los saldos y cuotas a su estado anterior en una sola transacción atómica.

### 3.3 Interceptor de Inmutabilidad (`InmutabilidadFinancieraInterceptor`)
A nivel de Entity Framework Core, un interceptor inspecciona el `ChangeTracker` antes de guardar cambios:
```csharp
// Si se detecta un intento de Modificación o Eliminación sobre una entidad financiera protegida:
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

## 5. Logging Estructurado con Serilog

- **Plantillas de Mensaje Semánticas**: En lugar de concatenar cadenas, se utilizan parámetros con nombre:
  ```csharp
  logger.LogInformation("Crédito {CreditoId} aprobado por {Usuario} por un monto de {Monto}", creditoId, usuario, monto);
  ```
- **Niveles de Severidad**:
  - `Information`: Transacciones y eventos de negocio exitosos.
  - `Warning`: Intentos de acceso denegados, validaciones de negocio rechazadas, reintentos.
  - `Error`: Fallos de base de datos, violaciones de integridad o errores no controlados.
- **Sin Swallow de Excepciones**: Toda excepción capturada en infraestructura debe registrarse con su stack trace completo (`logger.LogError(ex, "Mensaje...")`).
