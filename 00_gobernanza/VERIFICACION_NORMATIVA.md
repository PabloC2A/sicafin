# SICAFIN · Marco de Cumplimiento y Verificación Normativa

**Estado:** Línea base normativa actualizada al **23/11/2026** (`DEC-36`, `DEC-86`). Este documento consolida la trazabilidad regulatoria y contable validada con inteligencia artificial bajo los cuatro controles de `DEC-36`, sin abogado ni contador externo.

**Propósito:** Consolidar en una única fuente las normas que rigen a las cajas comunales y cajas de ahorro del Ecuador, el estado documental de las fuentes consultadas y las reglas operativas resultantes para SICAFIN. La historia de cambios consta en [HISTORIAL.md](HISTORIAL.md), las decisiones de producto y cumplimiento en [DECISIONES.md](DECISIONES.md), las de arquitectura en [ADR.md](ADR.md) y las preguntas abiertas y dependencias en [PENDIENTES.md](PENDIENTES.md). La definición única de «término» para todo el producto consta en [PRD.md](PRD.md) §6.

---

## 1. Reglas de evidencia y controles `DEC-36`

1. **Validación normativa y contable bajo cuatro controles (`DEC-36`):** El proyecto ejecuta la validación legal y contable con inteligencia artificial sin abogado ni contador externo, cumpliendo cuatro controles obligatorios:
   - **Control 1 — Fuente primaria exacta:** toda norma, umbral o tasa cita el cuerpo legal, número de Registro Oficial (o resolución oficial emitida) y artículo verificable.
   - **Control 2 — Verificación cruzada independiente:** un agente distinto del productor contrasta cada regla, plazo y artículo contra el texto original antes de su incorporación.
   - **Control 3 — Reglas parametrizadas como datos versionados:** todo valor, límite o vigencia normativa reside en el catálogo normativo y de parámetros versionados del sistema (vinculado a la categoría por activos de la caja), nunca escrito como valor fijo en el software.
   - **Control 4 — Revisión normativa periódica:** verificación programada de vigencia de resoluciones y tablas BCE/UAFE/SEPS para actualizar parámetros sin cambios de esquema.
   - **Lista de revisión para cajas evaluadoras:** cubre reglas `DEC-36` de riesgo alto, plazos vigentes UAFE/SEPS, plan de cuentas cargado del catálogo oficial SEPS y la pregunta clave de operación: **«¿Cuántas personas operan la caja y qué combinaciones de funciones son habituales?»**.
2. **Clasificación de estado de fuente:**
   - **Verificado en publicación oficial del emisor:** texto contrastado contra documento o portal del organismo emisor (SEPS, Junta de Política y Regulación Financiera y Monetaria / BCE, UAFE, Registro Oficial) mediante verificación cruzada independiente (`DEC-36`).
   - **Verificado en copia local de trabajo:** texto contrastado contra el repositorio documental interno en `Leyes/`, sujeto a verificación cruzada contra fuente primaria (`DEC-36`).
   - **Fuente secundaria de referencia:** publicaciones de prensa o resúmenes técnicos utilizados únicamente como insumo de contexto; nunca fundamentan parámetros normativos.
3. **Naturaleza de las reglas en §4:**
   - **Expresa (`E`):** disposición directa de una norma cuyo ámbito incluye expresamente a las cajas comunales y cajas de ahorro.
   - **Por integración (`I`):** disposición tomada del marco del sector financiero popular y solidario o financiero nacional conforme al principio de integración normativa (§2.3). Toda regla integrada opera exclusivamente como parámetro versionado aprobado por el órgano competente de la caja y nunca se presenta como mandato expreso.
   - **Ley general (`L`):** precepto legal de alcance general al sistema financiero nacional que alcanza a las cajas.
4. **Separación entre control del sistema y decisión humana (`DEC-43`):** SICAFIN registra, valida, controla, documenta y reporta. Al rechazar una operación, ejecuta un parámetro aprobado por la caja con fuente registrada; el sistema no interpreta normas ni asume responsabilidad legal.
5. **Trazabilidad estricta:** ningún umbral o restricción normativa se incorpora sin artículo y fuente registrada. Los elementos sin fuente jurídica cerrada se registran en §6 y en [PENDIENTES.md](PENDIENTES.md).

---

## 2. Fuentes y jerarquía normativa

### 2.1 Catálogo de normas del registro

