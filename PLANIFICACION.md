# SICAFIN · Línea Base de Diseño, Gobernanza, Planificación y Especificaciones

**Entrega del `24/11/2026`.** SICAFIN es un sistema financiero-contable de escritorio para cajas de ahorro y cajas comunales del Ecuador pertenecientes al Sector Financiero Popular y Solidario (SEPS). Este paquete reúne la línea base de la Versión 1: reglas de gobernanza, decisiones arquitectónicas (ADR) y modelo de amenazas, inventario de licencias de terceros, marco regulatorio, diagramación UML 4+1, modelo físico SQLite con prueba de cifrado en `.NET 10`, Product Backlog y matriz de permisos, especificaciones de implementación por rol, configuración multi-agente y ciclo de producto.

**Filosofía del producto (`DEC-15`, `DEC-43`):** SICAFIN simplifica la operación diaria y no sustituye ningún cargo ni atribución orgánica de la caja. Registra, organiza, valida, controla, documenta, traza y reporta; las decisiones, criterios profesionales y responsabilidades legales corresponden exclusivamente a las personas (`Usuario → Acción → Registro → Evidencia → Reporte`). Todo control de rechazo ejecuta un parámetro versionado aprobado por una persona responsable con su fuente normativa.

**Método:** Ingeniería dirigida por diseño anticipado mediante modelado UML 2.5.1 en vistas 4+1 y diseño relacional estricto previo a la implementación multi-agente asistida por IA.

---

## Guía de navegación documental

| Dominio de consulta | Documento oficial |
|---|---|
| Reglas rectoras del proyecto y gramática técnica | [00_gobernanza/SICAFIN_SEGS.md](00_gobernanza/SICAFIN_SEGS.md) |
| Alcance, requisitos funcionales/no funcionales y métricas V1 | [00_gobernanza/PRD.md](00_gobernanza/PRD.md) |
| Registro de Decisiones de Arquitectura (`ADR-001`, `ADR-002`, `ADR-031` a `ADR-039`) y modelo de amenazas | [00_gobernanza/ADR.md](00_gobernanza/ADR.md) |
| Inventario de licencias de terceros y fuentes embebidas (`DEC-88`) | [00_gobernanza/LICENCIAS_TERCEROS.md](00_gobernanza/LICENCIAS_TERCEROS.md) |
| Registro oficial de decisiones de producto y cumplimiento (`DEC-01` a `DEC-98`) | [00_gobernanza/DECISIONES.md](00_gobernanza/DECISIONES.md) |
| Registro formal de riesgos y dependencias externas | [00_gobernanza/PENDIENTES.md](00_gobernanza/PENDIENTES.md) |
| Marco de cumplimiento y verificación normativa | [00_gobernanza/VERIFICACION_NORMATIVA.md](00_gobernanza/VERIFICACION_NORMATIVA.md) |
| Historial de entregas | [00_gobernanza/HISTORIAL.md](00_gobernanza/HISTORIAL.md) |
| Exportación del Product Backlog, matriz de permisos y lote Jira | [02_planificacion/SICAFIN_Product_Backlog.xlsx](02_planificacion/SICAFIN_Product_Backlog.xlsx) · [CAMBIOS_PARA_JIRA.md](02_planificacion/CAMBIOS_PARA_JIRA.md) |
| Diagramas UML 4+1, núcleo financiero y diseño de sistema | [01_diagramas/NUCLEO_FINANCIERO.md](01_diagramas/NUCLEO_FINANCIERO.md) · [01_diagramas/DISENO_DE_SISTEMA.md](01_diagramas/DISENO_DE_SISTEMA.md) |
| Especificación técnica general y unidades de implementación | [07_especificaciones_ia/LEEME.md](07_especificaciones_ia/LEEME.md) · [00_ESPECIFICACION_GENERAL.md](07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md) |
| Configuración multi-agente (Claude Code, Antigravity, Copilot) | [08_agentes/LEEME.md](08_agentes/LEEME.md) |
| Visión, hoja de ruta, piloto, métricas y lanzamiento | [10_producto/LEEME.md](10_producto/LEEME.md) |

