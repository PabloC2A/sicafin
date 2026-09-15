# 04.2 — Análisis Comparativo: Fineract Client vs SICAFIN Cliente / Socio

Este documento analiza la correspondencia arquitectónica y funcional entre el modelo de **Client** en **Apache Fineract** y la implementación del agregado **Cliente / Socio** en **SICAFIN**.

---

## 1. Nomenclatura y Lenguaje Ubicuo (DDD)

- **En el Backend Técnico (`SICAFIN.Domain`, `SICAFIN.Application`, `SICAFIN.Infrastructure`)**:
  Se adopta la nomenclatura **`Cliente`** (`Cliente`, `IClienteRepositorio`, `ClienteRepositorio`, `NumeroCliente` con formato `CLI-01-000001`). Esto preserva una correspondencia directa 1:1 con las tablas, servicios y conceptos de Apache Fineract (`m_client`, `ClientIdentifier`, `ClientAddress`, `ClientCharge`).
- **En la Capa de Presentación y Dominio Cooperativo (`SICAFIN.Desktop`, UI)**:
  Se expone la denominación **`Socio`**, alineada a la realidad jurídica y cultural de las cooperativas de ahorro y crédito reguladas por la SEPS en Ecuador, donde los depositantes y prestatarios son socios copropietarios de la entidad.

---

## 2. Resumen Comparativo de Capacidades

| Dimensión Funcional | Apache Fineract (`Client`) | SICAFIN (`Cliente / Socio`) | Estado en SICAFIN |
| :--- | :--- | :--- | :--- |
| **Identificador Primario** | `Long` autonumérico (`id`) | `Guid` nativo v7 (`Guid.CreateVersion7()`) | **Superior en C# 14**: Claves ordenadas temporalmente que eliminan fragmentación en B-Trees. |
| **Código Operativo** | `account_no` generado (`accountNumber`) | `NumeroCliente` correlativo (`CLI-01-000001`) | **Implementado**: Secuencia atómica por oficina `ISecuenciaNumeroCliente`. |
| **Estados de Ciclo de Vida** | 7 estados (Pending, Active, Closed, Rejected, Withdrawn, Transfer In Progress, Transfer On Hold) | 6 estados (Pendiente, Activo, Cerrado, Rechazado, Suspendido, Retirado) | **Implementado**: Ciclo de vida completo adaptado a cooperativa local sin transferencias externas. |
| **Auditoría de Estados** | Campos de auditoría por tabla | `HistorialEstados` (`IReadOnlyList<CambioEstadoCliente>`) | **Implementado**: Bitácora inmutable con usuario responsable, fecha UTC y motivo. |
| **Identificadores Legales** | `Set<ClientIdentifier>` flexible | `IReadOnlyList<IdentificadorCliente>` | **Implementado**: Clave única global `(Tipo, Numero)` equivalente a `unique_identifier_key`. |
| **Validación de Identidad** | Sin validación algorítmica específica | Validación de Cédula y RUC ecuatoriano | **Implementado**: Algoritmo de módulo 10 y 11 para naturales, jurídicas y sector público. |
| **Direcciones** | `ClientAddress` + `Address` | `IReadOnlyList<DireccionCliente>` | **Implementado**: Una dirección activa por tipo (domicilio, negocio, referencia). |
| **Familiares y Referencias** | `ClientFamilyMembers` (`m_family_members`) | `IReadOnlyList<FamiliarCliente>` | **Implementado**: Parentesco, datos de contacto, dependencia económica y rol garante. |
| **Cargos al Cliente** | `ClientCharge` + `ClientTransaction` | `CargoCliente` + `AbonoCargo` | **Implementado**: Cargos con estados (Pendiente, Pagado, Exonerado, Anulado) y cobro en ventanilla. |
| **Oficial Asignado** | `staff_id` (`Staff`) | `OficialId` (`Personal`) | **Implementado**: Validación de cartera no huérfana (`TieneClientesVigentesAsync`). |
| **Auditoría de Comandos** | `m_portfolio_command_source` | `AuditoriaComando` + `AuditLoggingBehavior` | **Implementado**: Pipeline transversal de MediatR para auditoría integral. |
| **Separación Lectura / Escritura** | `ClientReadPlatform` vs `ClientWritePlatform` | CQRS (Consultas DTO vs `IClienteRepositorio`) | **Estándar Oficial**: Read model proyectado a DTOs sin saturar el `ChangeTracker`. |

---

## 3. Detalle de Arquitectura y Patrones

### 3.1 Ciclo de Vida y Métodos Verbo
A diferencia de un modelo anémico con setters públicos, la entidad `Cliente` expone métodos verbo que garantizan las transiciones válidas de estado y registran automáticamente el historial de cambios:

```text
               ┌───────────────┐
               │   PENDIENTE   │
               └───┬───────┬───┘
                   │       │
       Aprobar()   │       │   Rechazar()
                   ▼       ▼
           ┌──────────┐ ┌──────────┐
           │  ACTIVO  │ │RECHAZADO │
           └──┬───┬───┘ └──────────┘
              │   │
  Suspender() │   │ Cerrar() / Retirar()
              ▼   ▼
        ┌───────────┐ ┌───────────┐
        │SUSPENDIDO │ │  CERRADO  │
        └─────┬─────┘ │/ RETIRADO │
              │       └───────────┘
 Reactivar()  │
              ▼
        ┌───────────┐
        │  ACTIVO   │
        └───────────┘
```

### 3.2 Ecosistema Relacional del Cliente
1. **Identificadores (`IdentificadorCliente`)**:
   - Soporta Cédula, RUC, Pasaporte y documentos secundarios.
   - Restricción de unicidad estricta para evitar duplicidad de socios en la institución.
2. **Direcciones (`DireccionCliente`)**:
   - Soporte para domicilio personal, actividad económica y referencias geográficas.
   - Regla Fineract: sólo una dirección activa simultáneamente por cada tipo.
3. **Núcleo Familiar y Referencias (`FamiliarCliente`)**:
   - Información de dependientes y garantes potenciales para la evaluación de crédito.
4. **Cargos al Cliente (`CargoCliente`)**:
   - Administración de cuotas de ingreso, multas o cargos administrativos con trazabilidad de abonos y exoneraciones auditadas.

---

## 4. Alineación CQRS: Read Platform vs Write Model

Siguiendo la arquitectura probada de Fineract:
- **Write Platform (Dominio)**:
  `IClienteRepositorio` es responsable de la consistencia de los agregados. Recupera la entidad `Cliente` por su ID o documento para ejecutar operaciones de negocio (`Aprobar`, `Actualizar`, `AgregarIdentificador`, `AplicarCargo`) y confirma los cambios mediante el `UnitOfWork`.
- **Read Platform (Aplicación / UI)**:
  Las consultas de listados paginados y búsquedas para la interfaz gráfica no deben hidratar el agregado completo en memoria. Se resuelven mediante consultas LINQ directas con `.AsNoTracking()` que proyectan de forma eficiente a `ClienteDto` o `ClienteListadoDto`.

Esta separación garantiza un rendimiento óptimo de la aplicación de escritorio bajo miles de registros de socios y mantiene el modelo de dominio libre de dependencias de presentación.
