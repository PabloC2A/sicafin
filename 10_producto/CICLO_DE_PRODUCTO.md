# SICAFIN · Ciclo de producto

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026

Describe el flujo completo desde la identificación de una necesidad hasta su medición en operación real, los roles humanos responsables, los agentes definidos en [`08_agentes/LEEME.md`](../08_agentes/LEEME.md) y su articulación con Scrum y el ciclo de vida del proyecto (`Prepare → Discover → Design → Develop → Verify → Deploy → Operate`).

## 1. Flujo de una necesidad

```text
Descubrimiento → Refinamiento → Especificación → Aprobación → Desarrollo → Validación → Release → Medición
      ↑                                                                                              │
      └──────────────────────────────── aprendizaje ─────────────────────────────────────────────────┘
```

| Paso | Entrada | Qué se ejecuta | Salida | Responsable humano | Agentes de apoyo (`08_agentes/`) |
|---|---|---|---|---|---|
| 1. Descubrimiento | Entrevista, hallazgo del piloto, reforma normativa, incidencia | Identificar necesidad, fuente y rol afectado; separar norma, política interna o alcance | Ficha de necesidad (`DRAFT`) | Product Owner (Pablo Criollo) | Agente de Ciclo de Producto y Normativo |
| 2. Refinamiento | Ficha de necesidad | Redactar elemento con criterios «dado, cuando, entonces», explicitar control humano, estimar y ubicar en sprint | Elemento refinado y delta de backlog | Product Owner y Planificador (Pablo Criollo; estimación con Denis Ruiz) | Agente de Producto y Planificador |
| 3. Especificación | Elemento refinado | Definir contratos, modelo, archivos asignados por capa y pruebas verificables | Especificación en `07_especificaciones_ia/` (`DRAFT`) | Arquitecto (Pablo Criollo) y QA (Denis Ruiz) | Arquitecto y QA |
| 4. Aprobación | Especificación y criterios | Comprobar ausencia de ambigüedades normativas o técnicas y otorgar estado `APROBADO` | Especificación `APROBADO` y lista para sprint | Product Owner (Pablo Criollo) | Ninguno aprueba; Revisor Crítico señala inconsistencias previas |
| 5. Desarrollo | Unidad `APROBADO` en sprint activo | Construir según especificación en los archivos propios de cada capa sin desbordar alcance | Código con pruebas unitarias y compuerta en verde | Arquitecto y Backend (Pablo Criollo); Frontend (Denis Ruiz) | Arquitecto, Backend y Frontend por unidad |
| 6. Validación | Incremento integrado | Verificación independiente por par distinto a quien construyó, pruebas automatizadas en verde y validación de usabilidad | Elemento terminado (DoD) y aceptado | QA y Revisor Crítico (Denis Ruiz revisa Backend/Arquitecto; Pablo Criollo revisa Frontend); Product Owner acepta | QA y Revisor Crítico |
| 7. Release | Incremento terminado de V1 | Piloto de 10 semanas (2 cierres mensuales), acta go/no-go, despliegue LAN en servidor `sicafin-srv` y capacitación | Versión V1 en operación oficial en la caja | Product Owner (decide); Pablo Criollo y Denis Ruiz despliegan y capacitan | Agente de Ciclo de Producto (guías y listas de verificación) |
| 8. Medición | Operación real | Calcular métricas de resultado, adopción y calidad contra línea base y metas (`METRICAS.md`) | Informe periódico de métricas y nuevos hallazgos | Product Owner (Pablo Criollo) | Agente de Ciclo de Producto |

### Reglas invariantes del ciclo

- Ninguna unidad pasa a implementación desde visión o backlog: solo se construye desde una especificación `APROBADO` en `07_especificaciones_ia/`.
- Los agentes de IA proponen, modelan, codifican o verifican; nunca aprueban artefactos ni sustituyen el juicio humano.
- Ningún agente modifica Jira sin autorización expresa del Product Owner: el rol de Producto propone los cambios y solo el Product Owner los aplica en Jira y actualiza el registro (`DEC-04`).
- Todo artefacto nuevo nace `DRAFT` y solo alcanza estado `APROBADO` por firma del Product Owner.
- Si durante la construcción se detecta error en una especificación, se corrige la especificación origen antes de modificar el código.
- Ninguna regla normativa se da por confirmada sin verificación y firma humana del responsable normativo (`DEC-36`).