---

## Equipo y metodología

| Integrante | Roles y responsabilidades |
|---|---|
| **Pablo Criollo** | Product Owner, Scrum Master, Software Architect y Backend Developer |
| **Denis Ruiz** | Frontend Developer y QA Engineer |

Scrum con sprints de dos semanas (`DEC-09`). El Product Backlog operativo reside en Jira (`proyecto SCRUM`) como fuente única oficial (`DEC-04`), con `02_planificacion/SICAFIN_Product_Backlog.xlsx` como exportación. La replanificación se refleja en el [lote pendiente](02_planificacion/CAMBIOS_PARA_JIRA.md) antes de actualizar Jira y su exportación. La verificación aplica revisión cruzada humana (Pablo Criollo revisa la UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo), principio EGM en agentes (`Productor ≠ Revisor`) y aprobación final exclusiva de Pablo Criollo como Product Owner.

---

## Contenido de las carpetas

| Carpeta | Contenido | Estado |
|---|---|---|
| `00_gobernanza` | `SICAFIN_SEGS.md`, `PRD.md`, `ADR.md`, `DECISIONES.md`, `VERIFICACION_NORMATIVA.md`, `PENDIENTES.md` e `HISTORIAL.md` | **Lista** |
| `01_diagramas` | [Diseño objetivo del núcleo financiero](01_diagramas/NUCLEO_FINANCIERO.md), [Diseño de sistema](01_diagramas/DISENO_DE_SISTEMA.md) y vistas 4+1 en Draw.io (`15` archivos, `251` páginas): requisitos/dominio, arquitectura, comportamiento, persistencia y mapeo 4+1 | **Lista** |
| `02_planificacion` | Exportación `SICAFIN_Product_Backlog.xlsx`, `SICAFIN_Matriz_de_Permisos.xlsx` y registro de cambios para Jira `CAMBIOS_PARA_JIRA.md` | **Sincronizado con Jira (25/11/2026)** |
| `03_datos` | Trasladado al repositorio de código `SICAFIN` (mismas rutas, [03_datos/modelo-fisico-sqlite/LEEME.md](03_datos/modelo-fisico-sqlite/LEEME.md)): diccionario de datos y modelo físico SQLite (`181` tablas `STRICT`, `27` vistas, `943` disparadores, `357` índices explícitos, `387` FK, `1107` filas semilla) | **Lista** |
| `07_especificaciones_ia` | Especificación general, plan de sprints y `117` unidades (`100` V1 en Jira, incluidas `SCRUM-154`/`U-00`, `SCRUM-155`/`U-01` y `SCRUM-156`/`U-02`; `17` V2) | **100 V1 `APPROVED`**; **17 V2 en `DRAFT`** (`DEC-17`) |
| `08_agentes` | Reglas y perfiles de ejecución unificados para Claude Code, Antigravity y GitHub Copilot bajo principio EGM y control en CI/WSL2 | **Lista** |
| `10_producto` | Visión, hoja de ruta, plan de piloto, métricas, validación con usuarios, ciclo de producto y lanzamiento | **Lista** |
| `Leyes` | Copias locales de trabajo de cuerpos normativos de referencia en Ecuador (incluidas `JPRF-T-2025-0158`, `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100`) | **Referencia** |

---

## Estado operativo: ruta hacia el Sprint 1

La construcción V1 contempla `100` unidades (`100` elementos en Jira: `84` historias y `16` tareas = **`402` puntos**), planificadas en **15 sprints de dos semanas** (`14` de construcción + Sprint `15` piloto `SCRUM-88`), seguidos de **~8 semanas de operación en paralelo asistido** para validar dos cierres mensuales (horizonte orientativo **~38 semanas** hasta producción).