| Norma | Fuente oficial primaria | Copia local (`Leyes/`) | Publicación, alcance y estado de fuente |
|---|---|---|---|
| Constitución de la República | https://www.registroficial.gob.ec | [Constitución](../Leyes/CONSTITUCI%C3%93N%20DE%20LA%20REP%C3%9ABLICA%20DEL%20ECUADOR.md) | RO 449, 20/10/2008, con reformas. Arts. 309, 311 y 425. |
| COMYF, Libro I | https://www.registroficial.gob.ec | [COMYF, Libro I](../Leyes/C%C3%93DIGO%20ORG%C3%81NICO%20MONETARIO%20Y%20FINANCIERO%2C%20LIBRO%20I.md) | RO 332-S, 12/09/2014; copia reformada al 13/10/2025 (6.º Supl. RO 142; renombra la junta como **Junta de Política y Regulación Financiera y Monetaria**, Disp. Gen. Vigésima Novena). |
| LOEPS | https://www.seps.gob.ec/wp-content/uploads/LOEPS.pdf | [LOEPS](../Leyes/LEY%20ORG%C3%81NICA%20DE%20ECONOM%C3%8DA%20POPULAR%20Y%20SOLIDARIA.md) | RO 444, 10/05/2011; copia reformada al 16/05/2023 (RO 311-S). **Nota:** la copia local es anterior a la Ley Orgánica de Transparencia Social (`RO 3S 112`, 28/08/2025); la denominación vigente del órgano regulador es **Junta de Política y Regulación Financiera y Monetaria**. |
| Reglamento General LOEPS | Portal Economía Solidaria | [Reglamento LOEPS](../Leyes/REGLAMENTO%20GENERAL%20DE%20LA%20LEY%20ORG%C3%81NICA%20DE%20LA%20ECONOM%C3%8DA%20POPULAR%20Y%20SOLIDARIA.md) | Copia comercial actualizada al RO 96, 03/10/2025. Arts. 90–92 (definición vigente de cajas). |
| Codificación JPRFM Libro I (Sec. XVI: norma de cajas) | Portal BCE (JPRFM) | [Libro I](../Leyes/LIBRO%20I%20SISTEMA%20MONETARIO%20Y%20FINANCIERO.md) | Arts. 304–319; copia con reenumeración RO 117, 04/09/2025. |
| Resolución JPRF-F-2025-0154 | https://www.bce.fin.ec/storage/JPRF/2025/JPRF-F-2025-0154.pdf | Integrada en Libro I | Sustituye Sección XVI y Art. 363. En vigor 20/05/2025; Supl. RO 51, 03/06/2025. |
| Resolución JPRFM-2026-052-F | https://www.bce.fin.ec/storage/JPRFM/resoluciones/JPRFM-2026-052-F.pdf | [JPRFM-2026-052-F](../Leyes/JPRFM-2026-052-F.md) | Expedida y vigente desde **20/11/2026** (verificada en PDF oficial BCE). Incorpora Disposiciones Transitorias Cuarta (3 meses adicionales excepcionales contados desde el vencimiento de la Transitoria Primera, sin fecha calendario fija) y Quinta (SEPS emite disposiciones operativas hasta **27/11/2026** y evalúa hasta **30/01/2027**). |
| Resolución SEPS-2025-0148 | https://www.registroficial.gob.ec/suplemento-no-135/ | [SEPS-2025-0148](../Leyes/Norma%20de%20control%20para%20la%20constituci%C3%B3n%2C%20gobierno%20y%20liquidaci%C3%B3n%20de%20cajas%20comunales%20y%20cajas%20de%20ahorro.md) | Constitución, gobierno y liquidación. Expedida 10/09/2025; **RO Supl. 135, 30/09/2025** (encabezado oficial verificado); vigente desde 20/11/2025. |
| Resolución SEPS-2025-0174 | https://www.registroficial.gob.ec/registro-oficial-no-177-19/ | [SEPS-2025-0174](../Leyes/SEPS-IGT-IGS-IGJ-INR-INGINT-2025-0174.md) | PLA **exclusivamente para cajas de los grupos 1 y 2** (Art. 2). Expedida 21/10/2025; **RO 177, 03/12/2025** (encabezado oficial verificado). Para el grupo 3 remite (Disp. Gen. Primera y Segunda) a `JPRF-T-2025-0158`, a `SEPS-IGT-2025-0113` (derogada) y, para calificación del oficial, a `SEPS-IGT-INR-INGINT-2021-0038` y reformas. |
| Resolución JPRF-T-2025-0158 | https://www.bce.fin.ec/storage/JPRF/2025/JPRF-T-2025-0158.pdf | [JPRF-T-2025-0158](../Leyes/JPRF-T-2025-0158.md) | Expedida `12/06/2025`; **vigente desde `29/07/2025`** (por Disposición General Primera y Disposición Derogatoria Única; la resolución como acto rige desde su expedición por Disposición Final); publicada en **RO Supl. N.º 70 de `30/06/2025`** (Libro V, Título III). **Marco común de administración de riesgo PLA aplicable a todos los sujetos obligados financieros —grupos 1, 2 y 3—** (Art. 2); regula además designación de titular y suplente cuando aplique (Arts. 16 y 18 g)), ejercicio o designación temporal por el representante legal (Art. 20 r)), cajas sin Unidad de Cumplimiento y oficial a tiempo parcial (Art. 21), perfil y subrogación ante falta de suplente (Art. 22), tercerización excepcional para cajas (Art. 24 penúltimo inc.), reemplazo o subrogación (Art. 25), aviso de salida en 3 días término a SEPS y UAFE (Art. 27), revisión anual del Manual (Art. 30), tope de 12 meses de actualización de contrapartes (Art. 36 num. 9) y transferencias electrónicas (Art. 37). `SEPS-2025-0174` añade especificidades para los grupos 1 y 2. |
| Resolución SEPS-IGT-INR-INGINT-2021-0038 *(y reformas `2021-0171`, `2021-0370` y `2024-0122`)* | https://www.seps.gob.ec/wp-content/uploads/Norma-de-control-para-la-calificacion-de-oficiales-de-cumplimiento-de-las-entidades-del-Sector-Financiero-Popular-y-Solidario.pdf | [SEPS-IGT-INR-INGINT-2021-0038](../Leyes/SEPS-IGT-INR-INGINT-2021-0038.md) | Expedida y vigente desde `23/02/2021` (Disposición Final); **RO 3S 410 de `15/03/2021`** (verificado en `registroficial.gob.ec`); reformada por `SEPS-IGT-INR-INSESP-INGINT-2024-0122` de `03/07/2024`. Norma de calificación de oficiales de cumplimiento del SFPS a la que remite `SEPS-2025-0174` Disp. Gen. Segunda para el grupo 3 (`DEC-91`). |
| Resolución SEPS-IGT-IGS-IGJ-INR-INSESF-INGINT-2026-0119 | https://www.seps.gob.ec/sdm_downloads/resolucion-seps-igt-igs-igj-inr-insesf-ingint-2026-0119/ | [SEPS-IGT-IGS-IGJ-INR-INSESF-INGINT-2026-0119](../Leyes/SEPS-IGT-IGS-IGJ-INR-INSESF-INGINT-2026-0119.md) | Expedida 29/07/2026; Primer Supl. RO 351, 20/08/2026. **Su Art. 2 cubre COAC, mutualistas, cajas centrales y CONAFIPS; no cubre cajas comunales ni de ahorro.** Derogó `SEPS-IGT-2025-0113`; para el grupo 3 rige íntegra `JPRF-T-2025-0158` y se aplican por referencia los parámetros de `0174` (`DEC-91`). |
| Ley de Prevención de Lavado de Activos | https://www.gob.ec/regulaciones/ley-organica-prevencion-deteccion-combate-delito-lavado-activos-financiacion-otros-delitos | [Ley de Lavado](../Leyes/LEY%20ORG%C3%81NICA%20DE%20PREVENCI%C3%93N%20DE%20LAVADO%20DE%20ACTIVOS.md) | 4.º Supl. RO 610, 29/07/2024; vigente desde 29/07/2025 (Disposición Final Única). Texto consolidado al RO S 223 de 11/02/2026: reformas de la Ley Orgánica de Transparencia Social (RO 3S 112 de 28/08/2025, Arts. 16, 17.2, 17.3, 21, 23.1–23.3, 34, 48.1, 55, 80 y 81). El Decreto Ley 477 fue declarado inconstitucional con efecto retroactivo (RO S 8 de 27/03/2025). |
| Código del Trabajo Art. 65 (feriados y su traslado) | https://www.arcotel.gob.ec/wp-content/uploads/2017/03/017_ley-reformatoria-ley-organica-s-p.pdf | [Ley reformatoria de feriados](../Leyes/LEY%20ORG%C3%81NICA%20REFORMATORIA%20A%20LA%20LOSEP%20Y%20AL%20C%C3%93DIGO%20DEL%20TRABAJO%20%28FERIADOS%29.md) | RO S 906 de 20/12/2016. Base del calendario de feriados que trae el sistema (`DEC-92`); el decreto ejecutivo anual del cronograma prevalece (Disp. Gen. Cuarta). |
| LOTAIP | https://www.asambleanacional.gob.ec/es/system/files/ro-245-2do-supl-07-02-2023.pdf | [LOTAIP](../Leyes/LEY%20ORG%C3%81NICA%20DE%20TRANSPARENCIA%20Y%20ACCESO%20A%20LA%20INFORMACI%C3%93N%20P%C3%9ABLICA.md) | RO 2S 245 de 07/02/2023. Sentencia 21-23-IN/24 derogó solo la Transitoria Novena. Las cajas no son sujetos obligados por regla general (`DEC-95`). |
| Resoluciones e instructivos UAFE | https://www.uafe.gob.ec/sujetos-obligados/ | No reside en `Leyes/` | Formatos y canales técnicos RESU, NO RESU y ROS (`V-03`/`V-15`). |
| Codificación JPRM-2025-006-M | Portal BCE | [JPRM-2025-006-M](../Leyes/CODIFICACION-JPRM-2025-006-M.md) | RO 104, 18/08/2025; política monetaria y operaciones del BCE. |
| CUC-2023 (Res. `SEPS-2022-0194` y reformas `2023-0345` y `2025-0100`) | https://seps.gob.ec/wp-content/uploads/SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194.pdf | [CUC-2023](../Leyes/CUC-2023.md) · [2023-0345](../Leyes/SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345.md) · [2025-0100](../Leyes/SEPS-IGT-2025-0100.md) | `SEPS-2022-0194` (28/06/2022, vigente desde `01/01/2023`, **RO 4S 117 de `01/08/2022`**) obliga únicamente a cooperativas de ahorro y crédito, cajas centrales, CONAFIPS y mutualistas —**no incluye cajas comunales ni de ahorro**—; SICAFIN lo adopta como **decisión de diseño** (`DEC-45`). Reformas oficiales descargadas de `seps.gob.ec`: `2023-0345` (31/10/2023: `1620`, `1699`/`169920`, `3201`) y `2025-0100` (04/07/2025: `330405`/`330410` mutualistas, `740640` COAC/mutualistas, órgano regulador = JPRFM); ninguna de sus cuentas aplica a cajas. En `Leyes/CUC-2023.md` prevalece la versión posterior a `2023-0345` donde existen páginas mixtas (`3201`, `1620`/`162010`, `169920`). |
| LOPDP | https://www.registroficial.gob.ec | [LOPDP](../Leyes/LEY%20ORG%C3%81NICA%20DE%20PROTECCI%C3%93N%20DE%20DATOS%20PERSONALES.md) | RO 5S 459, 26/05/2021; Art. 43 primer inciso reformado por RO 5S 290, 22/05/2026 (`5` días término a Autoridad/SEPS/CSIRT; `2` días término encargado; Art. 46: `3` días término titular; Art. 42: EIPD; Art. 48: delegado — figura incierta para cajas). |
| Reglamento General de la LOPDP (`DE 904`) | https://www.cosede.gob.ec/wp-content/uploads/2023/12/REGLAMENTO-GENERAL-A-LA-LEY-ORG%C3%81NICA-DE-PROTECCION-DE-DATOS-PERSONALES_compressed-1.pdf | [LOPDP y Reglamento](../Leyes/LEY%20ORG%C3%81NICA%20DE%20PROTECCI%C3%93N%20DE%20DATOS%20PERSONALES.md) | Decreto Ejecutivo 904 (06/11/2023), **RO Supl. 435, 13/11/2023** (encabezado oficial verificado en copia oficial COSEDE/Lexis y añadido al archivo local); Art. 9: eliminación, bloqueo o anonimización. |
| Ley Orgánica para el Fortalecimiento de la Ciberseguridad | https://www.asambleanacional.gob.ec/es/system/files/ro_29.pdf | [Ley de Ciberseguridad](../Leyes/LEY%20ORG%C3%81NICA%20PARA%20EL%20FORTALECIMIENTO%20DE%20LA%20CIBERSEGURIDAD.md) | 5.º Supl. RO 290, 22/05/2026; Art. 14 reforma el primer inciso del Art. 43 de la LOPDP (notificación a Autoridad, organismo de control competente y CSIRT). |
| Código Civil | https://www.registroficial.gob.ec | [Código Civil](../Leyes/C%C3%93DIGO%20CIVIL.md) | Ley ordinaria; supletorio general (copia local al 04/03/2026). |
| Resoluciones JPRFM 2026 (023-T, 008-F, 033-F, 036-M, 048-T, 051-F) | Portal BCE (JPRFM) | No reside en `Leyes/` | Documentos oficiales consultados el 16/11/2026. |
| Tasas de interés máximas BCE | Portal Estadístico BCE | No reside en `Leyes/` | Publicación mensual vigente; noviembre 2026 consultada el 18/11/2026. |

**Documentos de referencia institucional SEPS (no normativos):** Formatos guía de manuales de PLA, captaciones y crédito para cajas comunales y cajas de ahorro, oficio circular `SEPS-SGD-IGS-2026-10035-OFC` y manuales internos de la caja piloto (aprobados el 10/08/2026). Sirven exclusivamente como referencia operativa y organizacional.

### 2.2 Jerarquía normativa (Constitución Art. 425)

