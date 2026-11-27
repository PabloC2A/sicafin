# AGENTS.md · Constitución Técnica y Operativa de SICAFIN

Este documento es la **fuente única de verdad agnóstica** para todo agente de inteligencia artificial y desarrollador que opere sobre el repositorio **SICAFIN** (compatible con **Claude Code**, **Antigravity** y **GitHub Copilot**). Toda regla específica de plataforma hereda y aplica sin excepción las directrices aquí definidas.

---

## 1. Filosofía de producto y principio normativo

### 1.1 Filosofía: «el sistema facilita, la persona decide» (`DEC-43`)
SICAFIN organiza, valida, controla, documenta, traza y reporta los procesos administrativos, financieros, contables y operativos de cajas de ahorro y cajas comunales del Ecuador. Las decisiones, responsabilidades y criterios profesionales pertenecen exclusivamente a las personas.

- **Cadena obligatoria de responsabilidad:** `Usuario → Acción → Registro → Evidencia → Reporte`.
- Ningún servicio, handler ni agente de IA decide, aprueba, interpreta normas jurídicas, retiene fondos ni asume responsabilidades legales por cuenta propia.
- Toda operación crítica (`aprobar`, `cerrar`, `castigar`, `autorizarExcepcion`) recibe la identidad de la persona que resuelve desde la sesión autenticada y aplica parámetros normativos configurados con su fuente oficial.
- Las cajas operan en una sola oficina y poseen **órgano de control** (no se trasladan estructuras o cargos ajenos como jefe de agencia o similares).

### 1.2 Integración normativa (`DEC-44`)
Toda regla regulatoria sigue un orden estricto de prelación:
1. **Norma específica de cajas:** Codificación JPRF Libro I, Sección XVI, Arts. 304–319 (incluido Art. 316 sustituido por JPRF-F-2025-0154), SEPS-2025-0148 y SEPS-2025-0174.
2. **Normas generales del Sector Financiero Popular y Solidario (SFPS):** LOEPS, COMYF y resoluciones JPRF/SEPS aplicables según naturaleza de la caja.
3. **Código Civil:** únicamente como norma supletoria general, sin salir del sector financiero.

Toda regla incorporada por integración se parametriza en `reg_parametro_normativo` con su fuente y motivo, aprobada por el órgano competente de la caja. Los parámetros se leen vía `IParametrosVigentes` según la fecha operativa vigente y nunca se escriben como constantes literales en C#.

---

## 2. Topología cliente-servidor LAN y pila tecnológica

