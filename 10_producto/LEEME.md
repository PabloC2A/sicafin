# 10_producto · Ciclo de producto de SICAFIN

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026

Esta carpeta reúne los documentos de producto de SICAFIN: estrategia, hoja de ruta, ciclo de vida, validación con usuarios, plan de piloto, métricas y criterios de lanzamiento de la versión 1. Complementa al documento de requisitos funcional ([`00_gobernanza/PRD.md`](../00_gobernanza/PRD.md)) y al Product Backlog oficial en Jira (`proyecto SCRUM`, `DEC-04`), con [`02_planificacion/SICAFIN_Product_Backlog.xlsx`](../02_planificacion/SICAFIN_Product_Backlog.xlsx) como exportación y un [lote pendiente](../02_planificacion/CAMBIOS_PARA_JIRA.md). En caso de divergencia sobre reglas de negocio o alcance, prevalece el registro de decisiones ([`00_gobernanza/DECISIONES.md`](../00_gobernanza/DECISIONES.md)).

| Archivo | Contenido | Destinatario principal |
|---|---|---|
| `VISION_DE_PRODUCTO.md` | Mercado SFPS, propuesta de valor frente a SAC2020 y cuadernos, filosofía de control humano, principios y evolución V1 → V2 | Todo el equipo, directivos de caja |
| `ROADMAP.md` | Horizonte real hasta producción (~38 semanas: 14 sprints de construcción, Sprint 15 de arranque de piloto y ~8 semanas de paralelo asistido), hitos y V2 | Equipo, Product Owner, caja piloto |
| `CICLO_DE_PRODUCTO.md` | Flujo de una necesidad hasta su medición, roles humanos, agentes de `08_agentes/` y ceremonias Scrum | Equipo y agentes |
| `VALIDACION_CON_USUARIOS.md` | Entrevistas de contexto, pruebas de usabilidad por rol sobre pantallas reales y flujo de hallazgos al Product Backlog | Product Owner, Frontend, QA |
| `PLAN_DE_PILOTO.md` | Criterios de selección, preparación, capacitación alineada a hitos, operación paralela de 10 semanas (2 cierres mensuales) y criterios de salida | Product Owner, caja piloto |
| `METRICAS.md` | Métricas de resultado, adopción y proceso de desarrollo, fuentes de medición e hitos de revisión | Product Owner, QA, caja piloto |
| `PLAN_DE_LANZAMIENTO.md` | Lista de verificación de salida a producción (instalación, seguridad de claves y sesiones, respaldos locales sin nube), criterios go/no-go y plan de reversa | Product Owner, caja piloto |

Orden de lectura recomendado: `VISION_DE_PRODUCTO.md` → `ROADMAP.md` → `CICLO_DE_PRODUCTO.md` → `VALIDACION_CON_USUARIOS.md` → `PLAN_DE_PILOTO.md` → `METRICAS.md` → `PLAN_DE_LANZAMIENTO.md`.

Gobernanza de cambios: todo documento de esta carpeta rige en estado `APROBADO` en la línea base del `19/11/2026`. Cualquier ajuste de alcance o prioridad derivado del piloto o de la validación con usuarios se canaliza como cambio formal al Product Backlog mediante `02_planificacion/CAMBIOS_PARA_JIRA.md` bajo aprobación exclusiva del Product Owner.