Conforme al orden jerárquico de aplicación de normas establecido en el artículo 425 de la Constitución de la República del Ecuador («La Constitución; los tratados y convenios internacionales; las leyes orgánicas; las leyes ordinarias; […] los decretos y reglamentos; las ordenanzas; los acuerdos y las resoluciones»), la jerarquía operativa aplicable en SICAFIN es:

1. **Constitución de la República del Ecuador** (Arts. 309, 311 y 425: reconoce a las cajas y bancos comunales y cajas de ahorro dentro del sector financiero popular y solidario).
2. **Tratados y convenios internacionales** vigentes aplicables al Ecuador.
3. **Leyes orgánicas:** Código Orgánico Monetario y Financiero (`COMYF`), Ley Orgánica de Economía Popular y Solidaria (`LOEPS`), Ley Orgánica de Prevención de Lavado de Activos, Ley Orgánica de Protección de Datos Personales (`LOPDP`) y Ley Orgánica para el Fortalecimiento de la Ciberseguridad.
4. **Leyes ordinarias:** **Código Civil**, jerárquicamente superior a los reglamentos, resoluciones y normas internas de la caja; actúa en SICAFIN únicamente como norma supletoria general cuando la legislación financiera y popular y solidaria no contiene regla específica.
5. **Decretos y reglamentos:** Reglamento General de la LOEPS y reglamentos de leyes orgánicas aplicables (`RGLOPDP`).
6. **Resoluciones de regulación y control:** Resoluciones de la **Junta de Política y Regulación Financiera y Monetaria** (antes JPRF: Codificación Libro I, norma de cajas, `JPRF-T-2025-0158`, `JPRFM-2026-052-F`) y de la SEPS (`SEPS-2025-0148`, `SEPS-2025-0174`, `CUC`), así como instructivos de la UAFE.
7. **Normativa interna de cada caja:** estatuto social, reglamentos internos y manuales aprobados por sus órganos competentes (norma de cajas Arts. 313–314).
8. **Configuración parametrizada en SICAFIN:** parámetros normativos versionados y catálogos subordinados a todos los niveles anteriores.

Dentro de un mismo nivel jerárquico prevalece la norma específica de cajas. **Límite de potestad normativa de la SEPS (`COMYF` Art. 62, último inciso):** la Superintendencia expide normas de control en las materias propias de su competencia *sin que puedan alterar o innovar las disposiciones legales ni las regulaciones que expida la Junta de Política y Regulación Financiera y Monetaria*. Las dudas de aplicación normativa corresponden a la SEPS (norma de cajas, Disposición General Cuarta; `SEPS-2025-0174` Disp. Gen. Quinta).

#### Tabla de conflictos de fuentes y criterio de prevalencia (`COMYF` Art. 62 último inciso)

| Conflicto entre fuentes | Regla en conflicto A | Regla en conflicto B | Regla que prevalece y fundamento |
|---|---|---|---|
| **Aviso de salida del oficial de cumplimiento** | `JPRF-T-2025-0158` Art. 27: **3 días término** al organismo de control **y** a la UAFE | `SEPS-2025-0174` Art. 31: 10 días solo a la SEPS | **Rige 3 días término a SEPS y UAFE (`DEC-93`):** `0158` solo delega a la SEPS el plazo de designación del reemplazo; conforme a `COMYF` Art. 62 último inciso, `0174` Art. 31 se lee como la notificación escrita del representante legal a la SEPS dentro de esos 3 días. |
| **Revisión periódica del Manual PLA** | `JPRF-T-2025-0158` Art. 30: **12 meses** (revisión anual) | Plantilla guía SEPS (no normativa): 24 meses | **Rige 12 meses (`DEC-68`):** norma de la Junta prevalece sobre documento guía no normativo. |
| **Actualización de datos de contrapartes** | `JPRF-T-2025-0158` Art. 36 num. 9: tope máximo **12 meses** | Configuración libre sin tope superior | **Rige tope máximo de 12 meses** (entre `1` y `12` meses; valor por defecto `12`, configurable por la caja dentro de ese rango). |
| **Composición del Comité de Cumplimiento** | `SEPS-2025-0174` Art. 22: **3 miembros** y al menos una sesión ordinaria al año | `JPRF-T-2025-0158` Art. 19: composición amplia de entidades mayores | **Rige 3 miembros para cajas de los grupos 1 y 2 (`DEC-93`):** norma específica de cajas adaptada a su naturaleza jurídica (`0158` Art. 19 remite «de acuerdo con su naturaleza jurídica»). |
| **Niveles de riesgo PLA** | `SEPS-2025-0174` Arts. 40 y 47: **3 niveles** (bajo, medio, alto) | Clasificaciones de 4 niveles de otras guías | **Rigen 3 niveles (`DEC-94`):** bajo (diligencia simplificada, prohibida ante sospecha), medio y alto (diligencia reforzada; sin categoría «estándar»). |

### 2.3 Principio de integración normativa (`DEC-44`)

Ante vacíos regulatorios en la normativa específica de cajas, el análisis sigue estrictamente este orden:

1. **Norma específica de cajas:** Codificación Libro I, Sección XVI (Arts. 304–319); `SEPS-2025-0148`; `SEPS-2025-0174` (grupos 1 y 2).
2. **Normas superiores o generales del sector financiero popular y solidario**, en lo que corresponda según la naturaleza de la caja:
   > **LOEPS, Art. 80.- Disposiciones supletorias.-** Las cooperativas de ahorro y crédito, entidades asociativas o solidarias, cajas y bancos comunales, y cajas de ahorro, en lo no previsto en este Capítulo, se regirán en lo que corresponda según su naturaleza por las disposiciones establecidas en el Título II de la presente Ley; con excepción de la intervención que será solo para las cooperativas de ahorro y crédito.

   > **COMYF, Art. 442.- Normativa supletoria.** Las entidades del sector financiero popular y solidario, en todo lo no previsto específicamente para este sector en este Código, se regirán por lo dispuesto en la Ley Orgánica de la Economía Popular y Solidaria.

   El Art. 160 del COMYF integra al sector financiero popular y solidario en el sistema financiero nacional y el Art. 163.3 incluye expresamente a las «cajas y bancos comunales y cajas de ahorro».
3. **Código Civil**, exclusivamente como supletorio general (nivel de ley ordinaria). No se aplican normas ajenas al sector financiero ni de otras jurisdicciones.

Toda regla adoptada por integración se registra con su fuente, justificación y órgano aprobador de la caja, operando como parámetro configurable sin trasladar órganos inexistentes en la estructura estatutaria de las cajas.

---

## 3. Registro de verificación documental

### 3.1 Matriz de revisión de fuentes

Criterios de resultado: **Coincide** (el texto en SICAFIN refleja la fuente consultada), **Difiere** (requiere ajuste de cita o regla) y **Ámbito restringido** (norma general o de otros sujetos que no cubre directamente a cajas). Cada fila registra su estado de verificación cruzada bajo `DEC-36`.