| Componente | Especificación obligatoria | Restricciones e invariantes |
|---|---|---|
| Plataforma y compilador | `.NET 10 LTS` · `C# 14` | `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true`, `Nullable=enable`, `ImplicitUsings=enable` |
| Servidor backend (`SICAFIN.Servicio`) | Host gRPC en equipo principal LAN (`sicafin-srv`, Windows) | Único proceso autorizado para abrir `caja.db`; sin conexión directa a SEPS, UAFE o SRI |
| Transporte LAN | `gRPC` sobre `TLS` en puerto `5443` (`ADR-032`) | Configurado en `ServidorGrpc.cs` (Kestrel HTTP/2 + TLS); el escritorio se conecta por cable LAN |
| Cliente de escritorio (`SICAFIN.Escritorio`) | `Avalonia` + `FluentAvaloniaUI` + `CommunityToolkit.Mvvm` + `Grpc.Net.Client` | MVVM con `CommunityToolkit.Mvvm` (`ADR-037`); solo conoce `SICAFIN.Contratos` y recibe PDFs/reportes desde el servidor |
| Base de datos | `SQLite` cifrado con `SQLite3 Multiple Ciphers` (`Microsoft.Data.Sqlite.Core 10.0.15` + `SQLite3MC.PCLRaw.bundle 2.7.1`, MIT, compatible SQLCipher v4) | Esquema en `database/sqlite/`, generado desde el diccionario (`ADR-038`); sin EF Core, sin migraciones ni `EnsureCreated` |
| Persistencia | `Dapper` sobre `Microsoft.Data.Sqlite.Core` + `ConsultaSql` (`ADR-035`) | Un repositorio por raíz de agregado con su SQL en `Repositorios/`; SQL parametrizado en vistas `v_*`; cada SQL se prepara contra el esquema en pruebas |
| Arquitectura | Clean Architecture (`ADR-034`) | Dominio sin dependencias; puertos en `SICAFIN.Aplicacion/Puertos/`; la base garantiza integridad (disparadores de clase I y II) y el dominio decide (reglas de clase III) |
| Seguridad de claves | `Konscious.Security.Cryptography.Argon2` | Formato PHC `$argon2id$`; permitido exclusivamente en `SICAFIN.Infraestructura.Datos` |
| Reportes y documentos | `QuestPDF` y `ClosedXML` | Permitidos exclusivamente en `SICAFIN.Infraestructura.Reportes` (generación en servidor) |
| Pruebas automatizadas | `xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | Etiquetado obligatorio `[Trait("Historia", "...")]` y `[Trait("Criterio", "...")]` |

### 2.1 Desacoplamiento estricto del escritorio (`DEC-78`)
- `SICAFIN.Escritorio` **no referencia** `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos` ni `SICAFIN.Dominio`. Toda comunicación ocurre mediante contratos `.proto` de `SICAFIN.Contratos`.
- `SICAFIN.Dominio` mantiene **cero dependencias externas** (sin SQLite, sin Dapper, sin gRPC, sin Avalonia) y contiene las reglas de negocio (`ADR-034`).
- Las pantallas de `SICAFIN.Escritorio` se implementan directamente contra el contrato gRPC usando los controles y el tema estándar de FluentAvalonia, **sin bloqueo por maquetas visuales** (`DEC-78`).
- Los archivos PDF y Excel se generan en el servidor mediante `SICAFIN.Infraestructura.Reportes` y se transfieren al cliente de escritorio para vista previa, descarga o impresión local.

---

## 3. Reglas invariantes de base de datos, concurrencia y seguridad

### 3.1 Modelo físico SQLite (`database/sqlite/`)
El modelo físico constituye un contrato inmutable desde la capa de código:
- **181 tablas `STRICT`** (incluidas 24 `WITHOUT ROWID`), **27 vistas**, **954 disparadores**, **358 índices explícitos** (incluidos `3` únicos parciales vigentes en `cmp_producto_financiero.codigo`, `reg_norma.numero` y `con_plan_cuenta.codigo`, más `1` único contextual con `COALESCE` en `con_matriz_contable`), **553 eventos iniciales de bitácora** y **1107 filas semilla**.
- Toda conexión emitida por la fábrica única (`SCRUM-80`) ejecuta `00_pragmas.sql`: `PRAGMA foreign_keys = ON`, `PRAGMA journal_mode = WAL`, `PRAGMA synchronous = FULL`, `PRAGMA busy_timeout = 5000`, `PRAGMA temp_store = MEMORY`, `PRAGMA cache_size = -16000` y `PRAGMA recursive_triggers = OFF`.
- Toda conexión registra las funciones nativas `sha256()` y `ctx_sesion()`.
- **Control de sesiones y conexiones:** configurar `Pooling=False` en la cadena de conexión SQLite y propagar la sesión activa en `ctx_sesion()` mediante `AsyncLocal`, evitando contaminación cruzada de contexto entre hilos o peticiones concurrentes.
- **Transacciones de escritura:** toda mutación se ejecuta dentro de `BEGIN IMMEDIATE … COMMIT` gestionado por `IUnidadDeTrabajo`. Cualquier rechazo de un disparador o restricción SQLite se captura y traduce en `ITraductorErrores` a un `Error.Funcional` con código estable; nunca se duplican validaciones destructivas ni se desactivan disparadores.

### 3.2 Custodia de clave SQLite3 Multiple Ciphers (`ADR-031`), sesión gRPC (`ADR-032`) y respaldos
- **Custodia SQLite3 Multiple Ciphers (`ADR-031`):** la clave de cifrado de `caja.db` se custodia en el servidor mediante **DPAPI (`CurrentUser`)** bajo una cuenta de servicio dedicada sin privilegios interactivos. El procedimiento de contingencia contempla una **clave de recuperación partida en dos custodios** y rotación operativa mediante `PRAGMA rekey`. Queda prohibido almacenar claves, certificados o secretos en código fuente o control de versiones.
- **Sesión gRPC y TLS (`ADR-032`):** la autenticación emite un **token opaco de sesión** (`sicafin-sesion`) en el inicio de sesión (`SCRUM-31`), validado en cada llamada gRPC mediante interceptor/validador (`ValidadorSesion`) con **expiración deslizante de 30 minutos configurable** (`Seguridad:MinutosInactividad`) y **revocación inmediata** al cerrar sesión o dar de baja al usuario. El canal TLS opera sobre una **CA interna privada con pinning de certificado** en las estaciones.
- **Respaldos verificados:** los respaldos locales y hacia equipo externo LAN o medio físico externo utilizan `SqliteConnection.BackupDatabase` hacia destino cifrado (`cipher=sqlcipher&legacy=4`, sin texto plano; se descarta `VACUUM INTO` con `auto_vacuum=INCREMENTAL`), seguidos de verificación de huella SHA-256 y comprobación explícita de cabecera no-plaintext. **El respaldo en la nube está excluido en V1** (`SCRUM-139` y servidor LAN sin acceso a internet).

---

## 4. Estándares de dominio, dinero, identidad y errores

1. **Precisión monetaria y tasas:** todo valor monetario se almacena y transporta como `long` en **centavos**, y toda tasa como `long` en **millonésimas**. Todo cálculo previo con fracciones aplica `MidpointRounding.AwayFromZero` antes de truncar o convertir a centavos `long`. Queda prohibido usar `float` o `double`, así como persistir `decimal` directo en SQLite.
2. **Identificadores y fechas:** toda clave primaria nueva utiliza `Guid.CreateVersion7()` serializado en texto minúsculo. Las fechas de negocio usan `DateOnly` (`AAAA-MM-DD`) y las marcas temporales `DateTimeOffset` en UTC (`Z`).
3. **Inmutabilidad financiera:** prohibido ejecutar `DELETE` físico sobre registros financieros o contables; toda corrección se realiza mediante reversos y contra-asientos espejo auditados.
4. **Cero excepciones para flujo de negocio:** los servicios de aplicación retornan `Resultado<T>` con `Error.Funcional(codigo, mensaje)` o `Error.Tecnico(codigo, mensaje)`. La idempotencia de comandos utiliza el identificador UUIDv7 del comando verificado en `IUnidadDeTrabajo.YaProcesado`.
5. **Idioma, Lenguaje Ubicuo y redacción técnica (`DEC-05`, `DEC-06`, `00_gobernanza/SICAFIN_SEGS.md` §29):**
   - **Código fuente y datos (`DEC-06`):** todo identificador en C#, `.proto`, rutas, tablas y columnas SQLite usa nombres claros en español siguiendo el Lenguaje Ubicuo (`socio`, `organo de control`, `devengamiento`) sin tildes ni `ñ` (por ejemplo: `Anio`, `Contrasenia`, `Senal`, `Calificacion`).
   - **Interfaz y documentación:** textos visibles, mensajes funcionales, comprobantes, PRD y especificaciones usan español ecuatoriano completo en voz activa (`Sujeto + Verbo fuerte + Complemento`), tiempo presente para comportamiento vigente, semántica unívoca y cero muletillas de borrador o incertidumbre (futuro en planes/roadmap y pasado solo en hechos históricos).
   - **Criterios permanentes de edición documental (`SICAFIN_SEGS.md` §26):** corregir en el lugar (prohibido dejar marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0»); fusionar equivalentes eliminando duplicados; eliminar lo cerrado integrando su resultado donde corresponde (`DECISIONES.md`, ficha o BD); y dejar la trazabilidad histórica solo en control de versiones y en una línea por entrega en `00_gobernanza/HISTORIAL.md` (`CAMBIOS.md`).

---

## 5. Alcance, propiedad de archivos y flujo de unidades

- **Alcance vigente V1 (`DEC-16`):** **100 elementos en Jira** (84 historias + 16 tareas = **402 pts**, incluidas `SCRUM-154`/`U-00` de 8 pts y `SCRUM-155`/`U-01` de 13 pts) en estado `APPROVED` planificadas en **15 sprints** (14 de construcción + Sprint 15 piloto `SCRUM-88` + ~8 semanas de paralelo asistido). Las **17 unidades de V2 (52 pts)** permanecen en `DRAFT` (`DEC-17`) y no se implementan.
- **Fuente oficial del Product Backlog (`DEC-04`):** Jira (`proyecto SCRUM`) constituye la fuente única viva del backlog y planificación; `02_planificacion/SICAFIN_Product_Backlog.xlsx` conserva la matriz de trazabilidad exportada desde Jira; los cambios pendientes se registran en `02_planificacion/CAMBIOS_PARA_JIRA.md` y `00_gobernanza/ADR.md` consolida las decisiones arquitectónicas.
- **Propiedad de archivos compartidos (`DEC-81`):** la primera unidad del plan (`07_especificaciones_ia/01_PLAN.md`) que declara un archivo compartido lo **crea**; las unidades subsiguientes únicamente lo **extienden** agregando sus propios elementos sin modificar ni suprimir lo existente. Si extender exige alterar una firma previa, el agente detiene el trabajo y reporta ambigüedad.

---

## 6. Límites estrictos de operación

### Siempre
- Leer la especificación general (`07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md`) y la ficha de la unidad `APPROVED` antes de codificar.
- Respetar la propiedad de archivos (`crea`/`extiende`) y el alcance estricto del rol asignado.
- Envolver toda escritura en `BEGIN IMMEDIATE … COMMIT` y traducir los rechazos SQLite a `Error.Funcional`.
- Compilar con `dotnet build SICAFIN.slnx -warnaserror` y ejecutar pruebas etiquetadas con `[Trait("Historia", ...)]` y `[Trait("Criterio", ...)]`.

### Preguntar antes
- Modificar un archivo fuera de la lista permitida de la unidad.
- Introducir o actualizar un paquete NuGet no autorizado en la pila técnica.
- Alterar una firma pública definida en diagramas de clases o contratos `.proto` existentes.
- Resolver una discrepancia entre ficha de unidad, diagrama o modelo físico SQLite.

### Nunca
- Editar carpetas protegidas (`database`, `docs/LICENCIAS_TERCEROS.md`, `00_gobernanza`, `01_diagramas`, `02_planificacion`, `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto`, `Leyes`) ni implementar unidades `DRAFT` de V2. El control efectivo sobre `database/**` (ante ausencia de sandbox en Windows nativo) opera mediante **protección de rama principal (solo PR) + `.github/CODEOWNERS` (`database/**` → `@PabloC2A`) + aprobación obligatoria del propietario + trabajo `proteccion-datos` en CI** (o WSL2). Las excepciones controladas sobre `database/sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras. Cada PR exige pruebas antes y después, revisión independiente, aprobación del propietario y el control `proteccion-datos`. Usar `excepcion-scrum-82` o `excepcion-u-02` para sus PR respectivos. Para retirar después un disparador de clase III, la ficha propietaria debe declarar el cambio de esquema y aplicar los mismos controles con trazabilidad de su unidad.
- Abrir `caja.db` fuera de `SICAFIN.Servicio` o sobre carpetas SMB compartidas.
- Incluir claves de cifrado SQLite3 Multiple Ciphers, certificados `.pfx`/`.key`/`.pem`/`.p12` o archivos `.env` en el repositorio.
- Desactivar disparadores o pruebas que fallen, ni programar aprobaciones automáticas o conexiones externas a SEPS, UAFE o SRI.

---

## 7. Gobernanza multi-agente EGM (Calidad, Modelos y Anti-bucle)

1. **Productor ≠ Revisor y validación humana cruzada:** ningún agente puede validar o aprobar su propia implementación. En la verificación humana rige revisión cruzada (**Pablo Criollo revisa la UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo**) y aprobación final exclusiva de Pablo Criollo como Product Owner. Toda unidad requiere:
   - Pruebas de aceptación redactadas por `qa` desde los criterios de la unidad.
   - Auditoría independiente de solo lectura estricta ejecutada por `revisor-critico` (`Edit`, `Write` y `Bash` deshabilitados; veredicto `APROBADO` o `CAMBIOS_REQUERIDOS`).
   - Validación normativa y contable IA bajo los cuatro controles de `DEC-36` (fuente primaria con número de RO y artículo, verificación cruzada independiente, reglas parametrizadas en BD y revisión periódica), sin abogado ni contador externo.
2. **Asignación económica de modelos:**
   - **Económico (`haiku` / ligero):** búsquedas acotadas, consultas de catálogo o lecturas mecánicas.
   - **Intermedio (`sonnet` / estándar):** implementación diaria (`backend`, `frontend`, `qa`, `producto`, `normativo`).
   - **Potente (`opus` / avanzado):** reservado a `revisor-critico`, `arquitecto` o escalamiento por bloqueo técnico.
3. **Circuito anti-bucle (`MAX_RETRIES = 2`):** ante dos fallos consecutivos en compilación, pruebas o validación de base de datos sobre el mismo punto, el agente detiene los reintentos, documenta el error exacto, los archivos analizados y la causa raíz, y escala al `arquitecto`, al `revisor-critico` o al responsable humano.