En el Sprint 2, `SCRUM-82` seguida de `U-02` (`SCRUM-156`) llevan el esquema definitivo y su generador al repositorio bajo excepción controlada y se cierran antes de abrir `SCRUM-37` y `SCRUM-83`. La validación legal y contable opera con IA bajo los cuatro controles de `DEC-36` y la interfaz `SICAFIN.Escritorio` implementa directamente contra el contrato gRPC usando FluentAvalonia (`ADR-002`, `DEC-78`).

### Paso inmediato de arranque técnico

- **Inicializar el repositorio de código:** Configurar la solución `.NET 10 LTS / C# 14` (`AnalysisLevel=10.0`, rama principal protegida con **solo Pull Request**, `.github/CODEOWNERS` asignando `03_datos/**` a `@PabloC2A`, aprobación obligatoria del propietario y trabajo `proteccion-datos` en CI) siguiendo [07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md](07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md), la convención idiomática de código `DEC-06` y los flujos multi-agente definidos en `08_agentes/` (Claude Code, Antigravity y GitHub Copilot).

En paralelo al arranque del Sprint 1, el Product Owner y cada caja evaluadora validan su tipificación registral (`PEN-51`), la lista de revisión (`DEC-36`, plazos UAFE/SEPS, plan de cuentas del catálogo oficial SEPS y la pregunta «¿Cuántas personas operan la caja y qué combinaciones de funciones son habituales?») y los parámetros iniciales de instalación.

---

## Arquitectura, topología y seguridad ([ADR.md](00_gobernanza/ADR.md))

- **Clean Architecture (`ADR-034`, `ADR-035`, `ADR-036`):** el dominio contiene las reglas de negocio y no depende de nada; la aplicación define sus puertos y la infraestructura los implementa con SQL directo y Dapper. La base garantiza la integridad con disparadores y el dominio decide. El tiempo de negocio es la fecha operativa de la caja.
- **Topología cliente-servidor LAN (`ADR-001`):** El servidor dedicado (`sicafin-srv`, IP fija en LAN cableada, sin navegación a internet, conectado a UPS junto al switch) aloja `SICAFIN.Servicio`, único proceso autorizado para abrir `caja.db`. La arquitectura descarta compartir archivos SQLite vía SMB y operar por escritorio remoto.
- **Persistencia y concurrencia (`ADR-001`, `ADR-033`, `ADR-035`, `ADR-036`):** `.NET 10 LTS` / `C# 14` con `AnalysisLevel=10.0` fijo; aritmética monetaria `decimal` con redondeo `MidpointRounding.AwayFromZero` antes de persistir centavos en `long`. SQLite en modo `WAL`, transacciones `BEGIN IMMEDIATE`, `Pooling=False` y propagación de identidad vía `AsyncLocal` en `ctx_sesion()`.
- **Custodia de claves y respaldos (`ADR-002`, `ADR-031`, `SCRUM-139`):** Base cifrada con **SQLite3 Multiple Ciphers** (`SQLite3MC.PCLRaw.bundle 2.7.1`, piso mínimo obligatorio `>= 2.7.1`, licencia MIT, perfil compatible `cipher=sqlcipher&legacy=4`) sobre `Microsoft.Data.Sqlite.Core 10.0.15` (viabilidad probada sobre `.NET 10`, `ADR-031`), con acceso a datos mediante `Dapper` (`ADR-035`). Clave protegida en servidor mediante **Windows DPAPI** (`CurrentUser` bajo cuenta dedicada del servicio) y clave de recuperación partida en dos custodios con rotación `PRAGMA rekey` en modo `WAL`. Respaldos cifrados exclusivamente a equipo externo de la LAN y medio físico externo (excluida la nube en V1) mediante **`SqliteConnection.BackupDatabase`** hacia destino cifrado (sin archivos temporales en texto plano y con verificación de cabecera no-plaintext).
- **Transporte, sesión, cliente y licencias (`ADR-002`, `ADR-032`, `ADR-033`, `ADR-037`, `DEC-88`, [LICENCIAS_TERCEROS.md](00_gobernanza/LICENCIAS_TERCEROS.md)):** `SICAFIN.Escritorio` (`Avalonia 12.2.0` MIT + `FluentAvaloniaUI 3.1.0` MIT + `CommunityToolkit.Mvvm 8.4.2` MIT, sin herramientas comerciales de Avalonia Accelerate/Pro y desacoplado de `Dominio` y `ClosedXML`) invoca al servidor exclusivamente vía **gRPC sobre TLS** en el puerto `5443` con CA interna privada (*pinning* de certificado). Autenticación `Argon2id` (`Konscious.Security.Cryptography.Argon2`, PHC `$argon2id$`) y token opaco `sicafin-sesion` con secreto de 256 bits guardado solo por huella SHA-256. Reportes PDF (`QuestPDF` Community 3.0 con disparadores de revisión en `ADR-033` y fuentes redistribuibles `Inter`/`Noto Sans` bajo `SIL OFL 1.1`) y Excel (`ClosedXML` MIT, prohibida toda referencia directa a `SixLabors.*`) generados en `SICAFIN.Infraestructura.Reportes` en el servidor.