| N.º | Norma y artículos revisados | Fuente consultada y estado | Fecha | Resultado | Impacto en SICAFIN |
|---|---|---|---|---|---|
| R-01 | Norma de cajas, Arts. 316, 316.1–316.3, 317 | Publicación oficial SEPS/BCE (huella `FBEBCF38…A6D6`); pendiente DEC-36 | 16/11/2026 | Coincide | Límites, cuenta única, una oficina, sin seguro, reportes (§4.2). |
| R-02 | Norma de cajas, Arts. 304–315, 318–319 y Disp. | Copia local de trabajo (`Libro I`); pendiente DEC-36 | 17/11/2026 | Coincide | Tipos de caja, vínculo, gobierno, liquidación, regularización (§4.1, §4.5). |
| R-03 | Libro I, Art. 363 (moratoria de constitución) | Publicación oficial SEPS/BCE y copia local; pendiente DEC-36 | 18/11/2026 | Vigente | Sin flujo de constitución de cajas nuevas (§4.5). |
| R-04 | SEPS-2025-0148, Arts. 1–71 y disposiciones | Copia local + verificación RO Supl. 135 (30/09/2025); pendiente DEC-36 | 23/11/2026 | Coincide (tablas Arts. 49–55 ilegibles; errata Art. 69) | Gobierno, asambleas, dignatarios, liquidación; vigencia 20/11/2025. |
| R-05 | SEPS-2025-0174, Arts. 1–58 (incl. Art. 2, 21.4, 22, 24.4, 25 inc. 3, 26, 31, 32, 40, 47) y Disp. Gen. Primera, Segunda y Quinta | Contraste cruzado por verificador externo independiente (23/11/2026) contra `Leyes/` y portal Registro Oficial (RO 177, 03/12/2025); pendiente validación de caja evaluadora (`DEC-36`) | 23/11/2026 | Coincide | PLA grupos 1 y 2; suplencia temporal sin aprobación previa hasta término máximo de 30 días (`DEC-87`); Comité 3 miembros (`DEC-93`); calificación 24 meses; diligencia simplificada o reforzada sin «estándar» (`DEC-94`); grupo 3 remite a `0158` y `0038` (`DEC-91`). |
| R-06 | Ley de Lavado, Arts. 17.3, 27, 48.1, 57, 58, 59, 81 y Disp. Final Única | Contraste cruzado por verificador externo independiente (23/11/2026) contra el texto consolidado al RO S 223 de 11/02/2026; pendiente validación de caja evaluadora (`DEC-36`) | 23/11/2026 | Coincide | Vigencia efectiva verificada: `29/07/2025`; ROS término de `5` días desde conocimiento, RESU primeros `15` días por plazo de un mes (prórroga de hasta `3` días término si la UAFE la concede a solicitud motivada), NO RESU término de `10` días, órdenes de la UAFE y fondos retenidos con plazos de 72 horas y 5 días término (`DEC-96`). |
| R-07 | SEPS-IGT-IGS-IGJ-INR-INSESF-INGINT-2026-0119 (Art. 2 y Disp. Derogatoria), JPRF-T-2025-0158 (Arts. 2, 16, 18 g)/m), 19, 20 r), 21, 22, 24 penúltimo inc., 25, 27, 30, 36 num. 9/11 a), 37, Disp. Gen. Primera y Derogatoria) y SEPS-IGT-INR-INGINT-2021-0038 (y reforma `2024-0122`) | Publicación oficial RO S 351 (20/08/2026), RO Supl. 70 (30/06/2025), RO 3S 410 (15/03/2021) y PDFs oficiales BCE/SEPS en `Leyes/`; contraste independiente (23/11/2026) | 23/11/2026 | **Ámbito restringido (`0119` no cubre cajas); `0158` rige grupos 1–3 desde 29/07/2025** | `0119` Art. 2 cubre COAC, mutualistas, cajas centrales y CONAFIPS (no cajas) y derogó `SEPS-IGT-2025-0113`. `JPRF-T-2025-0158` entra en vigor el `29/07/2025` por Disp. Gen. Primera (la resolución rige desde su expedición `12/06/2025`) y rige íntegra para grupos 1 a 3 (`0174` añade especificidades para grupos 1 y 2; en grupo 3 se aplican por referencia los valores de `0174` y `0038` para calificación, `DEC-91`). |
| R-08 | COMYF Arts. 130, 148, 160, 163, 194, 204–207, 227–228, 442, 458 *(el Art. 320 citado en exclusiones pertenece a la Codificación Libro I, no al COMYF)* | Copia local de trabajo; pendiente DEC-36 | 23/11/2026 | Coincide (Art. 148 es prohibición al Estado) | Tasas, anatocismo, provisiones, castigo, supletoriedad (§4.7, §4.8); `DEC-25` declarada decisión de producto. |
| R-09 | LOEPS Arts. 12–13, 50, 53–54, 78–80, 95 (vigente, sustituido), 106–108, 139, 152.3, 167–168 y Disp. Gen. Segunda y Tercera | Copia local de trabajo anterior a Ley de Transparencia Social (`RO 3S 112`, 28/08/2025). **Artículos derogados:** `81–94, 96–105 y 109–120` (incluye Art. 85 derogado por RO Supl. 332 de 12/09/2014); Art. 95 sustituido y vigente; pendiente DEC-36 | 23/11/2026 | Coincide | Integración, reserva de cooperativas como referencia no vinculante (`DEC-47`), descuento rol, contabilidad y balance social. |
| R-10 | Reglamento LOEPS Arts. 90–92 | Copia local de trabajo y portal MIES; pendiente DEC-36 | 13/11/2026 | Coincide | Definición y vínculo por tipo de caja y remisión normativa a la Junta. |
| R-11 | Libro I, Tít. I, Cap. XI, Secs. I–II (Arts. 1–2, 8–12, 16, 22, 37) | Copia local y tabla oficial BCE nov. 2026; pendiente DEC-36 | 18/11/2026 | Coincide | Tasas máximas por segmento; recargo de mora por tramos (§4.9). |
| R-12 | Libro I, Cap. XXXVI, Sec. IV (29–56) y Sec. V (57–73) | Copia local de trabajo y presentación SEPS; pendiente DEC-36 | 18/11/2026 | Ámbito restringido (COAC/mutualistas) | Fuente de integración para calificación, provisiones y castigo (§4.8). |
| R-13 | Libro I, Cap. XXXVI, Sec. XIV (289–302) y Cap. XXV Art. 11 | Copia local de trabajo; pendiente DEC-36 | 18/11/2026 | Ámbito restringido | Fuente de integración: cero cargos de crédito y básicos gratuitos (§4.8, §4.10). |
| R-14 | Codificación JPRM-2025-006-M (Tít. II Art. 1, 94, 252, 257, 266, Anexo 2) | Publicación oficial BCE; pendiente DEC-36 | 16/11/2026 | Coincide | `DEC-39` a `DEC-41`: excluye cuenta corriente, SCP, TBC y reportos. |
| R-15 | JPRFM-2026-051-F, Arts. 1–7 y disposiciones | Publicación oficial BCE; pendiente DEC-36 | 16/11/2026 | Coincide | Diferimiento extraordinario potestativo; V1 manual (§4.8). |
| R-16 | JPRFM-2026-023-T, 008-F, 033-F, 036-M, 048-T | Publicación oficial BCE; pendiente DEC-36 | 16/11/2026 | Coincide | Marco PLA, equidad/TEA, reporte crediticio y exclusiones (§4.4, §4.8, §5). |
| R-17 | CUC-2023 (`SEPS-2022-0194` RO 4S 117, `2023-0345`, `2025-0100`, alcance y cuenta 1605) | PDFs oficiales descargados de `seps.gob.ec` en `Leyes/`; contraste independiente (23/11/2026) | 23/11/2026 | Ámbito restringido (no incluye cajas) | `2022-0194` obliga a COAC, cajas centrales, CONAFIPS y mutualistas (no cajas); adoptado por decisión de diseño (`DEC-45`). `0345` y `0100` no agregan cuentas de cajas; prevalece versión post-`0345` en `CUC-2023.md`. |
| R-18 | Código Civil Arts. 1610–1614, 2099–2115, 2392–2424 | Copia local de trabajo; pendiente DEC-36 | 12/11/2026 | Coincide (Art. 1611) | Imputación de pagos corregida (`DEC-27`; §4.8). |
| R-19 | LOPDP Arts. 7–8, 10, 12–20, 37, 39–48; RGLOPDP Art. 9 (`DE 904`); Ley de Ciberseguridad Art. 14 | Contraste cruzado por verificador externo independiente (23/11/2026) contra `Leyes/` (`RO 5S 459`, `RO Supl. 435` verificado en COSEDE, `RO 5S 290`); pendiente validación de caja evaluadora (`DEC-36`) | 23/11/2026 | Coincide | Derechos `15` días; incidentes (régimen cierto Art. 43): término de `5` días (Autoridad/SEPS/CSIRT), `3` días (titular, Art. 46) y `2` días (encargado); EIPD Art. `42`; delegado (Art. 48) figura incierta para cajas; normas SEPS `0157`/`0159`/`2022-002` no aplican a cajas (§4.11). |
| R-20 | Constitución Arts. 309, 311, 425 | Copia local de trabajo; pendiente DEC-36 | 12/11/2026 | Coincide | Jerarquía normativa constitucional (§2.2). |
| R-21 | Libro I, Tít. I, Cap. XI, Art. 37 (recargo de mora 5/7/9/10 %) | Contraste cruzado por verificador externo independiente (23/11/2026) contra `Leyes/LIBRO I` (p. 50) y publicaciones BCE (`051-2013`, `133-2015-M`); RO 628 de 16/11/2015; pendiente validación caja (`DEC-36`) | 23/11/2026 | Vigente (aplica por integración) | Fundamenta tramos de recargo de mora vigentes (§4.9) como parámetro aprobado por la caja. |
| R-22 | Resolución JPRFM-2026-052-F (Arts. 1–2, Disp. Transitorias Cuarta y Quinta) | PDF oficial primario del BCE (`JPRFM-2026-052-F.pdf`) incorporado en `Leyes/` el 23/11/2026; contraste independiente | 23/11/2026 | Coincide | Amplía por 3 meses adicionales excepcionales el plazo de catastro contados desde el vencimiento de la Transitoria Primera (sin fecha calendario fija); obliga a SEPS a emitir reglas operativas hasta `27/11/2026` y evaluar hasta `30/01/2027` (`PEN-93`). |

#### Detalle técnico-jurídico de `R-21`: Origen y vigencia del recargo por mora (Art. 37)
- **Trazabilidad normativa:** la tabla de recargos (1–15 días: `5 %`; 16–30 días: `7 %`; 31–60 días: `9 %`; más de 60 días: `10 %`) se originó en la Regulación BCE `051-2013` (29/11/2013, 2.º Supl. RO 138 de 05/12/2013), fue trasladada sin variación de fondo a la Resolución `JPRMF 133-2015-M` (Cap. VI, Art. 31, 29/09/2015) y posteriormente codificada y renumerada hasta el Art. 37 de la Subsección VI, Sección II, Capítulo XI, Título I del Libro I (última nota de renumeración `JPRMF 537`, RO 38 de 12/09/2019).
- **Verificación de vigencia frente a la derogatoria de 2022:** en la copia oficial de trabajo (`Leyes/LIBRO I SISTEMA MONETARIO Y FINANCIERO.md`), el artículo 37 derogado por la Resolución N.º 2 (RO S 2 de 14/02/2022, pág. 27) pertenece a la sección de *Programa de Inversión de Excedentes de Liquidez*; el artículo 37 de la Sección II, Capítulo XI, Título I sobre interés de mora (pág. 50) **no fue derogado y permanece vigente**.
- **Alcance y aplicación en SICAFIN:** el precepto refiere a «entidades financieras» del «sistema financiero nacional» sin nombrar expresamente a las cajas. En consecuencia, rige por **integración normativa** (`COMYF` Arts. 130, 160 y 163; `DEC-44`) mediante los parámetros de recargos de mora vigentes aprobados por el órgano competente de la caja. La Res. `133-2015-M` se publicó en el RO 628 de 16/11/2015.

