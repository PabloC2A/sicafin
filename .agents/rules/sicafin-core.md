---
trigger: always_on
description: Reglas permanentes de arquitectura, dominio, seguridad SQLite/SQLite3MC y filosofía de SICAFIN.
---

# Reglas Core de SICAFIN (Antigravity)

Estas reglas complementan `AGENTS.md` y aplican de forma permanente en toda sesión sobre el repositorio **SICAFIN**.

## 1. Filosofía e integración normativa
- **El sistema facilita, la persona decide (`DEC-43`):** cadena obligatoria `Usuario → Acción → Registro → Evidencia → Reporte`. Nunca implementar aprobaciones automáticas, retenciones de fondos, interpretaciones normativas ni conexiones externas hacia SEPS, UAFE o SRI.
- **Integración normativa (`DEC-44`):** prelación estricta (1) norma específica de cajas JPRF Libro I Sec. XVI / SEPS-2025-0148 / SEPS-2025-0174, (2) normas generales SFPS (LOEPS/COMYF/JPRF/SEPS), (3) Código Civil solo supletorio. Todo umbral o tasa regulatoria se lee desde `IParametrosVigentes` (`reg_parametro_normativo`), nunca como constante en C#. Las cajas operan con **órgano de control**.

## 2. Arquitectura y desacoplamiento (.NET 10 / C# 14)
- Compilación estricta: `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true`, `Nullable=enable`.
- `SICAFIN.Dominio` mantiene **cero dependencias externas**.
- `SICAFIN.Escritorio` (Avalonia + FluentAvalonia + `CommunityToolkit.Mvvm` + `Grpc.Net.Client`) conoce únicamente `SICAFIN.Contratos`:
  - **Prohibido** referenciar `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos` o `SICAFIN.Dominio`.
  - Los reportes PDF (`QuestPDF`) y Excel (`ClosedXML`) se generan en `SICAFIN.Infraestructura.Reportes` dentro del servidor y se transfieren por gRPC/TLS (puerto `5443`) para vista previa o descarga.
  - La UI se construye contra el contrato gRPC con el tema estándar de FluentAvalonia, **sin bloqueo por maquetas visuales (`DEC-78`)**.

## 3. Precisión monetaria, identidad e inmutabilidad
- **Dinero:** `long` en centavos; **tasas:** `long` en millonésimas. Aplicar `MidpointRounding.AwayFromZero` antes de convertir a centavos `long`. Prohibido `float`, `double` y persistir `decimal` en SQLite.
- **Identificadores y fechas:** `Guid.CreateVersion7()` en minúsculas; `DateOnly` (`AAAA-MM-DD`); marcas temporales UTC `Z`.
- **Inmutabilidad y lenguaje técnico (`DEC-05`, `DEC-06`):** prohibido `DELETE` físico en tablas financieras/contables (usar reversos y contra-asientos). Prohibido usar excepciones para control de flujo funcional; devolver `Resultado<T>` con `Error.Funcional` o `Error.Tecnico`. Todo identificador de código C#, `.proto` y SQLite usa español del Lenguaje Ubicuo sin tildes ni `ñ` (`Anio`, `Contrasenia`, `Senal`), reservando el español completo con redacción activa en presente (`SICAFIN_SEGS.md` §29) para textos de UI, mensajes y documentación.
- **Criterios permanentes de edición documental (`SICAFIN_SEGS.md` §26):** corregir en el lugar (sin marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0»); fusionar equivalentes eliminando duplicados; eliminar lo cerrado integrando su resultado donde corresponde (`DECISIONES.md`, ficha o BD); y dejar la trazabilidad histórica únicamente en control de versiones y en una línea por entrega en `00_gobernanza/HISTORIAL.md` (`CAMBIOS.md`).
- **Validación normativa IA (`DEC-36`):** sin abogado ni contador externo; toda regla normativa o contable se valida con IA bajo cuatro controles (fuente primaria con número de RO y artículo, verificación cruzada por agente independiente contra texto original, parametrización en BD —incluida FK `reg_grupo_caja → reg_norma`— y revisión periódica).

