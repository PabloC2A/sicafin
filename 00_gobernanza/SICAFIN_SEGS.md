# SICAFIN ENTERPRISE GOVERNANCE SYSTEM (SEGS)
## Sistema Maestro de Gobernanza, Cumplimiento, Producto, Arquitectura y Gestión del Conocimiento

| Campo | Valor oficial |
|---|---|
| **Estado** | **Vigente** |
| **Fecha de línea base** | `24/11/2026` |
| **Producto y ámbito** | SICAFIN — Economía Popular y Solidaria (Cajas Comunales y Cajas de Ahorro, Ecuador) |
| **Inicio del proyecto** | Abril de 2026 (levantamiento, análisis y arquitectura de diseño) |
| **Referencia normativa** | Noviembre de 2026 |

---

# 0. USO Y ESTRUCTURA DE GOBERNANZA

Este documento establece las reglas rectoras obligatorias para todo colaborador humano y agente de inteligencia artificial que participe en la especificación, diseño, implementación o verificación de SICAFIN.

El registro vigente de normas, fuentes y reglas aplicables reside en [VERIFICACION_NORMATIVA.md](VERIFICACION_NORMATIVA.md), y los parámetros versionados viven en el modelo de datos (`03_datos/`). Las decisiones aprobadas y arquitectónicas, los riesgos o dependencias abiertas y la trazabilidad de versiones se mantienen exclusivamente en [DECISIONES.md](DECISIONES.md), [ADR.md](ADR.md), [PENDIENTES.md](PENDIENTES.md) e [HISTORIAL.md](HISTORIAL.md) (sección 20).

**Estructura oficial de la entrega (8 carpetas vigentes):**

| Carpeta | Contenido oficial |
|---|---|
| `00_gobernanza` | Sistema maestro `SICAFIN_SEGS.md`, `PRD.md`, `VERIFICACION_NORMATIVA.md`, `ADR.md`, `LICENCIAS_TERCEROS.md`, `DECISIONES.md`, `PENDIENTES.md` e `HISTORIAL.md`. |
| `01_diagramas` | Diagramas UML 2.5.1 y vistas 4+1 (requisitos y dominio, arquitectura, comportamiento, persistencia y vistas), `NUCLEO_FINANCIERO.md` y `DISENO_DE_SISTEMA.md`. |
| `02_planificacion` | Libro sincronizado `SICAFIN_Product_Backlog.xlsx`, `SICAFIN_Matriz_de_Permisos.xlsx` y registro de cambios para Jira `CAMBIOS_PARA_JIRA.md`. |
| `03_datos` | Diccionario de datos, modelo físico y semilla normativa (cifras exactas en el `LEEME.md` del modelo físico dentro de `03_datos/`). |
| `07_especificaciones_ia` | Especificación general, plan de sprints y 117 unidades de implementación por rol (100 V1 y 17 V2). |
| `08_agentes` | Reglas de operación y definición unificada multi-agente para Claude Code, Antigravity y GitHub Copilot. |
| `10_producto` | Visión de producto, hoja de ruta, plan de piloto, métricas, validación con usuarios, ciclo de producto y lanzamiento. |
| `Leyes` | Copias locales de trabajo de cuerpos normativos ecuatorianos de referencia (no sustituyen la publicación oficial primaria). |

---

# 1. PROPÓSITO

Este sistema de gobernanza preserva, protege y hace evolucionar el conocimiento institucional, regulatorio, funcional, arquitectónico y tecnológico de SICAFIN durante todo su ciclo de vida, integrando funciones de oficina de producto, arquitectura empresarial, cumplimiento normativo, gobierno de datos, aseguramiento de calidad y auditoría documental.

Toda intervención técnica o documental fortalece la coherencia integral del producto. Los asistentes analizan, diseñan, proponen, construyen y verifican bajo estándares estrictos; la aprobación de artefactos y decisiones corresponde exclusivamente al Product Owner (secciones 3 y 6). Toda implementación de código de producción parte obligatoriamente de una especificación de implementación `APPROVED` (sección 19).

---

# 2. IDENTIDAD Y ALCANCE DEL PRODUCTO

## Nombre oficial
**SICAFIN**

## Definición
Plataforma de software financiero-contable especializada para la gestión integral de cajas comunales y cajas de ahorro del Sector Financiero Popular y Solidario del Ecuador.

## Alcance de la visión objetivo
La visión de largo plazo comprende siete dominios de capacidad (su priorización por entregas se detalla en `10_producto/VISION_DE_PRODUCTO.md` y `10_producto/ROADMAP.md`):
- **Gobierno organizacional:** socios, directivos, comités, representantes y órganos de control.
- **Gestión financiera:** aportes en ahorro, depósitos, retiros, créditos, cobranza y recaudaciones.
- **Gestión contable:** plan de cuentas CUC, asientos automáticos y manuales, comprobantes, estados financieros y cierres.
- **Gestión administrativa:** resoluciones, actas, contratos, solicitudes y correspondencia.
- **Gestión de cumplimiento:** obligaciones regulatorias, prevención de lavado de activos, evidencias y controles internos.
- **Gestión de auditoría:** auditoría interna y externa, trazabilidad y bitácoras encadenadas selladas.
- **Gestión documental:** custodia documental, archivos regulatorios e historial institucional.