---

## 4. Reglas normativas vigentes para SICAFIN

Convenciones de columna **Tipo**: **`E`** (expresa para cajas), **`I`** (por integración normativa), **`L`** (ley general del sistema financiero aplicable). Para evitar ambigüedad con el uso de «Grupo» en otras normas, la clasificación de activos de `SEPS-2025-0148` Art. 14 se denomina **categoría por activos** (`categoria_activos`: grupos 1, 2 y 3).

### 4.1 Socios y vínculo común por tipo de caja

> **Cita textual — Norma de cajas (`JPRF-F-2025-0154`), Art. 309.- Naturaleza.-** «Las cajas son entidades financieras de la economía popular y solidaria que se forman de manera voluntaria por socios que tienen un vínculo común verificable, con sus aportes económicos en calidad de ahorros, y que, sin poder captar fondos de terceros, tendrán su propia estructura de gobierno, administración, representación, rendición de cuentas, y se registrarán en el catastro correspondiente. Por las características asociativas de estas cajas, no constituyen capital social.»

**Resumen normativo — Norma de cajas, Art. 310 (Vínculo común):** exige aceptar únicamente socios con un mismo vínculo común verificable según el tipo de entidad: vínculo geográfico en una sola comunidad, recinto o barrio legalmente reconocido para cajas comunales (`Art. 310.1`); y único gremio, institución, empleador común, grupo familiar o barrial, o socios de una asociación o cooperativa distinta a las de ahorro y crédito para cajas de ahorro (`Art. 310.2`).

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Socio = persona natural capaz con vínculo común | Norma cajas Arts. 306.g, 307–310; SEPS-2025-0148 Arts. 2, 4–6 | E | Impide activar socio sin documento de vínculo, identidad y acta de admisión | Órgano competente admite; secretario certifica |
| `COMUNAL`: residencia única en comunidad/barrio reconocido | Arts. 307 y 310.1; Regl. LOEPS Art. 90; SEPS-2025-0148 Art. 4 | E | Valida la localidad del socio contra la registrada por la caja | Documenta área y resuelve excepciones territoriales |
| `AHORRO`: gremio, institución, empleador, familia o barrio legal | Arts. 308 y 310.2; Regl. LOEPS Art. 91; SEPS-2025-0148 Art. 5 | E | Exige documento de pertenencia y constancia legal del grupo | Verifica autenticidad y aprueba admisión |
| Prohibición de operaciones con terceros | Arts. 309, 316.1, 317; COMYF Art. 458; SEPS-2025-0148 Art. 3 | E | Toda operación exige socio activo con vínculo verificado | — |
| Aportes registrados como ahorro (pasivo) | Art. 309; COMYF Art. 458; SEPS-2025-0148 Art. 3 | E | Registra aportes en cuenta de ahorro; excluye capital social y certificados | Contador asigna código contable de pasivo |
| Sin publicidad al público; aviso de autorización y no seguro | Art. 317 | E | Imprime aviso obligatorio en comprobantes y estados de cuenta | Representante legal exhibe aviso en oficina |
| Descuento por rol ≤ 25 % con autorización escrita | LOEPS, Disp. Gen. Tercera | E (ley) | Exige documento de autorización y valida tope del 25 % | Socio autoriza; caja y empleador ejecutan |
| Mínimo de 10 socios | Art. 310.1.c; Art. 318.2.f; SEPS-2025-0148 Art. 60.f | E | Parámetro configurable (valor inicial `10` socios); alerta al representante legal y al órgano de control | SEPS declara causal de liquidación forzosa |

**Caja piloto:** Según sus manuales (10/08/2026), opera como «Caja de Ahorro Nina Pakari del Barrio El Tibio». Su clasificación institucional definitiva como caja de ahorro (`AHORRO`) se formaliza con la resolución SEPS o catastro (`PEN-51`).

### 4.2 Operaciones permitidas y límites (Art. 316)

**Resumen normativo — Norma de cajas (`JPRF-F-2025-0154`), Art. 316 (Operaciones):** establece un tope máximo de activos de `USD 400.000,00` y una lista cerrada de ocho operaciones permitidas: (1) depósitos a la vista de socios; (2) préstamos exclusivamente a socios hasta el `5 %` de activos por socio, sujetos a tasas máximas; (3) recibir financiamiento; (4) operar con una sola oficina; (5) activos fijos de hasta el `10 %` del activo total; (6) cuentas de ahorro únicas por socio por debajo del umbral RESU y hasta el `5 %` del total de depósitos; (7) cuentas de ahorro en entidades del SFN; y (8) depósitos a plazo fijo en entidades del SFN. Quedan prohibidas todas las operaciones no enumeradas.

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Lista cerrada de ocho operaciones | Art. 316, cierre | E | Catálogo operativo bloqueado; una cuenta CUC no habilita operaciones | — |
| Tope general de activos (USD 400.000,00) | Art. 316 | E | Calcula activo total en cada corte y alerta al superar el límite sin bloquear asientos reales | Órgano directivo adopta plan de adecuación |
| Crédito por socio ≤ 5 % de activos en conjunto | Art. 316 num. 2 | E | Valida saldo vigente + nuevo monto contra el último balance en solicitud y concesión | Órgano de crédito aprueba (sin excepción normativa) |
| Ahorro por socio ≤ 5 % del total de depósitos | Art. 316 num. 6 | E | Evalúa post-operación con régimen de arranque configurable (`DEC-72`) | Órgano directivo aprueba umbrales del régimen |
| Cuenta de ahorro única bajo umbral RESU | Art. 316 num. 6 | E | Impone cuenta única; aplica rechazos de `DEC-42` (§4.3) | — |
| Oficina única | Art. 316 num. 4 | E | Única oficina física permitida; sin corresponsales ni sucursales | — |
| Activos fijos ≤ 10 % del activo total | Art. 316 num. 5 | E | Valida activos fijos netos ÷ activo total del último balance al adquirir | Contador fija método y vida útil de depreciación |
| Inversiones en SFN: ahorro y DPF únicamente | Art. 316 nums. 7–8 | E | Restringe las inversiones institucionales únicamente a cuentas de ahorro y depósitos a plazo fijo | Órgano directivo aprueba colocación; contador registra |
| Prohibición de cta. cte., cheques, SCP, TBC y reportos | Cod. JPRM Tít. II Arts. 1, 94, 252, 257, 266; Art. 316 | E | Operaciones excluidas (`DEC-40`, `DEC-41`, `DEC-52`) | — |
| Financiamiento recibido | Art. 316.3; COMYF 458; LOEPS 107; SEPS-2025-0148 Art. 7 | E | Registra convenio, origen lícito y beneficiarios socios | Órgano directivo califica financiador; oficial aplica PLA |
| Sin seguro de depósitos ni Fondo de Liquidez | Art. 316.1; Art. 317; SEPS-2025-0148 Art. 65 | E | Entidad configurada sin cobertura de seguro de depósitos; aviso obligatorio impreso; cero aportes COSEDE | — |
| Reportes y estructuras a SEPS | Art. 316.2; LOEPS Arts. 12 y 147.1 | E | Estructuras parametrizables con período, archivo, acuse y corrección | Representante legal revisa, firma y remite |
| Categoría por activos (`categoria_activos`: grupos 1, 2 y 3) | SEPS-2025-0148 Art. 14; Disp. Trans. 1.ª y 3.ª (`DEC-73`) | E (bordes por `DEC-73`) | Clasifica en intervalos continuos cerrando el vacío literal entre USD 400.000,01 y USD 400.001 (G1 ≤ 100k; G2 > 100k y ≤ 400k; G3 > 400k), sin asignar segmento cooperativo | Consulta aclaratoria opcional a SEPS sobre centavos de borde (`PEN-60`) |
| Autorización y catastro SEPS (ampliación extraordinaria) | Norma cajas Disp. Gen. Primera; Art. 310.1; `JPRFM-2026-052-F` Disp. Trans. 4.ª y 5.ª | E | Valida estado jurídico autorizado sin fijar fecha calendario cerrada para el plazo adicional de 3 meses de la Transitoria Cuarta | SEPS emite disposiciones operativas hasta `27/11/2026` y evalúa hasta `30/01/2027` (`PEN-93`) |

### 4.3 Efectivo, formulario de licitud, RESU y ROS (`DEC-42`)

