# Centro de Documentación Técnica — SICAFIN

Bienvenido al centro oficial de documentación, arquitectura y estándares de ingeniería de software para el proyecto **SICAFIN** (Sistema de Información y Core Financiero para Cajas de Ahorro y Cooperativas de Crédito).

La documentación ha sido organizada de forma modular, progresiva e indexada para que los desarrolladores puedan navegar y encontrar rápidamente los principios de diseño, manuales del lenguaje C# 14, reglas de validación y modelos de persistencia.

---

## 🗺️ Mapa de Navegación del Repositorio (`Sitemap`)

```text
docs/
├── 📁 01-arquitectura/                  # Arquitectura de Software y Principios
│   ├── README.md                        # Visión global, límites del sistema y diagrama de capas
│   ├── 01-principios-y-patrones.md      # Principios universales (KISS, DRY, SOLID) y patrones oficiales
│   ├── 02-responsabilidades-por-capa.md # Responsabilidades detalladas (Domain, App, Infra, Desktop, Tests)
│   ├── 03-servicios-transversales.md    # Seguridad, Auditoría de comandos, Inmutabilidad e Interceptores
│   └── 04-contrato-startup-y-ciclo-vida.md # Contrato arquitectónico de startup, estados y ciclo de vida
│
├── 📁 02-plataforma-y-lenguaje/         # Especificación del Lenguaje C# 14 y .NET 10
│   ├── README.md                        # Configuración de plataforma, global.json y compilador estricto
│   ├── 01-fundamentos-csharp14.md       # Variables, precisión decimal financiera, control de flujo y fechas
│   ├── 02-poo-y-tipado-avanzado.md      # Clases, records, constructores primarios, NRT y genericidad
│   ├── 03-colecciones-y-memoria.md      # Expresiones de colección [], Span/ReadOnlySpan, List Patterns y LINQ
│   ├── 04-asincronia-y-rendimiento.md   # async/await, ValueTask, System.Text.Json y novedades de C# 14
│   └── 05-matriz-paquetes-nuget.md      # Matriz oficial de dependencias NuGet y directrices por capa
│
├── 📁 03-estandares-de-codigo/          # Guías Prácticas de Desarrollo Cotidiano
│   ├── README.md                        # Índice de estándares de codificación
│   ├── 01-diseno-dominio-ddd.md         # Modelo rico, encapsulación, fábricas estáticas, Value Objects y eventos
│   ├── 02-cqrs-y-mediatr.md             # Comandos, consultas, pipeline behaviors y Mapeadores Estáticos
│   ├── 03-validacion-fluentvalidation.md# Manual completo de FluentValidation 12, reglas monetarias y testing
│   ├── 04-manejo-resultados-y-errores.md# Resultado<T>, catálogo DomainError y bordes funcionales
│   ├── 05-persistencia-efcore-sqlite.md # Configuraciones EF Core, .AsNoTracking(), SQLCipher e interceptores
│   ├── 06-estrategia-pruebas.md         # Pruebas xUnit, Teorías financieras y Fitness Functions (NetArchTest)
│   └── 07-lenguaje-ubicuo-y-git.md      # Glosario SEPS/Fineract y Conventional Commits v1.0.0
│
├── 📁 04-referencia-fineract/           # Alineación con el Estándar Apache Fineract
│   ├── README.md                        # Contexto general y principios heredados
│   ├── 01-mapa-conceptual-fineract.md   # Tabla de correspondencia Fineract vs SICAFIN
│   └── 02-analisis-cliente-socio.md     # Comparativa detallada Fineract Client vs SICAFIN Socio
│
├── 📁 05-qa-y-sonar/                    # Calidad Continua y Análisis Estático
│   └── README.md                        # Reglas Roslyn, pruebas automatizadas y SonarQube local
│
├── 📄 06-entornos-y-configuracion.md    # Configuración de entornos (Dev/Staging/Prod) y perfiles Rider
└── 📁 06-plan-de-pruebas/               # Plan profesional y operación de QA
    ├── Plan Maestro de Pruebas QA — SICAFIN.md # Plan general
    ├── 01-catalogo-casos-prueba.md      # Casos críticos ejecutables y trazables
    ├── 02-guia-practica-ejecucion.md    # Guía paso a paso para la primera ejecución
    ├── 04-matriz-trazabilidad-requisitos.md # 28 RF y 26 RNF importados
    ├── 05-matriz-cobertura-casos-uso.md # Cobertura de los 96 casos de uso
    └── 06-plan-pruebas-no-funcionales.md # Rendimiento, seguridad y recuperación
```

---

## 🧭 Rutas de Aprendizaje Recomendadas (Reading Paths)

