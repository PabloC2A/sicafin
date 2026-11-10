# 03 — Estándares Oficiales de Código y Desarrollo SICAFIN

Este apartado constituye el compendio práctico de directrices, patrones y normas de codificación para el desarrollo cotidiano en **SICAFIN**.

---

## 1. Índice de Estándares de Implementación

Cada manual de esta sección está diseñado para ser consultado directamente por los desarrolladores al implementar nuevas características o refactorizar código existente:

1. **[01. Diseño de Dominio y DDD (Domain-Driven Design)](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/01-diseno-dominio-ddd.md)**:
   Entidades ricas, constructores privados, métodos estáticos de fábrica `Crear(...)`, mutación por verbos de negocio, Value Objects inmutables (`Direccion`, `TerminosAhorro`, `Partida`), Eventos de Dominio y encapsulación estricta.

2. **[02. Patrón CQRS con MediatR y Mapeadores Estáticos](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/02-cqrs-y-mediatr.md)**:
   Segregación de Comandos y Consultas mediante `sealed record`, handlers delgados e inmutables con constructores primarios, pipeline behaviors transversales y proyecciones a DTOs tipadas de alto rendimiento.

3. **[03. Validación de Entrada con FluentValidation 12](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/03-validacion-fluentvalidation.md)**:
   Manual exhaustivo: arquitectura de 3 barreras, cascade mode, reglas para precisión financiera y montos monetarios, validación de colecciones, herencia de validadores, TestHelper y ciclo de vida de validadores.

4. **[04. Manejo Explícito de Resultados (`Resultado<T>`) y Errores](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/04-manejo-resultados-y-errores.md)**:
   Bordes funcionales, tipo contenedor `Resultado<T>`, catálogo estructurado `DomainError` (`NotFound`, `Invalid`, `Conflict`, `BusinessRule`), y prohibición de excepciones para control de flujo.

5. **[05. Persistencia Modular con EF Core 10 y SQLite](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/05-persistencia-efcore-sqlite.md)**:
   Configuraciones desacopladas `IEntityTypeConfiguration<T>`, consultas de lectura con `.AsNoTracking()`, mitigación cartesiana con `.AsSplitQuery()`, interceptores de integridad y cifrado SQLCipher.

6. **[06. Estrategia de Pruebas Automáticas y Fitness Functions](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/06-estrategia-pruebas.md)**:
   Pruebas unitarias de cálculo financiero con xUnit y `[Theory]`, dobles de prueba con NSubstitute y validación de reglas de arquitectura continua mediante `NetArchTest.Rules`.

7. **[07. Lenguaje Ubicuo (DDD) y Convenciones de Git](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/03-estandares-de-codigo/07-lenguaje-ubicuo-y-git.md)**:
   Glosario oficial de términos cooperativos SEPS, español técnico del sector financiero y estándar **Conventional Commits v1.0.0**.