**Resumen normativo aplicable:**
- **`SEPS-2025-0174` Art. 42 num. 2:** exige diligenciar Formulario de Licitud de Fondos cuando el socio transaccione individual o acumuladamente al mes montos iguales o superiores a `USD 5.000,00` en efectivo.
- **`SEPS-2025-0174` Art. 58:** prohíbe aceptar o realizar pagos, liquidaciones o cumplimiento de obligaciones en efectivo cuyo valor individual o acumulado sea igual o superior a `USD 10.000,00`.
- **Ley de Lavado, Arts. 57, 58 y 59:** `ROS` dentro del **término de cinco días** desde que tiene conocimiento (prórroga de hasta tres días, Art. 57); `RESU` dentro de los primeros `15` días de cada mes por operaciones individuales o múltiples realizadas en el **plazo de un mes** iguales o superiores a `USD 10.000,00` (Art. 58); constancia de no existencia de operaciones (`NO RESU`) dentro del **término de 10 días** posteriores a la finalización de cada mes (Art. 59).

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Rechazo en cuenta al alcanzar umbral vigente del RESU (USD 10.000) | Art. 316.6; Ley Lavado Art. 58; `DEC-42` | E | Controla saldo resultante y créditos acumulados aplicando la regla inclusiva (`≥`) del umbral; rechaza y alerta | Oficial de cumplimiento analiza alerta |
| Rechazo de efectivo ≥ límite máximo vigente en efectivo (USD 10.000) | SEPS-2025-0174 Art. 58; `DEC-42` | E | Rechaza medio de pago en efectivo individual o acumulado; genera alerta de fraccionamiento | Oficial analiza; usuario autorizado usa medio alterno |
| Formulario de licitud ≥ umbral mensual vigente (USD 5.000) | SEPS-2025-0174 Art. 42.2; `DEC-26` | E | Acumulador mensual en efectivo; bloquea finalización sin formulario completo | Socio declara; empleado recepta; oficial revisa |
| `RESU` en primeros `15` días y constancia `NO RESU` en término de `10` días | Ley Lavado Arts. 58 y 59 | E | Genera borrador mensual (`15` días) o constancia de no operaciones (término de `10` días posteriores al fin de mes) | Oficial revisa, firma y envía |
| `ROS` en término de `5` días desde el conocimiento (prórroga `3` días) | Ley Lavado Art. 57; SEPS-2025-0174 Arts. 13 y 52 | E | Flujo completo diferido a V2 (`DEC-17`); en V1 el oficial documenta el análisis de alertas manualmente | Oficial decide procedencia del reporte (nunca autoenvío) |
| Reserva estricta de información ROS | SEPS-2025-0174 Art. 57 | E | Expediente compartimentado y acceso auditado | — |
| Prohibición de retención automática de fondos | `DEC-25` *(decisión de producto; el Art. 148 COMYF es una prohibición dirigida al Estado)* | Decisión de producto | Sin congelamiento ni retención automática de saldos | Solo con orden de autoridad competente, incluida la UAFE (Ley de Lavado Art. 17.3, `DEC-96`) |

### 4.4 Prevención de lavado de activos (PLA)

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Sujetos obligados bajo control SEPS | Ley Lavado Art. 27.2.c; Art. 316.3; JPRFM-2026-023-T | E | Módulo PLA habilitado obligatoriamente | — |
| Régimen PLA diferenciado por categoría por activos | `JPRF-T-2025-0158` Art. 2 (RO Supl. 70, 30/06/2025; vigente desde `29/07/2025` por Disp. Gen. Primera; la resolución rige desde su expedición); `SEPS-2025-0174` Art. 2 y Disp. Gen. 1.ª, 2.ª y 5.ª; `SEPS-IGT-INR-INGINT-2021-0038` | E | `JPRF-T-2025-0158` constituye el **marco común íntegro de los grupos 1 a 3** (no existe vacío legal) y `SEPS-2025-0174` añade especificidades para grupos 1 y 2. Apuntar el grupo 3 únicamente a `JPRF-T-2025-0158` en el catálogo de categorías por activos es una simplificación de referencia única; al haberse derogado `SEPS-IGT-2025-0113` por la `0119` (que no incluye cajas), para el grupo 3 se aplican los parámetros numéricos de la `0174` rotulados como **«aplicación por referencia»** y rige `0038` para calificación del oficial (`DEC-91`). | Consulta aclaratoria opcional a SEPS (`0174` Disp. Gen. Quinta, `PEN-60`) |
| SPARLAFD proporcional y clasificación A/B/C | `SEPS-2025-0174` Arts. 3, 15–17, 22, 38; `JPRF-T-2025-0158` Art. 30 (`DEC-93`, `DEC-94`) | E | Separa obligaciones automatizadas (clase A), hechos externos con constancia y recordatorio sin bloqueo (clase B: calificación 24 meses, revisión anual Manual 12 meses, verificación anual impedimentos, actas del Comité de 3 miembros) y gestiones externas no modeladas (clase C). Configuración propia de la caja reducida a 3 valores: periodicidad de actualización (1–12 meses, defecto 12), plazo máximo de cierre de caso de alerta (`0158` Art. 36 num. 11 a)) y presidencia del Comité. | Órganos de gobierno y directivo aprueban; sin bloqueos por horas de capacitación ni composición del Comité |
| Tres líneas de defensa, Oficial de Cumplimiento y ausencia definitiva | `JPRF-T-2025-0158` Arts. 16, 18 g)/m), 20 r), 21, 22, 24 penúltimo inc., 25 y 27; `SEPS-2025-0174` Arts. 5–7, 21.4, 22–35, 54 (`DEC-90`, `DEC-93`) | E | Segregación de roles (política de producto `DEC-89` propuesta), bandeja del oficial, constancia de calificación (`24` meses), verificación anual de impedimentos, y hechos con constancia ante ausencia definitiva: fecha de ausencia, dos avisos con fecha y archivo a SEPS y UAFE (`3` días término, `0158` Art. 27) y designación/registro de reemplazo (`30` días término, `0174` Art. 25 inc. 3). Sin suplente formal en V1 para grupos 1 y 2 (`DEC-90`; hueco documentado para grupo 3). | Órgano directivo designa oficial; SEPS califica |
| **Suplencia temporal del Oficial de Cumplimiento (grupos 1 y 2)** | `JPRF-T-2025-0158` **Arts. 18 g), 20 r), 21, 22, 24 penúltimo inc. y 25** (marco común grupos 1–3) + `SEPS-2025-0174` **Art. 24 num. 4 y Art. 25 inc. 3** *(especificidad grupos 1–2)* + `DEC-87` *(aceptada por norma)* | E (norma) | **Por norma:** ante ausencia temporal del oficial de cumplimiento, el representante legal asume sin condición ni aprobación previa hasta por un término máximo de `30` días hábiles (`DEC-92`: lunes a viernes descontando los feriados del calendario de la caja). El sistema registra inicio, fin y motivo con bitácora inalterable y cierre atómico del rol temporal. **Excepción deliberada a `DEC-78`:** el techo legal de `30` días se hace cumplir en la base porque es un tope legal máximo (`0174` Art. 25 inc. 3), no un valor discrecional de la caja (que sí puede fijar un límite más estricto `<= 30`). | La registra el propio representante legal; sin aviso interno obligatorio |
| Perfiles de riesgo y debida diligencia (3 niveles, 2 tipos) | `SEPS-2025-0174` Arts. 8–12, 40–50; `JPRF-T-2025-0158` Art. 36 num. 9 (`DEC-94`) | E | Exactamente **3 niveles de riesgo** (bajo, medio, alto) y **2 tipos de diligencia** (bajo → simplificada; medio y alto → reforzada; no existe «estándar»; simplificada prohibida ante sospecha); periodicidad de actualización acotada entre `1` y `12` meses; listas, PEP y beneficiario final. | Oficial resuelve coincidencias y aprueba clasificación |
| Separación: señal de alerta ≠ inusual ≠ ROS | Arts. 13 y 52 | E | Estados independientes con trazabilidad de decisión | Oficial califica y cierra |
| Prohibición de cuentas anónimas o cifradas sin titular | Art. 55 | E | Bloquea apertura sin identificación completa | — |

### 4.5 Gobierno, asambleas y dignatarios

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Órganos mínimos: gobierno, directivo, control y rep. legal | Norma cajas Art. 311; SEPS-2025-0148 Arts. 15–18 | E | Catálogo de órganos, cargos, períodos y delegaciones conforme al estatuto | Socios eligen según estatuto |
| Estatuto y normativa interna aprobados | Arts. 313–314 | E | Repositorio con aprobador, versión y fecha de aprobación SEPS | Órgano de gobierno/directivo y SEPS |
| Representante legal registrado en SEPS | Art. 312 | E | Alerta falta de registro vigente y exige declaración de no incompatibilidad | Órgano designa; SEPS registra |
| Asamblea ordinaria anual y aprobación con control previo | SEPS-2025-0148 Art. 20.a | E | Bloquea aprobación de balance/cuentas sin informe previo del órgano de control | Órgano de control informa; asamblea aprueba |
| Convocatoria (≥ 5 días), quórum, votación y acta | SEPS-2025-0148 Arts. 22–39 | E | Calendario, cálculo explicable de quórum y registro de acta | Presidente convoca; socios deliberan |
| Asamblea por representantes (> 200 socios) | Art. 40 | E | Habilita modalidad de representantes (20 a 30) al superar 200 socios | Órgano de gobierno |
| Registro de dignatarios en SEPS dentro de 5 días | Arts. 47–48, 53 | E | Alerta de plazo e historial de expediente | Presidente remite; SEPS registra |
| Requisitos por categoría de activos (`Arts. 49, 50, 52, 55`) | SEPS-2025-0148 (RO S 135) | E | Semilla de 30 requisitos contrastada con las tablas del RO | — |
| Controles internos propios de la caja | LOEPS Disp. Gen. 1.ª; Art. 306.a; `DEC-31` | E | Doble firma configurable y registro de excepciones | Órgano de control supervisa excepciones |
| Moratoria de constitución de cajas nuevas | Libro I Art. 363 | E | Sin flujo de constitución nueva; solo regularización extraordinaria | SEPS |