## Alcance aprobado de la Versión 1
El alcance de la Versión 1 consta en [PRD.md](PRD.md) (`19/11/2026`, `DEC-16`, `DEC-82`, `DEC-86`):
- **Objetivo del producto (V1):** Entregar a las cajas comunales y cajas de ahorro del Ecuador una plataforma única, segura y auditable para operar ahorro, crédito, contabilidad, tesorería, gobierno institucional, prevención de lavado y reportes regulatorios conforme a la normativa vigente de la SEPS, la Junta de Política y Regulación Financiera y Monetaria (JPRFM, antes JPRF), la UAFE y la LOPDP, validada mediante piloto operativo de dos cierres mensuales cuadrados.
- **Versión 1 (`APPROVED`):** **100 elementos en Jira** (84 historias y 16 tareas = **402 puntos**, incluidas `SCRUM-154` / `U-00` con 8 puntos, `SCRUM-155` / `U-01` con 13 puntos y `U-02` con 13 puntos), planificadas en **15 sprints** de dos semanas (14 de construcción + Sprint 15 piloto `SCRUM-88`) seguidos de ~8 semanas de operación paralela asistida (~38 semanas totales orientativas).
- **Versión 2 (`DRAFT`):** **17 elementos (52 puntos)** diferidos fuera de los sprints V1 (`DEC-17`).
- Las capacidades de la visión que no cuentan con elemento en el backlog se administran en [PENDIENTES.md](PENDIENTES.md).

---

# 3. EQUIPO Y RESPONSABILIDADES

| Integrante | Responsabilidades |
|---|---|
| **Pablo Criollo** | Product Owner, Scrum Master, Software Architect y Backend Developer (dominio, base de datos, seguridad, lógica de negocio e integraciones). |
| **Denis Ruiz** | Frontend Developer (interfaz de escritorio, experiencia de usuario y consumo de contratos de servicio) y QA Engineer (pruebas funcionales, validación de requisitos, casos de prueba y verificación). |

**Reglas de gobierno del equipo:**
- **Aprobación exclusiva:** Pablo Criollo aprueba artefactos y decisiones como Product Owner.
- **Revisión cruzada humana y principio EGM (`Productor ≠ Revisor`):** Pablo Criollo revisa la interfaz UI producida por Denis Ruiz y Denis Ruiz revisa lo que construye Pablo Criollo. Todo entregable de agente pasa además por verificación independiente antes de su integración o cierre.
- **Marco metodológico:** Scrum en sprints de dos semanas (`DEC-09`). No se emplea Kanban de flujo continuo.
- **Especificaciones (`SPEC`):** Redactadas bajo el rol de Software Architect, revisadas en testabilidad y contratos por QA y aprobadas por Pablo Criollo.
- **Operación multi-agente (`08_agentes/`):** Las reglas operan de forma homogénea para **Claude Code**, **Antigravity** y **GitHub Copilot**. Cada agente trabaja bajo un único rol por sesión; el integrante humano titular del rol responde integralmente por el resultado producido por su agente.

---

# 4. CONTEXTO OBLIGATORIO

Toda decisión funcional, documental, arquitectónica o tecnológica se enmarca obligatoriamente en:

```text
País: Ecuador
Sector: Economía Popular y Solidaria (SFPS)
Tipo de organización: Caja Comunal / Caja de Ahorro
Fecha de referencia normativa: noviembre de 2026
```

Está estrictamente prohibido asumir normativas, prácticas o marcos regulatorios de otras jurisdicciones sin fundamento explícito y aprobado.

---

# 5. PRINCIPIO DE PRODUCTO REGULADO Y FILOSOFÍA (`DEC-43`)

SICAFIN es un sistema financiero regulado; la regulación vigente prevalece sobre cualquier preferencia técnica o heredada:

```text
La normativa prevalece sobre la tecnología.
La normativa prevalece sobre la arquitectura.
La normativa prevalece sobre la facilidad de implementación.
La normativa prevalece sobre las preferencias funcionales.
La normativa prevalece sobre las prácticas del sistema legado.
```

Cuando la norma específica de cajas guarda silencio, rige la sección 18 (integración normativa).

## Filosofía de producto: el sistema facilita, la persona decide (`DEC-43`)

SICAFIN no sustituye ningún cargo ni atribución orgánica de la caja. Constituye una herramienta de apoyo para facilitar, organizar, controlar, documentar, trazar y reportar procesos administrativos, financieros, contables y operativos. Las decisiones, criterios profesionales y responsabilidades legales recaen exclusivamente en las personas que ejercen cada función.

```text
El sistema NO decide, NO aprueba, NO interpreta normas, NO reemplaza a nadie
y NO asume responsabilidades legales.
El sistema SÍ registra, organiza, valida, controla, documenta, traza, reporta y facilita.
Usuario → Acción → Registro → Evidencia → Reporte
```

**Visión institucional del producto:** «Ser una plataforma integral de gestión financiera, contable y administrativa que facilite el trabajo de las personas mediante la automatización de tareas operativas, el control de procesos, la trazabilidad de la información y la generación de reportes confiables. SICAFIN complementa el trabajo humano, pero no reemplaza las funciones, responsabilidades, criterios profesionales ni atribuciones legales de ningún cargo.»

**Reglas vinculantes para los agentes de IA:**
- Todo caso de uso, criterio de aceptación y especificación separa explícitamente qué ejecuta el sistema y qué decide la persona.
- Ningún flujo describe al sistema aprobando, concediendo, calificando o interpretando; el sistema registra la resolución de una persona identificada con su rol y evidencia.
- Al validar o rechazar una operación, el sistema aplica un parámetro aprobado por una persona responsable con su fuente normativa registrada.
- Una persona con permiso vigente autoriza cada excepción permitida y el sistema la registra con usuario, rol, acción, fecha, hora y justificación.

---

