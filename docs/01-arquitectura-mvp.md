# 01 — Arquitectura de Software SICAFIN

Este documento define la arquitectura oficial, los límites del sistema, las responsabilidades por capa y los estándares funcionales del sistema **SICAFIN**.

---

## 1. Límite del Sistema y Entorno Operativo

SICAFIN es una aplicación de escritorio financiera para cajas de ahorro y cooperativas de crédito ecuatorianas bajo normativa de la **Superintendencia de Economía Popular y Solidaria (SEPS)**.

### Características del Entorno
- **Instalación Local / On-Premise**: Base de datos relacional embebida SQLite con **cifrado transparente en reposo SQLCipher AES-256**.
- **Multiusuario con Control de Acceso (RBAC)**: Sesión local con roles tipados (Administrador, Gerente, Contador, Cajero) y matriz de 19 permisos atómicos.
- **Moneda y Sede**: Operación en dólares estadounidenses (USD) con 2 decimales fijos (`MidpointRounding.AwayFromZero`) y estructura organizacional jerárquica (`01 Matriz`).

---

## 2. Diagrama y Capas de la Arquitectura

```text
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                        UI / PRESENTACIÓN (SICAFIN.Desktop)                             │
│  Avalonia UI 12.x │ FluentAvalonia │ CommunityToolkit.Mvvm │ LiveCharts2              │
│  Actores: Cajero, Contador, Oficial de Crédito, Gerente, Administrador                 │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │ Comandos / Consultas
                                            ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                        APLICACIÓN (SICAFIN.Application)                                │
│  MediatR (Bus CQRS) │ FluentValidation 11.x │ Riok.Mapperly 4.x │ Manejo Explícito      │
│  Pipeline Behaviors: ValidationBehavior │ AuditLoggingBehavior                         │
│  Patrones: CQRS, Clean Architecture, Dependency Inversion, Separation of Concerns       │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │
                     ┌──────────────────────┴──────────────────────┐
                     ▼                                             ▼
┌────────────────────────────────────────┐  ┌────────────────────────────────────────────┐
│         DOMINIO (SICAFIN.Domain)       │  │     INFRAESTRUCTURA (SICAFIN.Infrastructure)│
│  Entidades, Value Objects, Reglas e    │  │  Implementa interfaces y puertos           │
│  Invariantes de Negocio y Eventos      │  │  EF Core 10.x │ SQLite + SQLCipher AES-256 │
│  (Socios/Clientes, Ahorros, Cartera,   │  │  Serilog │ QuestPDF │ ClosedXML            │
│  DPF, Caja, Contabilidad, Seguros)     │  │  Interceptors: Inmutabilidad e Integridad  │
└────────────────────────────────────────┘  └────────────────────────────────────────────┘
                     ▲                                             ▲
                     └──────────────────────┬──────────────────────┘
                                            │
┌───────────────────────────────────────────┴────────────────────────────────────────────┐
│                        PRUEBAS Y CALIDAD (SICAFIN.Tests)                               │
│  xUnit 2.9 │ FluentAssertions │ NSubstitute │ NetArchTest.Rules (Fitness Functions)    │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

---

## 3. Responsabilidades por Capa

### 3.1 UI / Presentación (`SICAFIN.Desktop`)
- **Framework**: Avalonia UI 12.1.x multiplataforma (Windows / Linux / macOS) con sistema de diseño FluentAvalonia y tipografía oficial Inter.
- **Gráficos**: LiveCharts2 para visualización de liquidez, evolución de cartera y mora.
- **MVVM**: CommunityToolkit.Mvvm con generadores de código (`[ObservableProperty]`, `[RelayCommand]`).
- **Regla Estricta**: Las vistas XAML y ViewModels únicamente interactúan con la capa de Aplicación despachando comandos y consultas a través de MediatR. Cero acceso a EF Core o lógica de cálculo financiero en la UI.

### 3.2 Aplicación (`SICAFIN.Application`)
- **Bus CQRS**: MediatR coordinando la separación entre escritura (comandos) y lectura (consultas).
- **Pipeline Behaviors Transversales**:
  - `ValidationBehavior`: Valida sintaxis, rangos y obligatoriedad con FluentValidation antes de invocar el handler.
  - `AuditLoggingBehavior`: Registra comandos de mutación en `AuditoriaComando` con usuario, fecha operativa y parámetros.
- **Mapeo de Datos**: Riok.Mapperly para mapeo compilado de alto rendimiento entre entidades y DTOs inmutables (`sealed record`).
- **Control de Flujo**: Retorno funcional tipado con `Resultado<T>` y errores semánticos `DomainError`.

### 3.3 Dominio (`SICAFIN.Domain`)
- **POO Rica**: Agregados con métodos verbo que protegen invariantes de negocio. Constructor privado y fábrica estática `Crear(...)`.
- **Independencia Total**: No referencia frameworks externos, UI, EF Core ni librerías de persistencia.
- **Módulos / Bounded Contexts**:
  1. **Socios / Clientes**: Padrón, identificadores (`unique_identifier_key`), direcciones, familiares, cargos y ciclo de vida.
  2. **Cuentas de Ahorros**: Cuentas a la vista, depósitos, retiros con fecha valor, retención SRI e interés base 365.
  3. **Cartera de Crédito**: Créditos, cuotas francesas en decimal puro, garantías, garantes que amortizan, calificación de mora A1–E, provisiones y reestructuras 4-ojos.
  4. **Depósito a Plazo Fijo (DPF)**: Captaciones a plazo con tasa pactada e inmovilización de fondos.
  5. **Tesorería y Caja**: Cajas físicas, turnos de cajero con fondo de apertura y cuadre de efectivo.
  6. **Contabilidad Financiera**: Plan SEPS 63 cuentas, asientos contables de doble partida, contabilización automática por mapeos y cierres por agencia/fecha.
  7. **Seguros**: Cargos de desgravamen asociados a créditos.
  8. **Configuración del Sistema**: Moneda (USD), feriados y calendarios laborales.

### 3.4 Infraestructura (`SICAFIN.Infrastructure`)
- **Persistencia**: EF Core 10.x con SQLite embebida y cifrado SQLCipher AES-256 en reposo.
- **Organización de Repositorios**: Todos los repositorios residen modularizados bajo `Persistence/` por contexto (`Persistence/Clientes/`, `Persistence/Contabilidad/`, `Persistence/Creditos/`, `Persistence/Caja/`).
- **Interceptors de EF Core**:
  - `IntegridadContableInterceptor`: Bloquea el guardado de asientos publicados donde `TotalDebe != TotalHaber`.
  - `InmutabilidadFinancieraInterceptor`: Impide mutaciones o eliminaciones directas de asientos contables o transacciones confirmadas.
- **Salidas y Documentos**: Generación de reportes PDF con QuestPDF y libros tabulares Excel con ClosedXML.
- **Logging**: Serilog para registro estructurado de eventos operativos.

### 3.5 Pruebas y Calidad (`SICAFIN.Tests`)
- **Pruebas Unitarias y de Integración**: xUnit, FluentAssertions y NSubstitute.
- **Fitness Functions**: `NetArchTest.Rules` validando dependencias y convenciones de Clean Architecture.

---

## 4. Servicios Transversales

1. **Seguridad**: Autenticación multiusuario, roles, permisos y hash de claves PBKDF2-SHA256 con comparación en tiempo constante (`CryptographicOperations.FixedTimeEquals`).
2. **Auditoría Transaccional**: Registro automático en `AuditoriaComando` (equivalente a `m_portfolio_command_source` de Fineract) de toda mutación del sistema.
3. **Inmutabilidad Financiera**: Asientos publicados, movimientos de caja y transacciones de crédito no son editables; corrección exclusiva mediante reversos y asientos espejo.
4. **Integridad Contable**: Verificación estricta de partida doble (`TotalDebe == TotalHaber`) antes de persistir.

---

## 5. Reglas de Dependencias entre Capas

```text
SICAFIN.Desktop        ->  SICAFIN.Application
SICAFIN.Desktop        ->  SICAFIN.Infrastructure  (Composition Root exclusivo en App.axaml.cs)
SICAFIN.Application    ->  SICAFIN.Domain
SICAFIN.Infrastructure ->  SICAFIN.Application  +  SICAFIN.Domain
SICAFIN.Domain         ->  (Ninguna dependencia externa)
SICAFIN.Tests          ->  Todas las capas bajo prueba
```

---

## 6. Estado Actual del Sistema

- **Build**: 0 errores, 0 advertencias.
- **Pruebas Automatizadas**: **319 / 319 superadas** en tiempo real.
- **Persistencia**: Esquema de 5 migraciones sincronizadas y base de datos local encriptada con SQLCipher AES-256.
- **Alineación con Fineract**: Traducido a C# 14 / .NET 10 con Clean Architecture, manteniendo la compatibilidad funcional de cartera, caja, ecosistema de clientes y contabilidad automática.