## 4. Persistencia SQLite, SQLite3MC y seguridad (`ADR-031`, `ADR-032`)
- **Acceso exclusivo:** solo `SICAFIN.Servicio` abre `caja.db` (181 tablas `STRICT`, 27 vistas, 947 disparadores, 358 índices explícitos) mediante la fábrica única (`SCRUM-80`) con `00_pragmas.sql` (`WAL`, `synchronous = FULL`, `foreign_keys = ON`).
- **Aislamiento de conexión y registro secuencial:** configurar **`Pooling=False`**, propagar la sesión en `ctx_sesion()` mediante **`AsyncLocal`**, acceder a datos con Dapper desde el repositorio de cada raíz de agregado (`ADR-035`) y envolver toda escritura en `SqliteConnection.BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE … COMMIT`) que entrega `UnidadDeTrabajo`. Ante rechazos que exigen persistir alerta PLA (`SCRUM-84`) o intento fallido de sesión (`SCRUM-31`), aplicar registro secuencial (primero `ROLLBACK`, después una transacción nueva) evitando `SQLITE_BUSY` por escritor único. Las decisiones de negocio residen en el dominio (`ADR-034`); traducir todo rechazo de disparador por su código `E-…` mediante `ITraductorErrores`.
- **Custodia y transporte:**
  - `ADR-031`: clave de cifrado SQLite3 Multiple Ciphers custodiada con **DPAPI (`CurrentUser`)** bajo cuenta de servicio dedicada y clave de recuperación partida en dos custodios con rotación `PRAGMA rekey`.
  - `ADR-032`: token opaco de sesión en encabezado gRPC (`sicafin-sesion`), expiración deslizante de 30 minutos configurable, revocación inmediata en cierre/baja y TLS con CA interna privada + pinning de certificado.
  - Contraseñas con `Konscious.Security.Cryptography.Argon2` (`$argon2id$`) solo en `SICAFIN.Infraestructura.Datos`.
- **Respaldos y secretos:** usar `SqliteConnection.BackupDatabase` hacia destino cifrado (`cipher=sqlcipher&legacy=4`) y verificación de cabecera no-plaintext. Respaldo en la nube excluido en V1 (`SCRUM-139`). Cero claves, `.env` o certificados en código/repositorio.

## 5. Protección del paquete de diseño y condición `DEC-86`
- **Prohibido** editar `./database/**`, `./docs/LICENCIAS_TERCEROS.md`, `./00_gobernanza/**`, `./01_diagramas/**`, `./02_planificacion/**`, `./03_datos/**`, `./07_especificaciones_ia/**`, `./08_agentes/**`, `./10_producto/**` y `./Leyes/**`. El control sobre `database/**` (sin sandbox OS nativo en Windows) se garantiza mediante **protección de rama principal (solo PR) + `.github/CODEOWNERS` (`database/**` → `@PabloC2A`) + aprobación obligatoria del propietario + trabajo `proteccion-datos` en CI** (o trabajo en WSL2). Las excepciones controladas sobre `database/sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras. Cada PR exige pruebas antes y después, revisión independiente, aprobación del propietario y el control `proteccion-datos`. Usar `excepcion-scrum-82` o `excepcion-u-02` para sus PR respectivos; para retirar después un disparador de clase III, la ficha propietaria declara el cambio de esquema con los mismos controles y trazabilidad de su unidad.
- Implementar únicamente unidades V1 en estado `APPROVED` (`100` elementos Jira en `15` sprints, incluidas `SCRUM-154`/`U-00` y `SCRUM-155`/`U-01`); las `17` unidades `DRAFT` de V2 (`52` pts, `DEC-17`) quedan fuera de alcance. Jira (`proyecto SCRUM`, `DEC-04`) es la fuente única viva del Product Backlog.
