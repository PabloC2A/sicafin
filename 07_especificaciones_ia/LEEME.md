# 07_especificaciones_ia · Especificaciones de implementación para la IA

Estado: **APPROVED**, aprobado por Pablo Criollo (Product Owner) el **19/11/2026**.

Esta carpeta traduce el diseño aprobado de SICAFIN en unidades de especificación implementables y verificables una por una. Con la replanificación del **24/11/2026**, la carpeta contiene **117 unidades** en `unidades/`: **100 unidades APPROVED** de la V1 (**100 elementos en Jira** —`84` historias y `16` tareas, **402 puntos**, incluidas `SCRUM-154`/`U-00` de `8` puntos, `SCRUM-155`/`U-01` de `13` puntos y `U-02` de `13` puntos conforme a `DEC-16`—) y **17 unidades en estado DRAFT** reservadas para la V2 (**52 puntos**, `DEC-17`).

## Cómo se utiliza

La implementación de código de producción procede únicamente desde una unidad en estado `APPROVED` (`DEC-80`). Todo cambio de alcance o criterio que no derive de una decisión aprobada devuelve la unidad afectada a evaluación técnica (`DEC-81`).

Cada unidad divide explícitamente las responsabilidades y la lista de archivos permitidos por rol (`Software Architect`, `Backend Developer`, `Frontend Developer` y `QA Engineer`), habilitando la ejecución paralela y controlada mediante el soporte multi-agente agnóstico definido en `08_agentes/` (**Claude Code**, **Antigravity** y **GitHub Copilot**).

Un agente opera una unidad por sesión bajo un único rol y recibe exclusivamente tres insumos:

1. `00_ESPECIFICACION_GENERAL.md`: decisiones consolidadas, pila técnica, desacoplamiento cliente-servidor, reglas SQLite y persistencia con Dapper, comandos oficiales, límites y gobernanza de roles.
2. La ficha de la unidad en `unidades/SCRUM-nn_….md` (o `U-00` / `U-01` / `U-02`): objetivo, referencias de diagramas, archivos permitidos por rol, trabajo esperado, criterios de aceptación numerados (`CA-n`), reglas del dominio, disparadores de integridad (`ADR-034`) y dependencias.
3. Los diagramas de `01_diagramas/` y definiciones del modelo físico de `03_datos/` citados expresamente por la unidad.

## Criterios técnicos de cierre por unidad

Toda unidad implementada se considera cerrada cuando supera íntegramente las siguientes comprobaciones en .NET 10 y la revisión independiente del equipo:

```text
dotnet restore --locked-mode
dotnet build SICAFIN.sln -warnaserror
dotnet test tests/SICAFIN.Pruebas --filter "Historia=SCRUM-nn"
dotnet test tests/SICAFIN.Pruebas --filter "Categoria=Arquitectura"
dotnet format SICAFIN.sln --verify-no-changes
```

Además de la ejecución en verde de la suite:

- Solo se modifican los archivos autorizados para la unidad y su rol correspondiente, respetando la regla de propiedad de archivos compartidos (`crea` / `extiende`).
- No se modifican las carpetas de diseño (`00_gobernanza`, `01_diagramas`, `02_planificacion`, `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto` y `Leyes`) desde tareas de implementación de código.
- Cada criterio de aceptación (`CA-n`) cuenta con su prueba automatizada etiquetada con `[Trait("Criterio", "SCRUM-nn/CA-n")]` (salvo criterios verificados directamente por comando de compilación o restauración).
- Se aplica el **principio EGM de revisión independiente**: quien revisa e integra el cambio o redacta las pruebas de aceptación (`QA Engineer`) es independiente de quien implementó la unidad.

## Contenido de la carpeta

| Artefacto | Descripción |
|---|---|
| `00_ESPECIFICACION_GENERAL.md` | Normativa técnica común aplicable a todas las unidades y roles |
| `01_PLAN.md` | Plan maestro de 15 sprints, dependencias, control piloto y resumen de alcance |
| `unidades/` | 117 especificaciones individuales (los 117 elementos de Jira, incluidas `SCRUM-154`/`U-00`, `SCRUM-155`/`U-01` y `SCRUM-156`/`U-02`) |

## Clasificación operativa de unidades

- **Unidades de implementación (`LISTA`):** especificaciones completamente definidas y aprobadas para construcción en código C# 14 / .NET 10.
- **Unidades de ejecución humana o de diseño:**
  - `SCRUM-82` (Sprint 2): cierre de hallazgos del modelo físico en el paquete de diseño.
  - `U-02` (`SCRUM-156`, Sprint 2): generador del esquema, clasificación de disparadores y fecha operativa.
  - `SCRUM-88` (Sprint 15): arranque piloto en una caja real y operación paralela asistida hasta completar dos cierres mensuales.

## Trazabilidad de fuentes

Las especificaciones de `unidades/` mantienen trazabilidad directa y unívoca contra Jira (`proyecto SCRUM`, fuente única viva del Product Backlog según `DEC-04`), [SICAFIN_Product_Backlog.xlsx](../02_planificacion/SICAFIN_Product_Backlog.xlsx), los diagramas UML (`01_diagramas/`), el modelo físico SQLite (`03_datos/modelo-fisico-sqlite/`), las decisiones normativas ([DECISIONES.md](../00_gobernanza/DECISIONES.md)) y las decisiones arquitectónicas ([ADR.md](../00_gobernanza/ADR.md)). Toda modificación de requisitos se incorpora primero en Jira con aprobación del Product Owner y se propaga a la unidad afectada.