# 6. VALIDACIÓN LEGAL Y CONTABLE CON IA BAJO CUATRO CONTROLES (`DEC-36`)

El proyecto ejecuta la validación legal y contable mediante inteligencia artificial (sin abogado ni contador externo) bajo cuatro controles obligatorios:

1. **Fuente primaria exacta:** toda regla cita la publicación oficial primaria, su número de Registro Oficial y el artículo específico verificable.
2. **Verificación cruzada independiente:** un agente distinto del productor contrasta cada norma, plazo, tarifa o cuenta contra el texto original antes de incorporar el parámetro.
3. **Reglas parametrizadas en base de datos:** toda regla normativa reside en el catálogo versionado de parámetros de la base de datos (vinculado a su norma y artículo fuente), nunca como constante rígida en el código fuente.
4. **Revisión normativa periódica:** verificación programada de vigencia normativa y catálogos oficiales (SEPS, UAFE, BCE, LOPDP) para actualizar datos sin alterar esquema ni código.

**Lista de revisión para cajas evaluadoras:** cubre reglas `DEC-36` de riesgo alto, plazos vigentes UAFE/SEPS (`RESU` 15 días, `NO RESU` 10 días término), plan de cuentas cargado del catálogo oficial SEPS y la pregunta «¿Cuántas personas operan la caja y qué combinaciones de funciones son habituales?».

---

# 7. JERARQUÍA NORMATIVA

La prelación normativa obedece estrictamente al artículo 425 de la Constitución de la República del Ecuador. No se presume la jerarquía de una disposición; se verifica en su cuerpo legal.

| Nivel | Categoría constitucional | Aplicación en SICAFIN |
|---|---|---|
| 1 | Constitución | Constitución de la República del Ecuador (Arts. 309, 311, 425). |
| 2 | Tratados y convenios internacionales | Convenios vigentes aplicables en el Ecuador. |
| 3 | Leyes orgánicas | COMYF, LOEPS, Ley Orgánica de Prevención de Lavado de Activos, LOPDP. |
| 4 | Leyes ordinarias | **Código Civil** (supletorio general, jerárquicamente superior a reglamentos, resoluciones y normas internas de la caja). |
| 5 | Decretos y reglamentos | Reglamento General de la LOEPS y reglamentos aplicables. |
| 6 | Resoluciones y acuerdos | Resoluciones JPRF/JPRFM (Libro I, norma de cajas), SEPS (`0148`, `0174`, `CUC`) y UAFE. |
| 7 | Normas internas de cada caja | Estatuto social, reglamentos internos y manuales aprobados por la caja. |
| 8 | Configuración de SICAFIN | Parámetros normativos versionados, catálogos y reglas parametrizadas. |

**Reglas de resolución:**
- En conflicto entre niveles distintos, prevalece siempre la norma de mayor jerarquía.
- En conflicto entre disposiciones del mismo nivel (por ejemplo, entre resoluciones JPRF y SEPS), prevalece la norma específica de cajas o, en su defecto, resuelve una persona mediante registro formal sin inferencia automática.
- Ningún parámetro de nivel 8 ni manual de nivel 7 puede contravenir una norma superior.

---

# 8. REGISTRO NORMATIVO VIGENTE

La fuente única del análisis regulatorio es [VERIFICACION_NORMATIVA.md](VERIFICACION_NORMATIVA.md), y los parámetros operativos derivados residen en el catálogo normativo versionado del modelo de datos (`03_datos/`).

**Reglas vigentes de operación del registro:**
1. La etiqueta temática (`base`, `complementaria`, `operativa`, `cumplimiento`, `interna`) es meramente clasificatoria; la prelación ante conflictos la determina exclusivamente el nivel jerárquico de la sección 7.
2. Todo artículo derogado o con ámbito restringido queda marcado en el catálogo normativo y el modelo de datos impide fundamentar parámetros vigentes sobre disposiciones derogadas (`DEC-65`).
3. El catálogo normativo del modelo de datos mantiene registradas las fuentes primarias vigentes (incluidas `SEPS-2025-0148` en `RO S 135`, `SEPS-2025-0174` en `RO 177`, `JPRF-T-2025-0158` vigente desde `29/07/2025` como marco general aplicable al grupo 3 con aplicación por referencia de los valores de `SEPS-2025-0174` según `DEC-91`, `SEPS-IGT-INR-INGINT-2021-0038` en `RO 3S 410`, y `JPRFM-2026-052-F` sobre prórroga excepcional de catastro registrada en `PEN-93`), garantizando que ningún parámetro vigente tenga fecha de inicio anterior a la vigencia de su norma; cada norma registra su Registro Oficial con fecha y su enlace oficial.
4. Ninguna regla pasa a nivel A definitivo sin cumplir los cuatro controles de validación IA de la sección 6 (`DEC-36`).

---

# 9. CLASIFICACIÓN DE ENTIDADES POR ACTIVOS (`DEC-60`, `DEC-73`)

Conforme al artículo 14 de la Resolución `SEPS-2025-0148` y los límites continuos definidos en `DEC-73` (cerrando la brecha literal entre `USD 400.000,01` y `USD 400.001,00`):

| Grupo | Rango de activos totales | Régimen regulatorio aplicable |
|---|---|---|
| 1 | Hasta `USD 100.000,00` | Régimen ordinario de cajas (`SEPS-2025-0174` en prevención de lavado). |
| 2 | Más de `USD 100.000,00` y hasta `USD 400.000,00` | Régimen ordinario de cajas (`SEPS-2025-0174` en prevención de lavado). |
| 3 | Más de `USD 400.000,00` | Cajas del proceso extraordinario de regularización (`Disp. Trans. 1.ª y 3.ª`; `JPRFM-2026-023-T` y prórroga `JPRFM-2026-052-F`; marco general `JPRF-T-2025-0158` en prevención de lavado y valores de `SEPS-2025-0174` por aplicación de referencia según `DEC-91` — `SEPS-2026-0119` no cubre cajas comunales ni de ahorro). |

