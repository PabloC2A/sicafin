# CLAUDE.md · Memoria Operativa de SICAFIN para Claude Code

@AGENTS.md

Este archivo configura la ejecución de **Claude Code** sobre el repositorio **SICAFIN** y complementa la constitución técnica definida en `AGENTS.md`. La lectura y cumplimiento íntegro de `AGENTS.md` son obligatorios al iniciar cualquier sesión.

---

## 1. Flujo de trabajo por unidad de especificación

Toda implementación avanza unidad por unidad siguiendo el plan oficial de `07_especificaciones_ia/01_PLAN.md`:

1. **Verificación previa:** confirmar que la unidad (`U-00`, `U-01` o `SCRUM-nn`) posee estado `APPROVED` dentro del alcance V1 (`100` elementos aprobados en Jira en `15` sprints, incluidas `SCRUM-154`/`U-00` y `SCRUM-155`/`U-01`; `402` pts según `DEC-16`). Las `17` unidades `DRAFT` de V2 (`52` pts, `DEC-17`) no se implementan.
2. **Lectura acotada:** consultar únicamente:
   - `07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md`
   - `07_especificaciones_ia/unidades/<UNIDAD>.md`
   - Los diagramas de `01_diagramas/` y definiciones SQL de `database/sqlite/` citados en la unidad.
3. **Propiedad de archivos (`DEC-81`) e idioma (`DEC-06`):** verificar en la ficha de la unidad qué archivos del rol están marcados como **crea** y cuáles como **extiende**. Al extender un archivo compartido, agregar únicamente el módulo, repositorio o pantalla correspondiente sin alterar código previo. Escribir identificadores C#, `.proto` y SQL en español del Lenguaje Ubicuo sin tildes ni `ñ`, y textos visibles o mensajes en español ecuatoriano completo.
4. **Orden por rol:**
   - **Base técnica Sprint 1:** `U-00` (esqueleto y pruebas de arquitectura) → `SCRUM-80` (fábrica SQLite/SQLite3MC) → `U-01` (núcleo compartido) → `SCRUM-26` (concurrencia).
   - **Unidades funcionales (desde Sprint 2, piloto `SCRUM-37`):** `arquitecto` integra contrato `.proto` → `qa`, `backend` y `frontend` ejecutan en paralelo sobre sus archivos permitidos → validación cruzada por `revisor-critico`.

---

## 2. Comandos oficiales en Windows (PowerShell / CMD)

```powershell
# Restauración determinista con archivos de bloqueo
dotnet restore --locked-mode

# Compilación estricta (.NET 10, C# 14, AnalysisLevel=10.0, TreatWarningsAsErrors)
dotnet build SICAFIN.slnx -warnaserror

# Pruebas funcionales y de dominio (excluye carga pesada)
dotnet test --project tests/SICAFIN.Pruebas -- --filter-not-trait "Categoria=Carga"

# Pruebas de una unidad específica y verificación de arquitectura
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=SCRUM-nn"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"

# Validación de formato de código C#
dotnet format SICAFIN.slnx --verify-no-changes
```

---

## 3. Reglas de aislamiento, seguridad y calidad EGM

- **Carpetas protegidas, CODEOWNERS, protección de rama y entorno Windows/WSL2:** está prohibido editar o crear archivos en `**/database/**`, `**/docs/LICENCIAS_TERCEROS.md`, `**/00_gobernanza/**`, `**/01_diagramas/**`, `**/02_planificacion/**`, `**/03_datos/**`, `**/07_especificaciones_ia/**`, `**/08_agentes/**`, `**/10_producto/**` y `**/Leyes/**` (`Edit(**/database/**)` y `Edit(**/docs/LICENCIAS_TERCEROS.md)` configurados en `./.claude/settings.json` en la raíz del repositorio para proteger sin importar dónde arranque la sesión). Como Claude Code carece de sandbox de SO en Windows nativo, `./.claude/settings.json` retira `Bash(python *)`, acota `Bash(dotnet *)` a subcomandos concretos (`restore`, `build`, `test`, `format`) y la protección de `database/**` se refuerza mediante **rama principal protegida (PR obligatorio, revisión de Code Owners, check `proteccion-datos` obligatorio, sin *force push*)** + **`.github/CODEOWNERS`** (`database/**` → `@PabloC2A`) o trabajo aislado en WSL2. Los agentes abren los PR con **identidad propia** (cuenta de máquina o token aparte, nunca `@PabloC2A`) para no anular la aprobación obligatoria del PO. Las excepciones controladas sobre `database/sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras. Cada PR exige pruebas antes y después, revisión independiente, aprobación del propietario y el control `proteccion-datos`. Usar `excepcion-scrum-82` o `excepcion-u-02` para sus PR respectivos. Para retirar después un disparador de clase III, la ficha propietaria debe declarar el cambio de esquema y aplicar los mismos controles con trazabilidad de su unidad.
- **Criterios permanentes de edición (`SICAFIN_SEGS.md` §26):** todo entregable corrige en el lugar (sin marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0»), fusiona equivalentes eliminando duplicados, elimina lo cerrado integrando su resultado donde corresponde y deja la trazabilidad histórica únicamente en control de versiones y en una línea por entrega en `00_gobernanza/HISTORIAL.md`.
- **Secretos prohibidos y respaldo documental:** las rutas `**/.env`, `**/.env.*`, `**/*.key`, `**/*.pfx`, `**/*.pem` y `**/*.p12` están bloqueadas para lectura y escritura (`Edit`). La custodia SQLite3 Multiple Ciphers sigue `ADR-031` (DPAPI `CurrentUser` y clave de recuperación partida), la sesión gRPC sigue `ADR-032` (`sicafin-sesion` + TLS con CA interna privada), Jira (`proyecto SCRUM`, `DEC-04`) es la fuente única viva del backlog y la revisión humana aplica cruce **Pablo Criollo ↔ Denis Ruiz** con aprobación final exclusiva del PO.
- **Subagentes especializados (`.claude/agents/`):**
  - `arquitecto` (`opus`): contratos `.proto`, `SICAFIN.slnx`, `Directory.*.props`, `src/SICAFIN.Servicio/Host/`, pruebas de arquitectura y ADRs (y actualización controlada `SCRUM-82` y `U-02` sobre `database/`).
  - `backend` (`sonnet`): `Dominio`, `Aplicacion`, `Infraestructura.*`, `Servicio/Modulos/`, `Servicio/Sesion/` y pruebas de dominio/infraestructura.
  - `frontend` (`sonnet`): `src/SICAFIN.Escritorio/` (Avalonia/FluentAvalonia contra contratos, sin bloqueo por maquetas visuales conforme `DEC-78` y sin referencia a `Reportes` ni `Dominio`).
  - `qa` (`sonnet`): pruebas de aceptación en `tests/SICAFIN.Pruebas/` por `[Trait("Criterio", ...)]`.
  - `revisor-critico` (`opus`, solo lectura estricta sin `Edit`, `Write` ni `Bash`): auditoría obligatoria **Productor ≠ Revisor**.
  - `producto` y `normativo` (`sonnet`, solo lectura en repo): alcance V1/V2 y validación legal/contable IA bajo los cuatro controles de `DEC-36` (RO + artículo, verificación cruzada independiente, BD parametrizada y revisión periódica).
- **Circuito anti-bucle (`MAX_RETRIES = 2`):** tras dos fallos consecutivos de compilación o prueba sobre el mismo problema, detener reintentos y escalar a `revisor-critico`, `arquitecto` o al responsable humano.
