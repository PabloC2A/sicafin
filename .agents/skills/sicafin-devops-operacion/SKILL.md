---
name: sicafin-devops-operacion
description: "Trigger: CI, PR, Git, release, CODEOWNERS, paquetes, DPAPI, respaldo, rekey, LAN, servicio. Controla integracion y operacion segura en Windows."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al preparar PRs, revisar CI (`.github/`), aprobar NuGets (`DEC-88`) o operar `SICAFIN.Servicio` en LAN Windows. Excluir lógica funcional de dominio.

## Hard Rules

- **Git y PR (`master` protegida):** solo PR contra `master` usando `.github/PULL_REQUEST_TEMPLATE.md`; `CODEOWNERS` -> `@PabloC2A`; cambios en `database/**` exigen etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>` para `proteccion-datos`. Asignar revisión cruzada (`PabloC2A` <-> `RDenis19`), no dejar trabajo terminado en una rama local sin PR y comprobar con `gh pr list --state open` que no existan PRs dependientes antes de borrar una rama base. Prohibido `Co-Authored-By`, atribución IA o relajar `-warnaserror`. Documentar `enforce_admins=false` sin cuenta máquina revisora.
- **Issues de GitHub (`Closes #<n>`):** revisar `gh issue list --state open` antes de abrir o fusionar un PR e incluir `Closes #<n>` en la descripción del PR para cerrar automáticamente los issues resueltos al fusionar en `master`.
- **Sincronización con Jira (`SCRUM`, `utpl-team-i5tlvmcv.atlassian.net`):** operar vía Atlassian MCP (`getJiraIssue`, `transitionJiraIssue`, `addOrEditJiraIssueComment`): al iniciar, confirmar estado `APPROVED` y mover a en curso; al abrir el PR, comentar enlace del PR, commit, alcance por rol y verificación, y pasar a revisión; al fusionar en `master`, comentar el commit de merge y cerrar la historia **solo si el alcance completo queda integrado** (si es entrega parcial, por ejemplo backend sin frontend ni QA, comentar avance sin cerrar Jira antes de tiempo). Si el entorno no tiene Atlassian MCP disponible, reportar explícitamente al usuario la actualización pendiente en Jira.
- **Paquetes (`DEC-88`):** versiones en `Directory.Packages.props`, lockfiles `packages.lock.json` (`--locked-mode`) y registro previo en `docs/LICENCIAS_TERCEROS.md`; cero `SixLabors.*` directos ni GPL/AGPL.
- **LAN Windows sin internet:** `SICAFIN.Servicio` (`NombreServicio = "SICAFIN"` en `sicafin-srv`) abre `caja.db` local; prohibido SMB para `caja.db`.
- **Custodia y respaldo:** clave BD y PKCS#12 con DPAPI (`CurrentUser`) bajo cuenta de servicio + clave partida en `2` custodios y rotación `PRAGMA rekey` (`RotarClave`, `ADR-031`). TLS CA interna + SPKI (`ADR-032`). Respaldo con `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`), verificación no-plaintext y SHA-256 (sin nube V1, `SCRUM-139`).

## Decision Gates

| Situación | Acción |
|---|---|
| Nuevo NuGet o actualización | Registrar en `docs/LICENCIAS_TERCEROS.md` y regenerar lockfile |
| PR modifica `database/**` | Exigir etiqueta `excepcion-*` y aprobación `@PabloC2A` |
| Rotación de clave (`PRAGMA rekey`) | Exigir respaldo cifrado verificado previo a `RotarClave` |
| Trabajo terminado en rama local sin PR | Actualizar contra `origin/master`, verificar y abrir PR con revisión cruzada |
| PR resuelve issues abiertos de GitHub | Incluir `Closes #<n>` en el cuerpo del PR (o editar el PR antes de fusionar) |
| PR cubre entrega parcial (ej. solo backend) | Comentar PR y avance en Jira sin cerrar la historia hasta integrar el resto |
| PR abierto o historia completa en `master` | Actualizar comentario y transición en Jira vía Atlassian MCP (o reportar pendiente si falta MCP) |
| Limpieza de rama mergeada | Confirmar que ningún PR abierto la use como `baseRefName` antes de eliminarla |

## Execution Steps

1. Verificar cero secretos/certificados en repo y correr `dotnet restore SICAFIN.slnx --locked-mode`.
2. Validar rama, `CODEOWNERS`, `proteccion-datos` y licencias `DEC-88`.

Good: `SqliteConnection.BackupDatabase` a destino cifrado + `!CabeceraEsTextoPlano` + SHA-256.
Bad: `VACUUM INTO` con `auto_vacuum=INCREMENTAL` o compartir `caja.db` vía SMB.

3. Comprobar servicio `sicafin-srv`, SAN DNS+IP, pinning SPKI y `AVISOS_TERCEROS.txt`.

## Output Contract

Devolver estado de compuerta CI/Git (`CODEOWNERS`, `--locked-mode`, `DEC-88`) y checklist operativo LAN (DPAPI, TLS SPKI, respaldo cifrado).

## References

- `.github/workflows/ci.yml`
- `.github/CODEOWNERS`
- `.github/PULL_REQUEST_TEMPLATE.md`
- `src/SICAFIN.Infraestructura.Datos/Conexion/FabricaConexiones.cs`
- `src/SICAFIN.Servicio/Host/ServidorGrpc.cs`
- `docs/LICENCIAS_TERCEROS.md`

Aplicar el [contrato de entrega](../../references/entrega-scrum.md) para revisión GitHub, cierre parcial en Jira y operación LAN; no confundir un check correcto con la aprobación humana.