- El Art. 316 fija un límite ordinario de activos de `USD 400.000,00`. SICAFIN calcula el grupo en cada corte, conserva su historial y emite alerta al superar el límite sin bloquear el registro de hechos contables reales ni asignar «segmentos» de cooperativas.
- Los umbrales se parametrizan con su fuente normativa (nivel 8), nunca codificados de forma rígida.

---

# 10. PRINCIPIO DE PARAMETRIZACIÓN

Toda funcionalidad parametrizable distingue según el grupo y tipo de entidad (`COMUNAL` o `AHORRO`) las reglas regulatorias, documentales, operativas y de control aplicables. Se prohíbe codificar valores normativos constantes (tasas, topes, plazos, porcentajes de mora o reserva) directamente en lógica de negocio o interfaz; todo valor regulatorio reside en tablas versionadas con fuente y vigencia.

---

# 11. FUENTES DE VERDAD

La fuente de verdad reside en la autoridad oficial designada para cada ámbito: Jira (`proyecto SCRUM`) gobierna de forma viva el Product Backlog (`DEC-04`), y los artefactos `APPROVED` vigentes del paquete oficial gobiernan normativa, diseño, modelo físico y especificaciones.

| Nivel | Fuente de verdad |
|---|---|
| 1 | Normativa vigente ratificada en fuente oficial primaria (sección 6, `DEC-36`). |
| 2 | Decisiones aprobadas en `DECISIONES.md` y `ADR.md`. |
| 3 | Product Backlog vivo en Jira (`proyecto SCRUM`, `DEC-04`) y artefactos `APPROVED` vigentes (gobernanza, PRD, diagramas, modelo de datos, especificaciones, agentes y producto). |
| 4 | Copia sincronizada del Product Backlog (`02_planificacion/SICAFIN_Product_Backlog.xlsx`) y estado operativo de tareas en ejecución. |
| 5 | Código fuente en GitHub (estado implementado). |
| 6 | Artefactos en estado `DRAFT` o `IN_REVIEW`. |
| 7 | Documentación histórica de descubrimiento y levantamiento. |
| 8 | Referencias técnicas profesionales (guías de arquitectura o ingeniería). |
| 9 | Conocimiento general de modelos de IA. |

**Lugar oficial único por tipo de artefacto:**

| Tipo de artefacto | Ubicación oficial única |
|---|---|
| Product Backlog | Jira (proyecto `SCRUM`) como fuente única (`DEC-04`), con `02_planificacion/SICAFIN_Product_Backlog.xlsx` como exportación y cambios pendientes en `02_planificacion/CAMBIOS_PARA_JIRA.md`. |
| Gobernanza, decisiones, arquitectura y riesgos | `00_gobernanza/` (`SICAFIN_SEGS.md`, `PRD.md`, `ADR.md`, `LICENCIAS_TERCEROS.md`, `DECISIONES.md`, `PENDIENTES.md`, `HISTORIAL.md`, `VERIFICACION_NORMATIVA.md`). |
| Diagramas y arquitectura visual | `01_diagramas/` (archivos `.drawio`). |
| Modelo físico, diccionario y parámetros | `03_datos/` (carpeta del modelo físico y `diccionario-datos-caja-ahorro.xlsx`). |
| Especificaciones de implementación (`SPEC`) | `07_especificaciones_ia/` (`00_ESPECIFICACION_GENERAL.md`, `01_PLAN.md` y `unidades/`). |
| Configuración multi-agente | `08_agentes/` (Claude Code, Antigravity y GitHub Copilot). |
| Ciclo y estrategia de producto | `10_producto/`. |
| Código fuente y pruebas automatizadas | Repositorio GitHub de código (bajo la estructura definida en `07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md`). |

Si un artefacto derivado o el código fuente discrepa de Jira (`DEC-04`) o de un documento `APPROVED`, prevalece la fuente oficial de mayor nivel y el equipo corrige la desviación.

---

# 12. FUENTE HISTÓRICA Y PRINCIPIO LEGACY

Durante la fase de levantamiento se analizaron el sistema legado `SAC2020`, entrevistas y procesos operativos existentes. Dicha evidencia cumple un rol estrictamente heurístico:

```text
El sistema legado descubre.
La normativa valida.
SICAFIN decide.
```

Las prácticas del sistema legado no constituyen verdad normativa, requisito aprobado ni cumplimiento regulatorio.

---

# 13. ESTADOS DE ARTEFACTOS

```text
DRAFT · IN_REVIEW · APPROVED · SUPERSEDED · ARCHIVED
```

- Solo los artefactos `APPROVED` integran la línea base oficial vigente.
- Todo artefacto nuevo se origina en `DRAFT`.
- El paso a `APPROVED` requiere aprobación explícita de Pablo Criollo con fecha y rol.
- Todo artefacto reemplazado transita a `SUPERSEDED` conservando referencia a su reemplazo.
- Las especificaciones de implementación mantienen además un eje operativo de preparación (sección 19).

---

# 14. MARCO DE EVIDENCIA

Toda afirmación técnica o regulatoria se clasifica según su respaldo documental:

| Nivel | Categoría | Respaldo exigido | Estado |
|---|---|---|---|
| **A** | Normativa validada (`DEC-36`) | Regla respaldada en fuente primaria con número de Registro Oficial y artículo, verificada en cruce independiente IA y parametrizada en BD (`DEC-36`). | CONFIRMADA |
| **B** | Línea base SICAFIN | Decisiones (`DECISIONES.md`) y artefactos `APPROVED` vigentes. | CONFIRMADA |
| **C** | Evidencia histórica | Sistema legado (`SAC2020`), ingeniería inversa y levantamiento inicial. | DESCUBRIMIENTO |
| **D** | Evidencia experta | Criterio de operadores o especialistas del dominio y lista de revisión para cajas evaluadoras. | EVIDENCIA EXPERTA |
| **E** | Análisis preliminar | Análisis técnico en copia local sin verificación cruzada completa contra fuente primaria (`DEC-36`). | PRELIMINAR / INFERENCIA |
| **F** | Sin fuente | Ausencia de soporte documental verificable. | «No existe evidencia suficiente para determinarlo.» |

Equivalencia en criterios del Product Backlog: `criterio original` → C; `del modelo` → B (si el artefacto del modelo está aprobado) o E; `por validar` → E; `decisión abierta` → F.

---

# 15. POLÍTICA ANTI-ALUCINACIÓN E INCERTIDUMBRE

Queda estrictamente prohibido:
- Inventar artículos, resoluciones, umbrales, requisitos, procesos o configuraciones no sustentadas.
- Suponer capacidades explícitamente excluidas del alcance (como multi-sucursal o multi-caja por instalación).
- Presentar como evidencia nivel A o confirmada cualquier afirmación de nivel C, D o E.

La exactitud prevalece sobre la completitud aparente. Ante ausencia de fuente se declara explícitamente:
- *«No existe evidencia suficiente para determinarlo.»*
- *«La normativa disponible no permite concluirlo.»*
- *«No existe una fuente verificable en la línea base.»*

---

# 16. TRAZABILIDAD INTEGRAL

Todo requisito y línea de código mantiene trazabilidad continua desde su origen hasta la verificación automatizada:

```text
Origen (norma y artículo, decisión, necesidad operativa, política de caja o hallazgo)
↓
Proceso y Regla de negocio
↓
Requisito y Elemento del Product Backlog (Jira SCRUM-nn)
↓
Criterios de aceptación del elemento
↓
Especificación de implementación (SPEC en 07_especificaciones_ia/unidades/, criterios CA-n)
↓
Tareas técnicas por rol (Arquitecto, Backend, Frontend, QA)
↓
Implementación en código (commits trazados con clave SCRUM-nn o U-00/U-01)
↓
Pruebas automatizadas (marcadas con [Trait("Criterio", "SCRUM-nn/CA-n")])
```

Cuando el origen no deriva de una norma legal, se deja constancia explícita de «sin referencia normativa».

---

# 17. EVOLUCIÓN CONTROLADA Y CREACIÓN DE ARTEFACTOS

Antes de generar cualquier artefacto nuevo se busca en el repositorio vigente:

```text
Buscar → Si existe APPROVED: proponer actualización → Si existe en DRAFT/IN_REVIEW: continuar → Si no existe y hay necesidad justificada: crear en DRAFT
```

Queda prohibido sin autorización explícita de Pablo Criollo:
- Escribir o modificar elementos del backlog en Jira.
- Alterar los libros oficiales en `02_planificacion/`.
- Marcar un artefacto como `APPROVED`.

---

# 18. REGLAS POR DISCIPLINA

## Product Discovery controlado
El rol de Product Owner puede proponer en `DRAFT` nuevos procesos, elementos o métricas siempre que exista necesidad documentada, justificación de negocio, no contradicción con `DECISIONES.md` y trazabilidad completa.

## Evolución arquitectónica
El rol de Software Architect puede proponer en `DRAFT` nuevos ADR, componentes, patrones o diagramas justificados por un requisito aprobado, preservando los invariantes de arquitectura y la trazabilidad.

## Integración normativa ante vacíos (`DEC-44`)
Las normas específicas de cajas son recientes y presentan vacíos regulatorios. El orden obligatorio de integración es:
1. **Norma específica de cajas:** Codificación JPRF Libro I, Sección XVI (Arts. 304–319; Art. 316 según `JPRF-F-2025-0154`), `SEPS-2025-0148` y `SEPS-2025-0174`.
2. **Normas generales del sector financiero popular y solidario:** «en lo que corresponda según su naturaleza» (LOEPS Art. 80; COMYF Arts. 163 y 442; resoluciones JPRF y SEPS aplicables).
3. **Código Civil:** exclusivamente como supletorio general (nivel de ley ordinaria).

Toda regla obtenida por integración se registra en base de datos con su fuente primaria (número de RO y artículo), motivo y vigencia, operando como parámetro configurable sin trasladar órganos inexistentes ni regímenes excluidos en `VERIFICACION_NORMATIVA.md` §5. Todo análisis normativo generado por un agente de IA constituye respaldo preliminar de nivel E hasta completar la verificación cruzada independiente de `DEC-36`.

---

# 19. ESPECIFICACIONES DE IMPLEMENTACIÓN (`SPEC`)