### 4.6 Liquidación

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Causales voluntaria (2/3 socios), forzosa o judicial | Norma cajas Art. 318; SEPS-2025-0148 Arts. 56–62 | E | Estados de ciclo de vida e indicadores objetivos sin declarar causal | Socios, SEPS o autoridad judicial |
| Nombramiento de liquidador por órgano de gobierno | Art. 319; SEPS-2025-0148 Art. 69 (se lee con el Art. 56, `DEC-97`) | E | Permisos aislados de liquidador y segregación | Órgano de gobierno nombra; SEPS califica |
| Plazo (hasta 2 años, prórroga 1 año) y orden de pagos | SEPS-2025-0148 Arts. 63–67 | E (con integración a comunales) | Calendario, prelación legal inalterable, doble aprobación, valores al Tesoro | Liquidador determina y ejecuta |
| Cierre de liquidación y liquidación de haberes de socio | Art. 68; norma cajas Art. 313.f | E | Procesos separados; haberes del socio según plazo estatutario (sin regla de 90 días COAC) | Órgano competente / liquidador |

### 4.7 Contabilidad, CUC, reservas y excedentes

> **LOEPS, Art. 13.- Normas contables.-** Las organizaciones sujetas a esta Ley se someterán en todo momento a las normas contables dictadas por la Superintendencia, independientemente de las disposiciones tributarias existentes.

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Plan de cuentas desde CUC compatible con Art. 316 | LOEPS Arts. 13 y 167.g; CUC (`DEC-45`, decisión de diseño; no obligatorio para cajas) | I | Carga referencia CUC por diseño; activa cuentas solo con aprobación formal | Contador y órgano directivo aprueban |
| Partida doble, cierre de período y reversos | CUC §V; COMYF Arts. 218–225 | I | Asientos atómicos trazables sin eliminación física | Contador aprueba asientos, cierres y estados |
| Aportes de socios como pasivo de ahorro | Art. 309 (`DEC-46`) | E | Excluye 2801→3103 y plantilla 3.1.03.05 | Contador fija código de pasivo |
| Reserva sobre excedentes | LOEPS Art. 50 *(aplica a cooperativas; referencia no vinculante para cajas, Art. 309 excluye capital social)*; `DEC-47` | I (referencia no vinculante) | Parámetro sin valor por defecto; calcula resultado y simula distribución | Asamblea aprueba con informe de órgano de control |
| Presentación y aprobación de estados financieros | Art. 312; SEPS-2025-0148 Art. 20.a | E | Exige secuencia: presentación rep. legal → informe control → aprobación | Representante, órgano de control y asamblea |
| Garantías y contingentes | Art. 316; CUC grupos 6 y 7 | E / I | Bloquea grupo 6 salvo 6404; garantías recibidas en cuentas de orden | Contador activa 6404 si aplica |
| Bloqueo de fondos de terceros y recaudaciones ajenas | Arts. 309 y 316; COMYF 458 (`DEC-51`, `DEC-53`) | E | Bloquea cuentas `2302–2304`, `2690`, `2990`, `299090` y `2903` | — |
| Régimen tributario de actos con socios vs. terceros | LOEPS Art. 139 | E (ley) | Separa contablemente ingresos de inversiones en otras entidades | Contador y asesor tributario (`SCRUM-122` (V2)) |

**Fuente oficial del plan de cuentas inicial (`DEC-45` — decisión de diseño):** La Resolución `SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194` de 28/06/2022 (vigente desde `01/01/2023`, **RO 4S 117 de `01/08/2022`**) exige el Catálogo Único de Cuentas (CUC) únicamente a cooperativas de ahorro y crédito, cajas centrales, CONAFIPS y asociaciones mutualistas; **no incluye a cajas comunales ni a cajas de ahorro**. SICAFIN adopta sus **88** cuentas base como **decisión de diseño** para estructurar reportes y control interno (`DEC-45`). Las reformas oficiales verificadas en `seps.gob.ec` (`SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` de 31/10/2023 sobre `1620`, `1699`/`169920` y `3201`; y `SEPS-IGT-2025-0100` de 04/07/2025 sobre `330405`/`330410` para mutualistas, `740640` para COAC/mutualistas y denominación de la JPRFM) no incorporan cuentas aplicables a cajas; donde [CUC-2023.md](../Leyes/CUC-2023.md) mezcla páginas anteriores y posteriores a la `0345` (`3201`, `1620`/`162010`, `169920`), prevalece la versión posterior a la `0345`. Ninguna fuente normativa fija qué cuentas usa una caja: la matriz de cuentas habilitadas (`PEN-47`) es una decisión de diseño que se revisa con una caja evaluadora.

### 4.8 Crédito y cartera

**Resumen normativo:** `COMYF` Arts. 204 y 207 establecen la obligación permanente de calificar activos, constituir provisiones y castigar obligaciones irrecuperables provisionadas al `100 %` con mora máxima de tres años. `Libro I, Cap. XXXVI, Sec. XIV, Art. 300` prohíbe cobrar comisiones o cargos por operaciones de crédito o penalidades por pagos anticipados.

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Crédito exclusivo a socios | Art. 316.2; COMYF 458 | E | Verifica socio activo con vínculo | Órgano de crédito aprueba |
| Calificación, provisiones y castigo obligatorio | COMYF Arts. 204–207 | L | Calcula días de mora, envejecimiento y expediente de castigo (100 % provisión, ≤ 3 años) | Órgano designado autoriza castigo |
| Criterios técnicos de calificación y provisiones | Libro I, Cap. XXXVI, Secs. IV–V (`DEC-48`) | I | Matriz de calificación versionada; sin aprobación del órgano directivo no constituye provisiones automáticas | Órgano directivo aprueba matriz |
| Refinanciación y reestructuración (V2) | Libro I Arts. 47–55; `DEC-17` | I | Diferido a V2; una sola vez, sin capitalizar intereses vencidos ni de mora | Órgano fijado en manual de crédito |
| Prohibición de multas por mora y cargos de crédito | Libro I Arts. 296 y 300; Cap. XXV Art. 11; CUC 1605 | I | Sin multas ni comisiones de crédito; precancelación sin costo | — |
| Imputación de pagos (intereses antes que capital) | Código Civil Art. 1611 (`DEC-27`) | E (supletorio) | Orden configurable por producto (defecto: mora → corriente → capital) | Órgano aprueba orden del producto |
| Diferimiento extraordinario (`JPRFM-2026-051-F`) | JPRFM-2026-051-F Arts. 1–7 (`DEC-71`) | E (SFPS) | V1 sin automatización; registro manual excepcional hasta 90 días | Caja decide oferta; socio acepta por escrito |
| Equidad de acceso y transparencia | JPRFM-2026-008-F Arts. 4 y 7 | E (SFPS) | Excluye género en evaluación; muestra TEA, plazo y condiciones | Caja incorpora criterio en manual |
| Reporte de datos crediticios | JPRFM-2026-033-F Art. 1 | E (SFPS) | Sin integración hasta definir canal y formato oficial (`PEN-50`) | Oficial o representante consulta a SEPS |
| Compensación de ahorros por mora | Código Civil y contrato | — | Solo mediante autorización contractual/estatutaria explícita registrada | Órgano competente autoriza |

### 4.9 Tasas de interés

**Resumen normativo:** `Libro I, Tít. I, Cap. XI, Art. 9` fija tasas activas efectivas máximas mensuales por segmento; el `Art. 37` liquida mora únicamente sobre capital vencido con recargos por tramos (1–15 días: `5 %`; 16–30 días: `7 %`; 31–60 días: `9 %`; más de 60 días: `10 %`); y el `COMYF` Art. 130 prohíbe expresamente el anatocismo.

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Tasa efectiva ≤ máxima del segmento al desembolsar | Art. 316.2; LOEPS 79; COMYF 130; Libro I Art. 9 (`DEC-64`) | E (sistema tasas SFN) | Tabla mensual de tasa máxima vigente por segmento; rechaza desembolso sobre el tope | Persona carga tabla BCE; órgano fija tasa producto |
| Interés de mora por tramos sobre capital vencido | Libro I, Tít. I, Cap. XI, Art. 37; COMYF Arts. 130, 160, 163 (`R-21`, `DEC-50`) | **I** | Parámetros de recargo de mora vigentes (`5 %`, `7 %`, `9 %`, `10 %`) sobre capital vencido por cuota | Órgano competente de la caja aprueba la tabla parametrizada |
| Prohibición de anatocismo | COMYF Art. 130; Código Civil Art. 2113 | E (ley) | Impide calcular interés sobre interés vencido o de mora | — |
| Tasas pasivas para socios | Libro I Art. 22; LOEPS 79 | E | Libre contratación parametrizada por producto de ahorro | Órgano competente aprueba tasa |
| Tasa de interés legal | Libro I Art. 8 | E | Referencia al segmento productivo corporativo referencial BCE | — |

