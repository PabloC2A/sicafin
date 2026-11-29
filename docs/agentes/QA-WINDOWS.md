# QA de escritorio, servicio y matriz Windows x64

## 1. Destinos Windows x64 y decisión D1

- **Windows 11 x64:** destino **oficial soportado** para `SICAFIN.Escritorio` y `SICAFIN.Servicio`.
- **Windows 10 Pro x64:** clasificado bajo la decisión **D1** como **«funciona, sin soporte oficial de Microsoft/.NET 10 (en Windows 10 solo las ediciones LTSC/IoT figuran en la matriz oficial de .NET 10)»**. Su distribución en una caja exige **aceptación de riesgo firmada** previa.

**Referencia verificada (28-11-2026):** el [soporte general de Windows 10 22H2](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-22h2-end-of-support-update) concluyó el 14-10-2025; [ESU](https://learn.microsoft.com/en-us/windows/whats-new/extended-security-updates) cubre actualizaciones de seguridad a equipos elegibles inscritos, no soporte general; y la [matriz oficial de .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md#windows) incluye ediciones LTSC/IoT de Windows 10 y Windows 11 en escritorio, no Windows 10 Pro/22H2. No extender excepciones de Windows Server a clientes, ni anunciar compatibilidad sin registrar por separado resultado funcional, soporte del SO y soporte de .NET 10.

## 2. Compuerta diaria vs compuerta de release

| Ámbito | Qué se ejecuta y verifica | Regla clave |
|---|---|---|
| **Diario (PR / historia)** | Trazabilidad obligatoria de cada `CA-n` a `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]`; ejecución de `compuerta.ps1` (excluye `Categoria=Carga`) y scripts SQLite en Python cuando aplique. | Cero casos ejecutados no acredita criterio; prohibido relajar aserciones. |
| **Por release (`vX.Y.Z`)** | Matriz Windows 11 x64 y Windows 10 Pro x64 con el mismo hash; carga sostenida `[Trait("Categoria", "Carga")]` (`5` estaciones concurrentes, espera `p95 < 0,5 s` sin `SQLITE_BUSY` ni daño en `v_aud_cadena_rota`); mutación en `SICAFIN.Dominio` con `dotnet-stryker` (`.config/dotnet-tools.json`). | No repetir carga, mutación ni matriz completa en cada PR diario ni en cambios documentales. |

Comando por historia desde la raíz del worktree:

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<SCRUM-n>"
```

## 3. Matriz Windows 11 / Windows 10 Pro x64 (solo por release)

Ejecutar sobre **el mismo artefacto `win-x64`** (mismo `SHA-256` de `SHA256SUMS.txt`) cuando exista liberación o cambios en escritorio, instalación, servicio o integración Windows. La CI en `windows-latest` no sustituye esta matriz. Si falta un destino, registrar **pendiente** sin inventar compatibilidad.

| Destino | Estado D1 | Edición, build y arquitectura | Artefacto `SHA-256` | Escenario y `CA-n` | Resultado / evidencia |
|---|---|---|---|---|---|
| Windows 11 x64 | Oficial soportado | pendiente | pendiente | pendiente | no ejecutado |
| Windows 10 Pro x64 | Sin soporte oficial (riesgo firmado) | pendiente | pendiente | pendiente | no ejecutado |

Registrar cliente y servidor por separado cuando corran en equipos distintos.

## 4. Verificación funcional, teclado y contraste en ventanilla

- **Dominio, gRPC y SQLite:** comprobar el código `Error.Funcional` exacto en gRPC/TLS, el estado persistido en `caja.db` (copia temporal `BaseDePrueba`, nunca caja operativa) y la auditoría en bitácora usando datos sintéticos.
- **Pantallas de ventanilla (Avalonia):** validar el flujo real contra el servicio de prueba (`SesionAvalonia` o ejecución de release), confirmando efecto visible, mensajes de error esperados, **navegación completa por teclado** (`Tab`, orden de foco visible, `Enter`, `Esc`) y **contraste legible** de textos, botones y alertas en el tema estándar FluentAvalonia.

## 5. Plantilla breve de sesión exploratoria / UAT

```text
Sesión exploratoria / UAT — SICAFIN
Versión y SHA-256 del paquete: <vX.Y.Z> / <sha256>
Equipo y SO real: <Edición, build, x64> (Cliente / Servidor)
Rol probado y CA relacionados: <rol / SCRUM-n CA-n>
Flujo de ventanilla, teclado y contraste: <navegación Tab/Enter/Esc y legibilidad observada>
Resultado esperado vs observado: <resumen objetivo>
Evidencia saneada y defectos enlazados: <captura sin PII / issue defecto-sicafin o ninguno>
```