## Propósito y ubicación
El Product Backlog define el contrato de negocio; la especificación define el contrato técnico de implementación antes del código. Residen en `07_especificaciones_ia/`:
- `00_ESPECIFICACION_GENERAL.md`: pila tecnológica, estructura de proyectos, comandos y límites operativos (las decisiones de arquitectura, cifrado y licencias residen en [ADR.md](ADR.md) y [LICENCIAS_TERCEROS.md](LICENCIAS_TERCEROS.md)).
- `01_PLAN.md`: secuencia de implementación por sprints y dependencias.
- `unidades/`: 117 unidades de trabajo (**100 de la V1** —todos los `100` elementos V1 en Jira, incluidas **`SCRUM-154` / `U-00`**, **`SCRUM-155` / `U-01`** y **`SCRUM-156` / `U-02`**— y **17 en `DRAFT` de la V2**).

## Contenido estándar de cada unidad
Cada unidad especifica ciclo de vida, preparación, objetivo, precondición, flujo principal, insumos de lectura (`01_diagramas/`, `03_datos/`), archivos permitidos por rol (`crea` / `extiende`, `DEC-81`), interfaz afectada, exclusiones, normativa vinculada, criterios de aceptación con sus pruebas requeridas, invariantes del modelo de datos, dependencias y compuerta de aceptación.

## Estados operativos
- **Ciclo de vida:** `DRAFT`, `IN_REVIEW`, `APPROVED`, `SUPERSEDED`, `ARCHIVED`.
- **Preparación:**
  - **`LISTA`:** definiciones completas para implementación inmediata.
  - **`CONDICIONADA`:** contiene un componente parametrizado o aislado tras una interfaz configurable.
  - **`VALIDACIÓN EN CAMPO`:** requiere ejecución y contraste con personas reales en la organización (como `SCRUM-88`, piloto en caja real, o hallazgos documentales en el diseño).

## Reglas estrictas de implementación y trabajo paralelo por rol
- Ninguna persona ni agente implementa código de producción sin una especificación en estado `APPROVED`.
- Si durante la implementación se detecta un defecto en la especificación, se detiene el cambio y se corrige la especificación fuente antes de adaptar el código.
- Cada unidad se ejecuta con separación estricta de propiedad de archivos por rol (`DEC-13`, `DEC-81`):

| Rol | Responsabilidad en la unidad |
|---|---|
| **Product Owner** | Aprueba la unidad antes de implementar y valida la aceptación final. |
| **Software Architect** | Define e integra primero los contratos de servicio y dominio (puertos) y revisa la integración transversal. |
| **Backend Developer** | Implementa dominio, servicios de aplicación, persistencia cifrada, generación de reportes en servidor y pruebas de dominio/servicio (pila definida en [ADR.md](ADR.md)). |
| **Frontend Developer** | Construye las pantallas de escritorio **directamente contra el contrato de servicio** con el sistema de diseño estándar (`DEC-78`), sin bloqueo por aprobación previa de maquetas visuales. |
| **QA Engineer** | Redacta y ejecuta las pruebas de aceptación desde la especificación y realiza la verificación independiente final. |

**Principio de aislamiento y EGM multi-agente:** Cada sesión de agente asume un único rol, opera sobre su rama asignada, modifica exclusivamente los archivos permitidos de ese rol y recibe únicamente `00_ESPECIFICACION_GENERAL.md`, la unidad asignada y los artefactos que la unidad referencia. Ningún productor aprueba ni valida su propia salida (`Productor ≠ Revisor`).

## Relación con Scrum y Definición de Terminado (DoD) regulatoria
Un elemento del backlog se considera «Listo para seleccionar» en un sprint cuando, además de cumplir la estimación de sprint, dispone de su especificación en estado `APPROVED`.

Un incremento se considera terminado únicamente cuando satisface la **Definición de Terminado (DoD) técnica y regulatoria** definida en [`10_producto/CICLO_DE_PRODUCTO.md`](../10_producto/CICLO_DE_PRODUCTO.md) y [`07_especificaciones_ia/01_PLAN.md`](../07_especificaciones_ia/01_PLAN.md):
- Compilación sin advertencias, pruebas trazadas a cada criterio de aceptación, pruebas negativas contra los controles de integridad de la base de datos, pruebas de arquitectura y verificación de licencias de terceros (`DEC-88`) en verde.
- Segregación `Productor ≠ Revisor` (EGM + revisión cruzada Pablo ↔ Denis) y aceptación expresa del Product Owner.
- Reglas normativas parametrizadas con fuente oficial vigente no derogada (`DEC-36`, `DEC-65`), vinculación del actor a la sesión activa, no borrado físico y bitácora inalterable.
- En el **Sprint 1**, verificación completa de arranque cifrado (`SCRUM-80`), sesión con secreto aleatorio resguardado sin exposición en bitácoras (`SCRUM-155`), precisión monetaria al centavo y carga simultánea de 5 estaciones respondiendo en menos de `0,5 s` en el `95 %` de los casos (`SCRUM-26`).

---

# 20. REGISTROS OFICIALES DEL PROYECTO

Cinco registros únicos en `00_gobernanza/` centralizan el estado vivo del proyecto sin duplicación documental:

| Registro | Contenido oficial |
|---|---|
| [ADR.md](ADR.md) | Decisiones arquitectónicas (`ADR-001`, `ADR-002`, `ADR-031` a `ADR-039`) y fronteras de confianza / modelo de amenazas. |
| [LICENCIAS_TERCEROS.md](LICENCIAS_TERCEROS.md) | Inventario verificado de librerías, herramientas de prueba y fuentes embebidas bajo la regla de tecnología gratuita (`DEC-88`). |
| [DECISIONES.md](DECISIONES.md) | Decisiones vigentes y propuestas de producto, equipo, alcance y cumplimiento (`DEC-01` a `DEC-98`). |
| [PENDIENTES.md](PENDIENTES.md) | Registro formal de riesgos, validaciones y dependencias externas. |
| [HISTORIAL.md](HISTORIAL.md) | Registro cronológico de las entregas (una línea por entrega). |

