# Instrucciones Globales de SICAFIN para GitHub Copilot

Este repositorio implementa **SICAFIN** (Sistema de Información y Core Financiero para Cajas de Ahorro y Cajas Comunales del Ecuador bajo control de la SEPS). La constitución técnica completa reside en `AGENTS.md` en la raíz del repositorio de construcción; estas instrucciones resumen los invariantes obligatorios para toda sugerencia o tarea ejecutada con GitHub Copilot.

---

## 1. Filosofía e integración normativa
- **El sistema facilita, la persona decide (`DEC-43`):** toda operación sigue la cadena `Usuario → Acción → Registro → Evidencia → Reporte`. Nunca generar lógica que apruebe créditos, interprete normas jurídicas o retenga fondos de manera autónoma.
- **Integración normativa (`DEC-44`):** prelación (1) Codificación JPRF Libro I Sec. XVI / SEPS-2025-0148 / SEPS-2025-0174, (2) normas generales SFPS (LOEPS/COMYF), (3) Código Civil solo supletorio. Los parámetros normativos se leen vía `IParametrosVigentes` (`reg_parametro_normativo`), nunca como constantes en código. Las cajas poseen **órgano de control**.

## 2. Arquitectura y pila tecnológica (.NET 10 / C# 14)
- **Compilación estricta:** `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true`, `Nullable=enable`.
- **Topología cliente-servidor LAN:**
  - `SICAFIN.Servicio` monopoliza la apertura de `caja.db` (SQLite WAL + `PRAGMA synchronous = FULL` + `BEGIN IMMEDIATE` + SQLite3MC + `Pooling=False` + `AsyncLocal` en `ctx_sesion()`).
  - `SICAFIN.Escritorio` (Avalonia + FluentAvalonia + `CommunityToolkit.Mvvm` + `Grpc.Net.Client`) se comunica exclusivamente por **gRPC sobre TLS** en el puerto `5443` y recibe PDFs/reportes generados en el servidor.
- **Desacoplamiento estricto (`DEC-78`):**
  - `SICAFIN.Dominio` tiene **cero dependencias externas**.
  - `SICAFIN.Escritorio` solo referencia `SICAFIN.Contratos` (prohibido referenciar `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos` o `SICAFIN.Dominio`). La UI se implementa contra el contrato gRPC sin bloqueo por maquetas visuales.
  - `Konscious.Security.Cryptography.Argon2` (`$argon2id$`) solo en `SICAFIN.Infraestructura.Datos`; `QuestPDF` y `ClosedXML` solo en `SICAFIN.Infraestructura.Reportes`.

## 3. Reglas de datos, dinero y seguridad
- **Precisión monetaria:** montos en `long` (centavos) y tasas en `long` (millonésimas), aplicando `MidpointRounding.AwayFromZero` antes de convertir a centavos. Prohibido `float`, `double` y persistir `decimal`.
- **Identificadores y fechas:** `Guid.CreateVersion7()` en minúsculas; `DateOnly` (`AAAA-MM-DD`); marcas temporales UTC `Z`.
- **Inmutabilidad y errores:** cero `DELETE` físico en tablas financieras; retornar `Resultado<T>` con `Error.Funcional` o `Error.Tecnico` (cero excepciones para flujo de negocio) y respetar los disparadores de integridad del esquema físico (`database/sqlite/`); las decisiones de negocio residen en el dominio (`ADR-034`).
- **Seguridad (`ADR-031`, `ADR-032`):** clave de cifrado SQLite3 Multiple Ciphers custodiada con DPAPI (`CurrentUser`) bajo cuenta de servicio dedicada + recuperación partida en dos custodios con rotación `PRAGMA rekey`. Autenticación gRPC mediante token opaco `sicafin-sesion` (expiración deslizante de 30 min configurable, revocación inmediata) sobre CA interna privada con pinning de certificado. Respaldos verificados con `SqliteConnection.BackupDatabase` hacia destino cifrado (`cipher=sqlcipher&legacy=4`); respaldo en la nube excluido en V1 (`SCRUM-139`).

## 4. Gobernanza de implementación, nomenclatura y calidad EGM
- **Alcance V1 (`DEC-16`, `DEC-86`):** implementar únicamente unidades `APPROVED` (`100` elementos en Jira en `15` sprints, incluidas `SCRUM-154`/`U-00`, `SCRUM-155`/`U-01` y `SCRUM-156`/`U-02`); `U-00` y `U-01` preceden el inicio efectivo y `SCRUM-82` seguida de `U-02` llevan el esquema definitivo y su generador al repositorio antes de `SCRUM-37`/`83`. Las `17` unidades `DRAFT` de V2 (`52` pts, `DEC-17`) están excluidas. Jira (`proyecto SCRUM`, `DEC-04`) es la fuente única viva del Product Backlog.
- **Propiedad compartida (`DEC-81`), idioma (`DEC-06`) y criterios de edición (`SICAFIN_SEGS.md` §26):** respetar etiquetas `crea` y `extiende` en archivos compartidos. Nombrar identificadores C#, `.proto` y SQL en español del Lenguaje Ubicuo (`DEC-05`) sin tildes ni `ñ`; usar español ecuatoriano completo en UI, mensajes y documentación (`00_gobernanza/SICAFIN_SEGS.md` §29), corrigiendo siempre en el lugar (sin marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0»), fusionando equivalentes, eliminando lo cerrado y dejando la historia solo en control de versiones y en una línea por entrega en `00_gobernanza/HISTORIAL.md`.
- **Carpetas protegidas, CODEOWNERS y protección de rama:** nunca modificar `./database/**`, `./docs/LICENCIAS_TERCEROS.md`, `./00_gobernanza/**`, `./01_diagramas/**`, `./02_planificacion/**`, `./03_datos/**`, `./07_especificaciones_ia/**`, `./08_agentes/**`, `./10_producto/**`, `./Leyes/**` ni archivos de secretos (`.env`, `.key`, `.pfx`, `.pem`, `.p12`). El control sobre `database/**` opera mediante **protección de rama principal (solo PR) + `.github/CODEOWNERS` (`database/**` → `@PabloC2A`) + aprobación obligatoria del propietario + trabajo `proteccion-datos` en CI** (o WSL2); las excepciones controladas sobre `database/sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras (con pruebas antes/después, revisor independiente, aprobación obligatoria del PO y trazabilidad `excepcion-scrum-82`, `excepcion-u-02` o unidad propietaria en retiros de clase III).
- **Validación normativa IA (`DEC-36`):** sin abogado ni contador externo; toda validación legal o contable aplica cuatro controles (fuente primaria con RO y artículo, verificación cruzada independiente contra texto original, reglas parametrizadas en BD y revisión periódica).
- **Revisión cruzada (`Productor ≠ Revisor`) y anti-bucle:** toda unidad exige pruebas independientes `[Trait("Criterio", ...)]`, revisión en solo lectura de `revisor-critico` (`MAX_RETRIES = 2`), revisión cruzada humana (**Pablo Criollo revisa UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo**) y aceptación final exclusiva de Pablo Criollo (Product Owner).