### 🚀 Ruta 1: Onboarding para Nuevos Desarrolladores (Primer Día)
1. **[01-arquitectura/README.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/README.md)**: Comprender qué es SICAFIN, qué resuelve y cómo se distribuyen las 4 capas de Clean Architecture.
2. **[01-arquitectura/02-responsabilidades-por-capa.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/02-responsabilidades-por-capa.md)**: Qué pertenece a cada proyecto (`Domain`, `Application`, `Infrastructure`, `Desktop`).
3. **[03-estandares-de-codigo/07-lenguaje-ubicuo-y-git.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/07-lenguaje-ubicuo-y-git.md)**: Lenguaje técnico del negocio cooperativo y formato obligatorio de commits.

### 🧠 Ruta 2: Desarrollo en Capa de Dominio y Lógica Financiera
1. **[02-plataforma-y-lenguaje/01-fundamentos-csharp14.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/01-fundamentos-csharp14.md)**: Regla sagrada de precisión monetaria (`decimal`), tipos de fecha (`DateOnly`) y control de flujo *fail-fast*.
2. **[03-estandares-de-codigo/01-diseno-dominio-ddd.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/01-diseno-dominio-ddd.md)**: Cómo crear raíces agregadas, fábricas estáticas `Crear(...)`, Value Objects (`Money`) y Eventos de Dominio.
3. **[03-estandares-de-codigo/06-estrategia-pruebas.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/06-estrategia-pruebas.md)**: Cómo escribir pruebas unitarias matemáticas con `[Theory]` y `[InlineData]`.

### ⚙️ Ruta 3: Desarrollo en Capa de Aplicación (Casos de Uso y Validaciones)
1. **[03-estandares-de-codigo/02-cqrs-y-mediatr.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/02-cqrs-y-mediatr.md)**: Declaración de Comandos y Consultas CQRS e implementación de Handlers inmutables.
2. **[03-estandares-de-codigo/03-validacion-fluentvalidation.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/03-validacion-fluentvalidation.md)**: Creación de validadores declarativos de entrada con FluentValidation 12 y pruebas con `TestHelper`.
3. **[03-estandares-de-codigo/04-manejo-resultados-y-errores.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/04-manejo-resultados-y-errores.md)**: Uso de `Resultado<T>` y `DomainError` en lugar de excepciones.

### 💾 Ruta 4: Persistencia e Infraestructura
1. **[03-estandares-de-codigo/05-persistencia-efcore-sqlite.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/05-persistencia-efcore-sqlite.md)**: Mapeos `IEntityTypeConfiguration<T>`, `.AsNoTracking()`, `.AsSplitQuery()` y cifrado SQLCipher AES-256.
2. **[01-arquitectura/03-servicios-transversales.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/03-servicios-transversales.md)**: Interceptores de integridad contable y auditoría regulatoria en `AuditoriaComando`.
3. **[04-referencia-fineract/01-mapa-conceptual-fineract.md](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/04-referencia-fineract/01-mapa-conceptual-fineract.md)**: Entender la correspondencia con las tablas estándar de Fineract.

---

## ⚡ Reglas Sagradas del Proyecto (Cheat Sheet)

| # | Regla | Documento de Referencia |
| :---: | :--- | :--- |
| 1 | **Precisión Monetaria**: Cero `float` o `double` para dinero. Estrictamente `decimal` con `MidpointRounding.AwayFromZero`. | [02.1 Fundamentos C# 14](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/01-fundamentos-csharp14.md) |
| 2 | **Pureza de Dominio**: `SICAFIN.Domain` posee 0 dependencias externas (sin EF Core, MediatR ni SQLite). | [01.2 Responsabilidades](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/02-responsabilidades-por-capa.md) |
| 3 | **Cero Excepciones para Flujo**: Handlers retornan `Resultado<T>` con `DomainError`. Las excepciones son solo para errores fatales o bugs. | [03.4 Manejo de Resultados](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/04-manejo-resultados-y-errores.md) |
| 4 | **Falla Rápido (Fail-Fast)**: FluentValidation valida sintaxis y formatos en pipeline antes de que el comando llegue al Handler. | [03.3 FluentValidation 12](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/03-validacion-fluentvalidation.md) |
| 5 | **Identidad UUIDv7**: Cero `Guid.NewGuid()`. Se utiliza universalmente UUIDv7 ordenable por tiempo (`Guid.CreateVersion7()`). | [03.1 Diseño de Dominio](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/01-diseno-dominio-ddd.md) |
| 6 | **Inmutabilidad Financiera**: Sin `DELETE` físico. Corrección exclusiva mediante reversos y contra-asientos espejo. | [01.3 Servicios Transversales](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/01-arquitectura/03-servicios-transversales.md) |
| 7 | **Compilación Estricta**: `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. Prohibido ignorar advertencias del compilador. | [02.0 Plataforma y Compilador](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/README.md) |
| 8 | **Conventional Commits**: Formato obligatorio `<tipo>(<alcance>): <descripción>` con pruebas 100% superadas. | [03.7 Git y Commits](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/07-lenguaje-ubicuo-y-git.md) |