## 2. Roles humanos y agentes de `08_agentes/`

El entorno multi-agente definido en [`08_agentes/LEEME.md`](../08_agentes/LEEME.md) brinda soporte unificado para **Claude Code**, **Antigravity** y **GitHub Copilot**, conservando estricta correspondencia entre los roles humanos y sus agentes:

| Rol | Responsable humano | Agente en `08_agentes/` | Decisión exclusiva de la persona |
|---|---|---|---|
| **Product Owner** | Pablo Criollo | Agente de Producto (`producto`) | Priorización, alcance, aprobación de especificaciones y aceptación de incrementos |
| **Scrum Master** | Pablo Criollo | — | Mejora continua del proceso Scrum y remoción de impedimentos |
| **Planificador** | Pablo Criollo | Agente de Producto (`producto`) | Secuencia de sprints, capacidad y trazabilidad de cambios en `02_planificacion/CAMBIOS_PARA_JIRA.md` |
| **Arquitecto** | Pablo Criollo | Arquitecto (`arquitecto`) | Contratos entre módulos, fronteras de capa, despliegue en red local, modelo de datos e invariantes |
| **Backend** | Pablo Criollo | Backend (`backend`) | Lógica del dominio, casos de uso, persistencia cifrada y generación de reportes en el servicio central |
| **Frontend** | Denis Ruiz | Frontend (`frontend`) | Pantallas y experiencia de usuario de la aplicación de escritorio |
| **QA** | Denis Ruiz | QA (`qa`) | Testabilidad, pruebas de aceptación e integración y dictamen de calidad |
| **Revisor Crítico** | Par independiente (Denis ↔ Pablo) | Revisor Crítico (`revisor-critico`) | Auditoría independiente de invariantes, seguridad y cumplimiento estricto de especificación |
| **Normativo** | Pablo Criollo (firma) | Normativo (`normativo`) | Validación de fuentes legales vigentes, jerarquía normativa e integración sin vacíos |

**Salvaguarda obligatoria de segregación:** dado que Pablo Criollo concentra Product Owner, Scrum Master, Arquitecto y Backend, la verificación de **QA** y **Revisor Crítico** sobre el código de Backend y Arquitectura recae obligatoriamente en Denis Ruiz (y su agente correspondiente), y viceversa sobre Frontend, culminando con la validación operativa en usuarios reales de la caja piloto.

## 3. Ceremonias Scrum (sprints de dos semanas, 10 días hábiles)

| Ceremonia | Cuándo | Duración máxima | Participan | Resultado | Particularidad SICAFIN |
|---|---|---|---|---|---|
| Planificación del sprint | Día 1 | 4 h | Pablo Criollo, Denis Ruiz | Objetivo del sprint y Sprint Backlog comprometido | Solo ingresan unidades con especificación `APROBADO`. En el Sprint 1 se fija `F0` y se ejecutan los 29 puntos comprometidos (`SCRUM-154`, `SCRUM-80`, `SCRUM-155`, `SCRUM-26`) |
| Daily Scrum | Cada día hábil | 15 min | Pablo Criollo, Denis Ruiz | Plan operativo de 24 h e impedimentos | Seguimiento de avances por unidad/rol y bloqueos de integración |
| Refinamiento | Semanal | ≤ 10 % capacidad | Pablo Criollo, Denis Ruiz | Elementos de sprints próximos listos y estimados | Incluye verificación normativa y preparación de deltas por el Planificador en `CAMBIOS_PARA_JIRA.md` |
| Revisión del sprint | Día 10 | 2 h | Pablo Criollo, Denis Ruiz; usuarios piloto en hitos | Demostración del incremento y ajuste de backlog | En Sprints 6, 7, 12, 13, 14 y 15 se ejecutan pruebas de usabilidad con usuarios (`VALIDACION_CON_USUARIOS.md`) |
| Retrospectiva | Día 10 (cierre) | 1,5 h | Pablo Criollo, Denis Ruiz | Hasta dos acciones concretas de mejora para el siguiente sprint | Revisión de velocidad real, defectos escapados, retrabajo y eficacia del flujo multi-agente |

