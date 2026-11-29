---
name: sicafin-devops-operacion
description: "Trigger: CI, PR, Git, release, CODEOWNERS, paquetes, DPAPI, respaldo, rekey, LAN, servicio. Controla integracion y operacion segura en Windows."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al preparar PRs, revisar CI/release (`.github/`), aprobar NuGets (`DEC-88`) o preparar la operación de `SICAFIN.Servicio` en LAN Windows. Excluir lógica funcional de dominio.

## Hard Rules

- **Git, PR y `CODEOWNERS` (`D2`):** solo PR contra `master` usando `.github/PULL_REQUEST_TEMPLATE.md`. `@RDenis19` es co-owner junto a `@PabloC2A` en gobierno, agentes y CI (`.agents/**`, `.github/**`, `AGENTS.md`, `CLAUDE.md`, `.claude/**`, `docs/agentes/**`) para habilitar revisión cruzada (`PabloC2A` <-> `RDenis19`) sin bypass administrativo; `/database/**` y `/docs/LICENCIAS_TERCEROS.md` permanecen exclusivos de `@PabloC2A`. Cambios en `database/**` exigen etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>` para `proteccion-datos`. Comprobar `gh pr list --state open` antes de borrar ramas base. Prohibido `Co-Authored-By`, atribución IA o relajar `-warnaserror`.
- **Issues y etiquetas:** revisar `gh issue list --state open` e incluir `Closes #<n>` en el PR cuando corresponda. Etiquetas estándar: `defecto`, `ajuste-diseno`, `bloquea-entrega`, `decision-po`.
- **Jira (`SCRUM`):** operar vía Atlassian MCP (`getJiraIssue`, `transitionJiraIssue`, `addOrEditJiraIssueComment`) siguiendo [traspaso Jira](../../../docs/agentes/TRASPASO-JIRA.md). Nunca cerrar historias con entrega parcial; si falta MCP, entregar el texto marcado como pendiente de publicar.
- **Cadena de liberación `win-x64` (`D3`, `D4`):** empaquetar mediante `.github/workflows/publicar-release.yml` (manual por `workflow_dispatch` o tag `vX.Y.Z`, respetando la exclusión de `release.yml` en `ci.yml`). Publicar `SICAFIN.Servicio` y `SICAFIN.Escritorio` con `dotnet publish -r win-x64 --self-contained true`, validar `scripts/verificar-lockfiles.ps1` (`DEC-88`), adjuntar `docs/LICENCIAS_TERCEROS.md` / `AVISOS_TERCEROS.txt`, generar SBOM CycloneDX y `SHA256SUMS.txt`. El workflow crea borrador sin firma: la firma con CA interna (`ADR-032`, `D3`) y el empaquetado con instalador Inno Setup para `sicafin-srv` (`D4`) se ejecutan en el entorno autorizado.
- **Paquetes (`DEC-88`):** versiones en `Directory.Packages.props`, lockfiles `packages.lock.json` (`--locked-mode`) y registro previo en `docs/LICENCIAS_TERCEROS.md`; cero `SixLabors.*` directos ni GPL/AGPL.
- **LAN Windows sin internet:** `SICAFIN.Servicio` (`NombreServicio = "SICAFIN"` en `sicafin-srv`) abre `caja.db` local; prohibido SMB para `caja.db`. Custodia DPAPI `CurrentUser`, recuperación partida en `2` custodios, rotación `PRAGMA rekey` (`ADR-031`), TLS CA interna + SPKI (`ADR-032`) y respaldo `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`) sin nube V1.

## Decision Gates

| Situación | Acción |
|---|---|
| Nuevo NuGet o actualización | Registrar en `docs/LICENCIAS_TERCEROS.md` y regenerar lockfile |
| PR modifica `database/**` | Exigir etiqueta `excepcion-*` y aprobación exclusiva `@PabloC2A` |
| Release `win-x64` (`publicar-release.yml`) | Correr `verificar-lockfiles.ps1`, generar SBOM + `SHA256SUMS.txt` y preparar firma CA (`D3`) + Inno Setup (`D4`) |
| Rotación de clave (`PRAGMA rekey`) o cambio de almacenamiento | Exigir respaldo cifrado verificado previo |
| Limpieza de rama mergeada | Confirmar con `gh pr list --state open` que ningún PR la use como `baseRefName` |

## Execution Steps

1. Verificar cero secretos/certificados en repo, correr `dotnet restore SICAFIN.slnx --locked-mode` y validar `CODEOWNERS` / `proteccion-datos`.
2. En release `win-x64`, validar `.github/workflows/publicar-release.yml` y `.agents/skills/sicafin-devops-operacion/scripts/verificar-lockfiles.ps1`.

Good: `SqliteConnection.BackupDatabase` a destino cifrado + `!CabeceraEsTextoPlano` + SHA-256.
Bad: `VACUUM INTO` con `auto_vacuum=INCREMENTAL` o compartir `caja.db` vía SMB.

3. Preparar expediente LAN (`sicafin-srv`, CA interna `D3`, Inno Setup `D4`, pinning SPKI y `AVISOS_TERCEROS.txt`) aplicando [operación LAN](../../../docs/agentes/OPERACION-LAN.md) y [respuesta a incidentes](../../../docs/agentes/RESPUESTA-INCIDENTES.md).

## Output Contract

Devolver estado de compuerta CI/Git (`CODEOWNERS` D2, `--locked-mode`, `DEC-88`), artefactos/hashes de release si aplica y checklist operativo LAN (DPAPI, TLS CA interna/SPKI, respaldo cifrado).

## References

- `.github/workflows/ci.yml`
- `.github/workflows/publicar-release.yml`
- `.github/CODEOWNERS`
- `.github/PULL_REQUEST_TEMPLATE.md`
- `.agents/skills/sicafin-devops-operacion/scripts/verificar-lockfiles.ps1`
- `src/SICAFIN.Infraestructura.Datos/Conexion/FabricaConexiones.cs`
- `src/SICAFIN.Servicio/Host/ServidorGrpc.cs`
- `docs/LICENCIAS_TERCEROS.md`
- [Operación LAN](../../../docs/agentes/OPERACION-LAN.md)
- [Respuesta a incidentes](../../../docs/agentes/RESPUESTA-INCIDENTES.md)
- [Traspaso Jira](../../../docs/agentes/TRASPASO-JIRA.md)
- [Contrato operativo de entrega SCRUM](../../references/entrega-scrum.md)