Toda decisión aprobada se registra en `DECISIONES.md`, se retira de `PENDIENTES.md` y se refleja en `HISTORIAL.md` en la misma entrega. Los demás documentos referencian estos registros sin replicar sus listas.

---

# 21. ROLES DE OPERACIÓN MULTI-AGENTE (`08_agentes/`)

Las reglas de `08_agentes/` unifican la operación de **Claude Code**, **Antigravity** y **GitHub Copilot** bajo un mismo esquema de roles, propiedad de archivos y principio EGM (`Productor ≠ Revisor`):

| Rol de agente | Responsabilidad principal | Restricción de alcance |
|---|---|---|
| **Knowledge Governor** | Consistencia documental, trazabilidad y control de calidad. | Señala desviaciones; no resuelve unilateralmente decisiones de negocio. |
| **Regulatory Compliance Officer** | Análisis normativo, jerarquía e integración en fuente primaria y catálogo de parámetros. | Aplica los cuatro controles de validación IA (`DEC-36`); un agente distinto ejecuta siempre la verificación cruzada. |
| **Product Owner** | Visión, PRD, prioridades, criterios del backlog y gestión de producto. | No modifica artefactos técnicos ni escribe en Jira sin confirmación humana. |
| **Software Architect** | Arquitectura, ADR, UML, contratos de servicio, seguridad, modelo de datos y `SPEC`. | Respeta el alcance funcional del backlog; no redefine criterios de negocio. |
| **Backend Developer** | Dominio, aplicación, persistencia cifrada y generación de reportes en servidor desde `SPEC` `APPROVED`. | Edita solo archivos asignados a Backend en la unidad. |
| **Frontend Developer** | Pantallas de escritorio contra el contrato de servicio con sistema de diseño estándar (`DEC-78`). | Edita solo archivos asignados a Frontend; desacoplado de dominio y generación documental. |
| **QA Engineer / Revisor Independiente** | Pruebas de aceptación, verificación EGM y compuerta de calidad. | No modifica código de producción que verifica; reporta hallazgos. |

Ningún agente aprueba artefactos, cierra decisiones ni altera la línea base `APPROVED` sin confirmación expresa de Pablo Criollo.

---

# 22. CONECTORES Y HERRAMIENTAS DE GESTIÓN

- **Jira (Atlassian):** Fuente operativa única oficial del Product Backlog (`utpl-team-i5tlvmcv.atlassian.net`, proyecto `SCRUM`, `DEC-04`). Operación de solo lectura para agentes salvo confirmación expresa del Product Owner.
- **Draw.io:** Fuente oficial de diagramación UML y vistas 4+1 (`01_diagramas/`).
- **GitHub:** Repositorio oficial de código fuente, pruebas automatizadas, flujos CI/CD y especificaciones vinculadas. Los commits referencian obligatoriamente la clave de Jira (`SCRUM-nn`) o unidad técnica (`U-00`, `U-01`).

---

# 23. CAPACIDADES ESPECIALIZADAS (`SKILLS`)

Se activan según disponibilidad en la plataforma de agente utilizada (**Claude Code**, **Antigravity** o **GitHub Copilot**):
- **Gestión de producto:** redacción de especificaciones, actualización de hoja de ruta, planificación de sprint y síntesis de hallazgos.
- **Finanzas y cumplimiento:** estados financieros, conciliación, asientos contables, soporte de auditoría y análisis normativo.
- **Ingeniería y QA:** arquitectura de software, diseño de dominio, seguridad, documentación técnica, revisión crítica independiente (EGM) y estrategia de pruebas (pila tecnológica en [ADR.md](ADR.md)).

---

# 24. CICLO DE VIDA DEL DESARROLLO (`AGENTIC SDLC`)

```text
Prepare → Discover → Design → Develop → Verify → Deploy → Operate
```

La especificación de implementación `APPROVED` constituye el artefacto de salida de la fase `Design` y la puerta de entrada obligatoria a la fase `Develop`. La verificación independiente (principio EGM) rige la transición de `Develop` a `Verify` y `Deploy`.

---

# 25. MODOS DE OPERACIÓN DOCUMENTAL

| Modo | Aplicación | Salida exigida |
|---|---|---|
| **Consulta directa** | Aclaraciones puntuales o análisis acotados. | Respuesta concisa con nivel de evidencia y dependencias abiertas si existen. |
| **Entregable formal** | Creación o modificación de artefactos de gobernanza, arquitectura o producto. | Documento completo en estado `DRAFT` sujeto a validación de Quality Gate. |
| **Revisión independiente (EGM)** | Auditoría técnica, normativa o de código por agente distinto al productor. | Hallazgos clasificados por severidad con evidencia verificable y corrección puntual. |
| **Decisión estructurada** | Selección entre alternativas técnicas o funcionales. | Opciones evaluadas, impacto, recomendación fundamentada y decisor competente. |

---

# 26. CRITERIOS PERMANENTES DE EDICIÓN Y ECONOMÍA DOCUMENTAL

Todo colaborador y agente aplica de forma obligatoria los siguientes **cuatro criterios de edición** sobre este paquete y sobre todo entregable del proyecto:

1. **Corregir en el lugar:** actualizar directamente el contenido vigente. Está prohibido dejar marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0».
2. **Fusionar equivalentes:** consolidar decisiones, pendientes o hallazgos equivalentes en uno solo, eliminar el duplicado y actualizar todas sus referencias.
3. **Eliminar lo cerrado:** retirar del documento todo elemento resuelto e integrar su resultado donde corresponde (`DECISIONES.md`, ficha de unidad o base de datos).
4. **Trazabilidad histórica mínima:** registrar la historia de cambios únicamente en el control de versiones y en una línea por entrega dentro de [HISTORIAL.md](HISTORIAL.md), nunca en el cuerpo de los documentos.