**Referencia de tasas máximas vigentes (BCE, noviembre 2026):** Consumo `16,77 %`; microcrédito minorista `28,23 %`, acumulación simple `24,89 %`, acumulación ampliada `22,05 %` (y educativo `9,50 %`). El catálogo mensual de topes de tasa se actualiza **cada mes** con la publicación oficial del Banco Central del Ecuador (BCE), cerrando la vigencia de la versión anterior y registrando la nueva versión vigente; cada entidad configura su segmentación y tasas activas dentro de esos topes (`DEC-64`).

### 4.10 Servicios financieros y cargos

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Servicios básicos gratuitos (depósito, retiro, transferencia interna) | Libro I Art. 290.12; Cod. JPRM Art. 286 y Anexo 2 (`DEC-58`) | I | Catálogo de cargos vacío y bloqueado en V1 | — |
| Cargo futuro condicionado a autorización y aceptación | Libro I Art. 292 | I | Exige registro de autorización SEPS y aceptación expresa del socio | SEPS autoriza; socio acepta |
| Servicios electrónicos/interbancarios no permitidos | Art. 316; `DEC-39`, `DEC-40`; JPRFM-2026-036-M/048-T | E | Bloqueados (SPI, SCI, tarjetas, pagos móviles, remesas) | — |
| Prohibición de recaudación o giros a terceros | Art. 316; COMYF 473–477 (`DEC-53`) | E | Órdenes de pago/ingreso restringidas a operaciones propias | — |

### 4.11 Protección de datos personales (`LOPDP`)

**Aclaración de alcance:** las resoluciones `SEPS-…-0157`, `SEPS-…-0159` y `2022-002` no aplican a cajas comunales ni de ahorro; cualquier capacidad inspirada en ellas es opcional. Para las cajas, el **régimen cierto de incidentes de seguridad es la LOPDP Art. 43** (reformado por el Art. 14 de la Ley de Ciberseguridad) y Art. 46; en cambio, la obligatoriedad del **delegado de protección de datos personales** (Art. 48) es incierta para cajas pequeñas y queda a evaluación de cada entidad.

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Licitud, finalidad, minimización y confidencialidad | LOPDP Arts. 7–8, 10 | E (ley) | Registra base legal por tratamiento y campos mínimos | Responsable del tratamiento |
| Derechos del titular (acceso, rectificación, eliminación, oposición) | LOPDP Arts. 13–16 | E | Gestión de solicitudes con plazo parametrizado (`15` días iniciales) | Responsable resuelve dentro del plazo |
| Seguridad desde el diseño y control de acceso | LOPDP Arts. 37, 39–40 | E | La base de datos se cifra en reposo; comunicaciones cifradas en red local; permisos por rol y bitácora inalterable | Administrador asigna permisos |
| Notificación de vulneraciones de seguridad (3 términos parametrizados, 4 destinatarios) | LOPDP Arts. 43 (reformado por Art. 14 Ley de Ciberseguridad, `RO 5S 290` de 22/05/2026) y 46 | E | Registra incidente, fecha de conocimiento, notificaciones separadas y excepción de riesgo improbable (Art. 43): término de `5` días (Autoridad de Protección de Datos Personales, SEPS y CSIRT), término de `3` días (titular afectado desde el conocimiento del riesgo) y término de `2` días (encargado al responsable) | Responsable evalúa riesgo, notifica dentro de los términos vigentes y documenta justificaciones |
| Evaluación de impacto (`EIPD`), registro de actividades (`RAT`) y delegado | LOPDP **Art. 42** (EIPD), Art. 48 (delegado, aplicabilidad incierta para cajas) y Reglamento (`DE 904`, `RO Supl. 435`) | E / Incierto (delegado) | Evidencia auditable de tratamientos, accesos e incidentes para respaldar evaluaciones de impacto y registros de actividades | Órgano directivo evalúa si corresponde designar delegado y aprueba políticas |
| Conservación, bloqueo o eliminación (`RGLOPDP Art. 9`) | RGLOPDP Art. 9 (`DE 904`, `RO Supl. 435` de 13/11/2023) | E | Datos de ensayo anonimizados; las solicitudes de eliminación/bloqueo respetan los plazos legales de conservación documental (`DEC-69`: 10 años físico / 15 digital) antes de cualquier depuración operativa (`PLAN_DE_PILOTO.md`) | Representante legal y responsable resuelven conforme a la retención vigente |
| Sigilo bancario y de depósitos | LOEPS Art. 95 (vigente, sustituido); COMYF Arts. 352–355 | E (ley) | Consultas y exportaciones auditadas con trazabilidad de sesión | Responsable autoriza; autoridad competente requiere |

### 4.12 Conservación documental y prescripción

| Regla | Fuente | Tipo | Comportamiento del sistema | Decisión humana |
|---|---|---|---|---|
| Conservación unificada PLA y contable: 10 años físicos / 15 digitales | SEPS-2025-0174 Art. 53; CUC §V.8 (`DEC-69`) | E / I | Política de retención unificada; bloquea eliminación ante litigio o reclamo abierto | Oficial, contador y representante legal |
| Prescripción de acciones | Código Civil Arts. 2392–2424 | E (supletorio) | Alerta informativa de plazos sin eliminación automática | Evaluación jurídica externa de la caja |

### 4.13 Retención y transferencia de fondos (`DEC-25`, `DEC-96`)

Ley de Lavado Art. 17.3: la UAFE puede ordenar inmovilizar fondos solo por el monto de las transacciones sospechosas; la caja la ejecuta en 72 horas y la medida dura como máximo 8 días plazo, dentro de los cuales el juez la ratifica, modifica o revoca. Ratificada la medida e iniciada la instrucción fiscal, los fondos se trasladan en 5 días término a la cuenta única del BCE que administra el Ministerio de Economía y Finanzas (Art. 48.1).

SICAFIN no retiene fondos por decisión propia (`DEC-25`). `SCRUM-144` registra la orden de la autoridad con su número, autoridad y hora de recepción, aplica el bloqueo por el monto ordenado, registra la ratificación o modificación del juez y avisa los plazos (`PLAZO_EJECUCION_INMOVILIZACION_UAFE`, `PLAZO_VIGENCIA_INMOVILIZACION_UAFE` y `PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS`). La transferencia al BCE la hace la caja fuera del sistema; el sistema registra el egreso con el número de la orden y libera la retención.

---

## 5. Exclusiones normativas: qué no se traslada a las cajas

El principio de integración (§2.3) incorpora únicamente preceptos compatibles con la naturaleza jurídica y operativa de las cajas. Quedan expresamente excluidos:

| Régimen o regla excluida | Sujeto original | Fundamento de exclusión en cajas |
|---|---|---|
| Segmentación cooperativa y «segmento 5» | COAC (Libro I Cap. XXXVI Sec. I) | Las cajas se clasifican por categoría de activos (grupos 1, 2 y 3; `SEPS-2025-0148` Art. 14). |
| Capital social, certificados de aportación y distribución 20/30/40/5/5 | Cooperativas (LOEPS Arts. 49 y 54) | Las cajas carecen de capital social; todo aporte es ahorro (`Art. 309`). |
| Consejo de Administración, Consejo de Vigilancia, gerencia cooperativa y comité de riesgos | Cooperativas (LOEPS; Regl. Arts. 28–46) | La caja opera con sus órganos estatutarios propios (`Art. 311`: gobierno, directivo, control). |
| Liquidación de haberes en 90 días y límite del 5 % de capital | Cooperativas (Regl. Arts. 24–27) | Aplica el plazo estatutario propio (`Art. 313.f`). |
| Patrimonio técnico, solvencia, encaje y reservas de liquidez | COAC, cajas centrales, mutualistas | No exigibles a cajas en su marco regulatorio específico. |
| Cupos de vinculados COAC (10 %/20 %) | COAC (COMYF Arts. 447–453) | Rige el límite exclusivo del 5 % de activos por socio (`Art. 316.2`). |
| Seguro de depósitos COSEDE y Fondo de Liquidez | COSEDE (COMYF 319–343) | Exclusión expresa (`Art. 316.1`). |
| Cuenta básica, tarjetas y adquirencia | COAC y banca | Fuera de la lista cerrada del `Art. 316`. |
| Cuenta corriente, cheques, SCP, TBC y reportos | Entidades con cuenta BCE | Excluidos (`DEC-40`, `DEC-41`, `DEC-52`). |
| Operaciones del Art. 320 de la Codificación Libro I (hipotecarios, prendarios, exterior) | Cooperativas / SFPS con autorización | Restricción de lista cerrada del `Art. 316`. |
| Intervención administrativa | COAC (LOEPS Art. 80) | Exclusión legal expresa en el propio Art. 80. |
| Cajas centrales, federaciones, uniones y CONAFIPS | Otros entes SFPS | Solo aplicable si la caja celebra convenio específico. |
| Medios de pago complementarios y modalidad específica de balance social cooperativo (`LOEPS Art. 152.3`) | Sector no financiero / cooperativas | Los medios de pago complementarios no aplican a cajas. **Aclaración sobre balance social:** la Disposición General Segunda de la LOEPS exige el balance social a todas las organizaciones sujetas a la ley; únicamente el régimen específico del Art. 152.3 se restringe a cooperativas, por lo que no se excluye el deber general de balance social de las cajas. |
| Registro simplificado `SEPS-2017-028` y alivio 2025 (Cap. LXI) | Sector no financiero / plazo vencido | Ámbito distinto o vigencia expirada al `31/12/2025`. |
