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

- **Git y PR (`master` protegida):** solo PR, `CODEOWNERS` -> `@PabloC2A`; cambios en `database/**` exigen etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>` para `proteccion-datos`. Prohibido `Co-Authored-By`, atribución IA o relajar `-warnaserror`. Documentar `enforce_admins=false` sin cuenta máquina revisora.
- **Paquetes (`DEC-88`):** versiones en `Directory.Packages.props`, lockfiles `packages.lock.json` (`--locked-mode`) y registro previo en `docs/LICENCIAS_TERCEROS.md`; cero `SixLabors.*` directos ni GPL/AGPL.
- **LAN Windows sin internet:** `SICAFIN.Servicio` (`NombreServicio = "SICAFIN"` en `sicafin-srv`) abre `caja.db` local; prohibido SMB para `caja.db`.
- **Custodia y respaldo:** clave BD y PKCS#12 con DPAPI (`CurrentUser`) bajo cuenta de servicio + clave partida en `2` custodios y rotación `PRAGMA rekey` (`RotarClave`, `ADR-031`). TLS CA interna + SPKI (`ADR-032`). Respaldo con `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`), verificación no-plaintext y SHA-256 (sin nube V1, `SCRUM-139`).

## Decision Gates

| Situación | Acción |
|---|---|
| Nuevo NuGet o actualización | Registrar en `docs/LICENCIAS_TERCEROS.md` y regenerar lockfile |
| PR modifica `database/**` | Exigir etiqueta `excepcion-*` y aprobación `@PabloC2A` |
| Rotación de clave (`PRAGMA rekey`) | Exigir respaldo cifrado verificado previo a `RotarClave` |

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
- `src/SICAFIN.Infraestructura.Datos/Conexion/FabricaConexiones.cs`
- `src/SICAFIN.Servicio/Host/ServidorGrpc.cs`
- `docs/LICENCIAS_TERCEROS.md`