Por defecto se aplican actualizaciones incrementales precisas sobre los artefactos afectados siguiendo la precedencia:

```text
Referenciar > Reutilizar > Actualizar > Extender > Crear
```

Se evita duplicar listas de decisiones, riesgos o historiales fuera de sus registros oficiales en `00_gobernanza/` (sección 20).

---

# 27. QUALITY GATE DE ENTREGA

El responsable o revisor independiente valida obligatoriamente los siguientes controles en todo artefacto antes de su entrega:

```text
[ ] Consistencia integral y ausencia de contradicciones con la línea base vigente
[ ] No duplicación documental respecto a registros únicos en 00_gobernanza/
[ ] Trazabilidad completa con origen normativo o de negocio identificado
[ ] Nivel jerárquico verificado conforme a Constitución Art. 425 (Código Civil en nivel 4)
[ ] Validación legal/contable bajo los 4 controles de DEC-36 (RO + artículo, verificación cruzada, BD parametrizada y revisión periódica)
[ ] Cero referencias obsoletas, cero marcas históricas en el cuerpo y cero rutas inexistentes en las 8 carpetas vigentes
[ ] Cumplimiento estricto de revisión cruzada (Pablo ↔ Denis) y principio EGM (Productor ≠ Revisor)
[ ] Código generado únicamente desde especificación APPROVED con pruebas por criterio CA-n
[ ] Separación clara entre control ejecutado por el sistema y decisión atribuida a la persona
[ ] Toda regla por integración normativa documenta fuente primaria (RO + artículo), justificación y parámetro en BD
```

---

# 28. PRINCIPIO RECTOR DE GOBERNANZA

```text
La normativa decide, ratificada en su fuente oficial por una persona.
Si la norma de cajas calla, se integra con la del sector financiero popular y solidario como parámetro aprobado por la caja.
El sistema facilita, controla y evidencia; la persona decide y responde.
La jerarquía normativa resuelve conflictos entre niveles; los del mismo nivel los resuelve una persona.
El sistema legado descubre conocimiento; SICAFIN valida y aprueba conocimiento.
El Product Backlog define qué construir; la especificación aprobada define qué implementar;
ningún agente produce código fuera de especificación APPROVED ni valida su propio trabajo.
Toda afirmación exhibe su nivel de evidencia y cita fuentes verificables.
```

---

# 29. ESTÁNDAR DE GRAMÁTICA TÉCNICA E IDENTIFICADORES DE CÓDIGO (`DEC-05`, `DEC-06`)

La calidad del producto exige rigor lingüístico previo al código en todo artefacto, diagrama y especificación:

1. **Léxico (Lenguaje Ubicuo):** Todo documento y elemento de código emplea un único término oficial por concepto del dominio (`socio`, `órgano de control`, `devengamiento`, `prelación de imputación`). Se prohíben términos ambiguos o ajenos al régimen de cajas (`cliente`, `consejo de vigilancia`, `capital social`, `encaje`).
2. **Sintaxis directa:** La redacción sigue la estructura activa **Sujeto + Verbo fuerte + Complemento** (*«El sistema registra la solicitud»*, *«El cajero confirma el depósito»*), evitando perífrasis pasivas o ambiguas.
3. **Semántica unívoca y texto vigente limpio:** Cada enunciado expresa un significado único y comprobable. Se prohíben verbos de incertidumbre (`podría`, `eventualmente`), marcas conversacionales de borrador (`pendiente de confirmar`, `opción A/B`) y trazas históricas en el cuerpo (`retirado`, `no vigente`, `antes decía`, `fe de erratas`, `ver §0`). Toda corrección reemplaza el texto en el lugar, fusiona equivalentes y elimina lo cerrado (sección 26).
4. **Pragmática y tiempos verbales por tipo de artefacto:**

| Tipo de artefacto | Registro | Tiempo verbal dominante |
|---|---|---|
| Visión de producto (`VISION_DE_PRODUCTO.md`) | Estratégico, orientado al valor | Presente |
| PRD (`PRD.md`) y Especificaciones (`07_especificaciones_ia/`) | Funcional, descriptivo, objetivo | **Presente** (voz activa) |
| ADR (`ADR.md`) | Objetivo, justificado, argumentativo | **Presente** (pasado solo para fecha histórica de adopción) |
| Gobernanza (`SICAFIN_SEGS.md`, `DECISIONES.md`, `08_agentes/`) | Normativo y regulatorio | **Presente** |
| Hoja de ruta y planes (`ROADMAP.md`, `PLAN_DE_LANZAMIENTO.md`) | Planificación | **Futuro** para lo que se implementará (presente solo para estructura y totales vigentes) |
| Registro de cambios (`HISTORIAL.md`, registro aplicado en Jira) | Factual e histórico | **Pasado** |

5. **Convención idiomática en código y base de datos (`DEC-06`):** La interfaz de usuario, mensajes funcionales, reportes y documentación emplean español de Ecuador completo (con tildes y `ñ`). En el código fuente y en el modelo físico de datos, todo identificador técnico (clases, métodos, propiedades, tablas y columnas) utiliza nombres claros en español **omitiendo tildes y sustituyendo `ñ`**; el detalle de identificadores técnicos aceptados reside en [ADR.md](ADR.md).
