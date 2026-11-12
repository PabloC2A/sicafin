# SICAFIN — Sistema Contable Financiero para Cajas de Ahorro

SICAFIN es una aplicación de escritorio moderna de alto rendimiento para cajas de ahorro y cooperativas de crédito ecuatorianas (reguladas por la SEPS). Toma como referencia conceptual y funcional a **Apache Fineract**, implementando una **Clean Architecture** pura y robusta en **.NET 10.0 LTS** y **C# 14**.

---

## 🏛️ Arquitectura de Software

La solución sigue rigurosamente los principios de **Clean Architecture**, **Domain-Driven Design (DDD)** y **CQRS (Command Query Responsibility Segregation)** con separación estricta entre modelos de escritura y lectura.

```text
┌──────────────────────────────────────────────────────────────────────────────────┐
│                          UI / PRESENTACIÓN (SICAFIN.Desktop)                     │
│  Avalonia UI 12.x │ Material.Icons │ CommunityToolkit.Mvvm │ QuestPDF           │
└────────────────────────────────────────┬─────────────────────────────────────────┘
                                         │ Comandos / Consultas
                                         ▼
┌──────────────────────────────────────────────────────────────────────────────────┐
│                         APLICACIÓN (SICAFIN.Application)                         │
│  MediatR (CQRS Bus) │ FluentValidation │ Serilog       │ Manejo Explícito Errores│
│  Pipeline Behaviors: ValidationBehavior │ AuditLoggingBehavior │ Tracing         │
└────────────────────────────────────────┬─────────────────────────────────────────┘
                                         │
                    ┌────────────────────┴────────────────────┐
                    ▼                                         ▼
┌───────────────────────────────────────┐ ┌────────────────────────────────────────┐
│         DOMINIO (SICAFIN.Domain)      │ │   INFRAESTRUCTURA (SICAFIN.Infrastructure)│
│  Reglas de Negocio Puras, Agregados,  │ │  EF Core 10.x │ SQLite + SQLCipher     │
│  Value Objects, Enums y Domain Events │ │  AES-256 en reposo │ Serilog           │
│  (Socios/Clientes, Ahorros, Cartera,  │ │  QuestPDF │ ClosedXML │ Cripto PBKDF2  │
│  Caja, Contabilidad, DPF, Seguros)    │ │  Interceptors: Integridad/Inmutabilidad│
└───────────────────────────────────────┘ └────────────────────────────────────────┘
```

---

## 🚀 Estado del Proyecto

- **Compilación**: 0 errores, 0 advertencias (`<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`).
- **Pruebas Automatizadas**: organizadas por tipo (unidad, arquitectura, integración, extremo a extremo e interfaz); se corren con `./scripts/pruebas.ps1 <tipo>`. Ver [docs/pruebas.md](docs/pruebas.md).
- **Runtime y Lenguaje**: **.NET 10.0 LTS** (`net10.0`) con **C# 14** (`<LangVersion>14.0</LangVersion>` en `Directory.Build.props`; SDK fijado en `global.json`).
- **Persistencia y Seguridad en Reposo**: Base de datos SQLite embebida cifrada al 100% con **SQLCipher AES-256** mediante `Microsoft.EntityFrameworkCore.Sqlite.Core` y `SQLitePCLRaw.bundle_e_sqlcipher`.
- **Esquema Relacional**: 22 migraciones EF Core sincronizadas (la última, `LibroMovimientosAhorro`) y 53 clases de configuración `IEntityTypeConfiguration<T>`.
- **Casos de Uso**: 165 comandos y consultas cableados con MediatR y orquestados mediante Unit of Work y repositorios atómicos.
- **Alineación Fineract**: Mapeo completo del ecosistema cliente (identificadores, direcciones, familiares, cargos), cartera con amortización francesa, escalera SEPS de mora (A1–E), provisión mensual y contabilidad automatizada por partida doble.

---

## 💼 Módulos Funcionales