---

## Cifras del paquete

| Ámbito | Cifras oficiales vigentes |
|---|---|
| **Modelo físico SQLite (`03_datos/`)** | `181` tablas `STRICT` (`24` `WITHOUT ROWID`), `27` vistas, `943` disparadores (`36` `__actor_sesion_*` sobre `27` columnas de actor), `357` índices explícitos (`354` de consulta + `3` únicos parciales vigentes en `cmp_producto_financiero.codigo`, `reg_norma.numero` y `con_plan_cuenta.codigo`), `387` claves foráneas, `553` eventos iniciales de bitácora y `1107` filas semilla. |
| **Product Backlog y Jira (`02_planificacion/`)** | **V1:** `100` elementos en Jira (`84` historias + `16` tareas = **`402` puntos**). **V2:** `17` elementos (`52` puntos) en `DRAFT`. **Total Jira:** `117` elementos / `454` puntos (`133` incidencias totales con `16` épicas); **Total especificaciones:** `117` unidades. |
| **Planificación y horizonte (`DEC-82`)** | `15` sprints de dos semanas (`14` construcción + Sprint `15` piloto `SCRUM-88`) + ~8 semanas de paralelo asistido para `2` cierres mensuales = horizonte total orientativo **~38 semanas**; holgura en los sprints 10, 11, 13 y 14 (25, 26, 26 y 15 puntos) y paralelo temprano sin efecto oficial de ahorro y caja desde el Hito 1 (`DEC-35`). |
| **Modelado de diseño (`01_diagramas/`)** | `101` casos de uso, `106` diagramas de secuencia, `25` máquinas de estado, `5` flujos de actividad, `9` componentes/puertos e interfaces, organizados en `15` archivos `.drawio` (`251` páginas totales). |

---

## Parámetros operativos iniciales

Conforme a `DEC-78`, los siguientes valores residen en configuración de instalación o parámetros versionados y el responsable institucional los ajusta sin alterar el código fuente:
- **Despliegue de oficina (`DP-04`):** 2 estaciones de caja, 1 de contabilidad, 1 de gerencia/crédito y equipo principal dedicado (`sicafin-srv`), con impresora A4 por caja, impresora de red y UPS.
- **Horarios operativos:** Cierre de turnos a las `17h00` y ejecución de procesos programados a las `17h05`.
- **Inactividad de cuentas (`MESES_INACTIVIDAD_CUENTA`):** `12` meses sin movimiento (ajustable al estatuto).
- **Custodia y control:** Procedimiento de custodios de claves (`ADR-031`), cuentas administrativas del servidor, prueba de restauración y registro mensual del hash raíz de bitácora en acta del **órgano de control**.

---

## Riesgos y dependencias externas

El registro [00_gobernanza/PENDIENTES.md](00_gobernanza/PENDIENTES.md) (**Registro Formal de Riesgos y Dependencias Externas**) centraliza las dependencias externas, las validaciones regulatorias (`DEC-36`) y las calibraciones de la caja piloto.