### Artefactos y compromisos

| Artefacto | Compromiso | Fuente autoritativa |
|---|---|---|
| Product Backlog | Objetivo del Producto (`00_gobernanza/PRD.md` y `10_producto/VISION_DE_PRODUCTO.md`) | Jira (`SCRUM`, fuente única `DEC-04`), con `02_planificacion/SICAFIN_Product_Backlog.xlsx` como exportación y cambios pendientes en `02_planificacion/CAMBIOS_PARA_JIRA.md` |
| Sprint Backlog | Objetivo de sprint (`10_producto/ROADMAP.md` y `02_planificacion/SICAFIN_Product_Backlog.xlsx`) | Jira (`SCRUM`), alineado con `07_especificaciones_ia/01_PLAN.md` |
| Incremento | Definición de Terminado (técnica y regulatoria) | Verificación independiente, pruebas de aceptación aprobadas y aceptación del Product Owner |

### Definición de Terminado (DoD) regulatoria y de Sprint 1

Un elemento del backlog o incremento de sprint se considera terminado únicamente cuando cumple a la vez los criterios funcionales y los controles regulatorios obligatorios:

**Controles permanentes de la Definición de Terminado (todo incremento V1):**
1. **Criterios y verificación independiente:** todos los criterios de aceptación están comprobados con evidencia reproducible por una persona distinta a quien construyó el incremento (revisión cruzada Pablo ↔ Denis).
2. **Decisión humana y trazabilidad:** cada acción relevante registra quién actúa, su rol, la fecha, la hora y el respaldo correspondiente; el sistema nunca decide ni aprueba por cuenta propia (`DEC-43`).
3. **Parametrización normativa verificada:** toda regla regulatoria (límites de activos, ahorro, crédito, activo fijo, efectivo, tasas máximas y plazos legales) se lee desde parámetros vigentes respaldados en norma oficial no derogada y refleja cualquier actualización paramétrica sin modificar el programa (`DEC-36`, `DEC-65`).
4. **Segregación e inalterabilidad:** se respetan las incompatibilidades de roles y la doble firma; las operaciones financieras y contables no se borran ni sobrescriben, se corrigen por reverso o contraasiento dentro de período abierto y dejan rastro en la bitácora inalterable.
5. **Protección de datos y claridad operativa:** los mensajes de validación son comprensibles en español de Ecuador sin exponer credenciales ni detalles internos, y se registra el acceso a datos personales cuando corresponde.
6. **Aprobación formal:** el incremento queda aceptado expresamente por el Product Owner.

**Definición de Terminado específica del Sprint 1 (arranque regulado):**
1. Acceso único, exclusivo y cifrado a la base de datos de la caja, con custodia separada de la clave y verificación automática de integridad al arrancar.
2. Sesiones protegidas con credencial aleatoria que nunca aparece en bitácoras ni registros de eventos, rechazo automático de sesiones cerradas o de usuarios inactivos y bloqueo de la sesión interna automática frente a solicitudes externas.
3. Precisión monetaria exacta al centavo, prevención de duplicidad ante reintentos y confirmación indivisible de cada operación.
4. Prueba de concurrencia aprobada con cinco estaciones operando a la vez en red local sin pérdida ni duplicación de operaciones y con tiempos menores a medio segundo en el noventa y cinco por ciento de los casos.
5. Revisión independiente sin observaciones críticas ni altas y aceptación expresa del Product Owner antes de iniciar el Sprint 2.

## 4. Tratamiento de necesidades urgentes

| Tipo de urgencia | Tratamiento formal |
|---|---|
| Defecto crítico en piloto o producción | Se atiende de inmediato dentro del sprint o fase de estabilización vigente; el Product Owner reordena capacidad si es necesario |
| Cambio normativo con plazo legal perentorio | Sigue ciclo abreviado de análisis normativo, especificación `APROBADO` y actualización paramétrica; si el plazo no alcanza para despliegue, la caja aplica control manual registrado en bitácora |
| Mejora o requerimiento operativo no urgente | Ingresa por el paso 1 del ciclo y se prioriza en refinamiento hacia `CAMBIOS_PARA_JIRA.md` para decisión del Product Owner |