1. **Socios / Clientes**:
   - Padrón operativo con ciclo de vida completo (Pendiente, Activo, Cerrado, Rechazado, Suspendido, Retirado).
   - Ecosistema Fineract: identificadores múltiples (`unique_identifier_key`), direcciones tipadas y familiares/garantes.
   - Validación algorítmica de cédula y RUC ecuatoriano (personas naturales y jurídicas, provincia 30).
2. **Cuentas de Ahorros**:
   - Depósitos y retiros con fecha valor e interés diario devengado (base 365 días).
   - Cargos al cliente, retención fiscal SRI y capitalización automatizada.
3. **Cartera de Crédito**:
   - Solicitudes, evaluación y aprobación en días hábiles (calendario laboral y feriados).
   - Amortización francesa en decimal puro con redondeo `AwayFromZero`.
   - Cobro con orden de imputación: Mora → Cargos → Interés → Capital (con excedente a favor).
   - Reversión del último pago con cargos en orden LIFO y asiento espejo.
   - Calificación de mora SEPS (A1–E), pausa de mora y provisión mensual de asiento único.
   - Reestructuración con principio de 4-ojos y foto histórica de cuotas retiradas.
4. **Aportes y Certificados**:
   - Cuentas de aportación, compra de certificados de aportación y liquidación de dividendos.
5. **Tesorería y Caja (Ventanilla)**:
   - Cajas físicas y turnos de cajero con fondo inicial.
   - **Regla de Ventanilla**: Todo movimiento de efectivo exige un turno abierto en la misma transacción (`SaveChanges`).
   - Cierre de turno con arqueo de efectivo y registro auditado de sobrantes/faltantes.
6. **Contabilidad Financiera**:
   - Catálogo contable SEPS (63 cuentas de detalle y jerarquía en código).
   - Contabilización automática por rol: cada producto de ahorro, crédito y aporte asigna una cuenta del plan a sus roles contables, y las cuentas de la organización (fuente de fondos, excedentes) son actividades financieras. Sin cuenta no hay asiento y sin asiento no hay movimiento.
   - Cierres contables mensuales sin reapertura y candados por agencia y fecha valor.
7. **Seguridad y Auditoría**:
   - Autenticación multiusuario local con 4 roles base (Administrador, Gerente, Contador, Cajero) y 19 permisos granulares.
   - Bloqueo preventivo por intentos fallidos.
   - Hashing seguro de contraseñas con PBKDF2-SHA256 y comparación en tiempo constante (`FixedTimeEquals`).
   - Bitácora transaccional en `AuditoriaComando` (equivalente a `m_portfolio_command_source` de Fineract).
8. **Reportes y Exportaciones**:
   - Libro Diario, Balance de Comprobación, Cartera Vencida y Tabla de Amortización generados en PDF con QuestPDF y en hojas de cálculo con ClosedXML.

---

## 🛡️ Servicios Transversales y Garantías de Integridad

* **Integridad Contable**: Validación de Débitos = Créditos (`EstaBalanceado`) antes de persistir cualquier asiento publicado.
* **Inmutabilidad Financiera**: Las operaciones financieras confirmadas (asientos publicados, movimientos de ahorro, transacciones de crédito) son estrictamente no editables; toda corrección se realiza mediante reversos.
* **Cifrado en Reposo**: Cifrado transparente AES-256 en disco con SQLCipher.
* **Pruebas de Arquitectura**: Validación automatizada con `NetArchTest.Rules` para asegurar que las dependencias entre capas se mantengan incorruptibles.

---

## 📚 Documentación Técnica

- [00 — Convención de Código, C# 14 y Buenas Prácticas](docs/00-convencion-codigo.md)
- [01 — Arquitectura de Software y Diseño del Sistema](docs/01-arquitectura-mvp.md)
- [02 — Mapa Conceptual Fineract a SICAFIN](docs/02-mapa-fineract-sicafin.md)
- [03 — Análisis Comparativo: Fineract Client vs SICAFIN Cliente/Socio](docs/03-analisis-fineract-vs-sicafin.md)
- [05 — QA y SonarQube Local](docs/05-qa-y-sonar/README.md)
- [06 — Gestión de Entornos y Configuraciones](docs/06-entornos-y-configuracion.md)
