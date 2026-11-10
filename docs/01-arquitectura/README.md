# 01 — Arquitectura de Software SICAFIN

Este apartado define la arquitectura oficial, los límites del sistema, las responsabilidades por capa y las reglas de dependencias del ecosistema **SICAFIN**.

---

## 1. Límite del Sistema y Entorno Operativo

**SICAFIN** es un sistema financiero y contable de escritorio diseñado específicamente para cajas de ahorro, cooperativas de ahorro y crédito y entidades de microfinanzas reguladas por la **Superintendencia de Economía Popular y Solidaria (SEPS)** de la República del Ecuador.

### Características del Entorno
- **Instalación Local / On-Premise**: Base de datos relacional embebida SQLite con **cifrado transparente en reposo SQLCipher AES-256**. Cada puesto o servidor de agencia gestiona su almacenamiento local sin dependencias de infraestructura en la nube obligatoria.
- **Multiusuario con Control de Acceso Basado en Roles (RBAC)**: Sesión de usuario con 4 roles tipados (`Administrador`, `Gerente`, `Contador`, `Cajero`) y una matriz canónica de 19 permisos atómicos de ejecución.
- **Moneda y Sede**: Operación oficial en dólares estadounidenses (USD) con 2 decimales fijos y el redondeo HALF_EVEN de Fineract (`Redondeo.ADosDecimales`, ver [política de redondeo](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/04-referencia-fineract/03-politicas-alineadas-con-fineract.md)), precisión financiera exacta en base 10 (`decimal`) y estructura organizacional jerárquica con sede matriz (`01 Matriz`).

---

## 2. Diagrama de Capas (Clean Architecture)

```text
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                        UI / PRESENTACIÓN (SICAFIN.Desktop)                             │
│  Avalonia UI 12.x │ FluentAvalonia │ CommunityToolkit.Mvvm │ Material Icons            │
│  Roles Canónicos: Cajero, Contador, Gerente, Administrador                             │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │ Comandos / Consultas
                                            ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                        APLICACIÓN (SICAFIN.Application)                                │
│  MediatR (Bus CQRS) │ FluentValidation 12.x │ Mappers Estáticos │ Manejo Explícito     │
│  Pipeline: AuditLoggingBehavior │ AutorizacionBehavior (RBAC) │ ValidationBehavior     │
│  Patrones: CQRS, Clean Architecture, Dependency Inversion, Separation of Concerns       │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │
                     ┌──────────────────────┴──────────────────────┐
                     ▼                                             ▼
┌────────────────────────────────────────┐  ┌────────────────────────────────────────────┐
│         DOMINIO (SICAFIN.Domain)       │  │     INFRAESTRUCTURA (SICAFIN.Infrastructure)│
│  Entidades, Value Objects, Reglas e    │  │  Implementa interfaces y puertos           │
│  Invariantes de Negocio y Eventos      │  │  EF Core 10.x │ SQLite + SQLCipher AES-256 │
│  (Socios/Clientes, Ahorros, Cartera,   │  │  Serilog │ QuestPDF │ ClosedXML │ Respaldo │
│  DPF, Caja, Contabilidad, Seguros)     │  │  Interceptors: Inmutabilidad e Integridad  │
└────────────────────────────────────────┘  └────────────────────────────────────────────┘
                     ▲                                             ▲
                     └──────────────────────┬──────────────────────┘
                                            │
┌───────────────────────────────────────────┴────────────────────────────────────────────┐
│                        PRUEBAS Y CALIDAD (SICAFIN.Tests)                               │
│  xUnit 2.9 (Assert Nativo) │ NSubstitute 6.2 │ NetArchTest.Rules (Fitness Functions)   │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

---

## 3. Reglas de Dependencias entre Capas (Dependency Rule)

En estricto cumplimiento con Clean Architecture y el principio de inversión de dependencias:

```text
SICAFIN.Desktop        ──▶  SICAFIN.Application
SICAFIN.Desktop        ──▶  SICAFIN.Infrastructure  (Composition Root exclusivo en Bootstrapper/DependencyInjectionConfigurator)
SICAFIN.Application    ──▶  SICAFIN.Domain
SICAFIN.Infrastructure ──▶  SICAFIN.Application  +  SICAFIN.Domain
SICAFIN.Domain         ──▶  (Cero dependencias externas ni de otros proyectos)
SICAFIN.Tests          ──▶  Todas las capas bajo prueba unitaria y de arquitectura
```

1. **El Dominio es el Núcleo Absoluto**: No depende de bases de datos, librerías de UI, frameworks ORM ni utilidades externas. Posee 0 paquetes NuGet y 0 referencias de proyecto.
2. **La Aplicación solo conoce al Dominio**: Los casos de uso orquestan entidades e invocan métodos verbo a través de interfaces definidas en el dominio.
3. **La Infraestructura es un Detalle Concreto**: Implementa las interfaces del dominio (`IClienteRepositorio`, `ICreditoRepositorio`, etc.) mediante EF Core 10 y SQLite.
4. **Composition Root único en Bootstrap**: `Bootstrapper.Iniciar` (orquestado por `Program.EjecutarArranque`) construye el único `ServiceProvider` vía `DependencyInjectionConfigurator`. `App.axaml.cs` es solo un adaptador Avalonia: consume el puente temporal `App.Servicios` (asignado por `Program` durante el lifetime) y arma la ventana + `RootNavigator`; no construye contenedores ni siembra BD.

---

## 4. Documentos en esta Sección

- [01. Principios Universales y Patrones Oficiales de Diseño](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/01-principios-y-patrones.md)
- [02. Responsabilidades Detalladas por Capa](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/02-responsabilidades-por-capa.md)
- [03. Servicios Transversales, Seguridad e Inmutabilidad](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/03-servicios-transversales.md)
- [04. Contrato Arquitectónico de Startup y Ciclo de Vida](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/04-contrato-startup-y-ciclo-vida.md)
