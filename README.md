# SICAFIN

Sistema financiero-contable para cajas de ahorro y cajas comunales del Ecuador: ahorro, crédito, ventanilla y bóveda, contabilidad, prevención de lavado, protección de datos y reportes a la SEPS, en una sola oficina con red local. Funciona como un servicio de Windows (`SICAFIN.Servicio`, el único proceso que abre la base SQLite cifrada) y una aplicación de escritorio (`SICAFIN.Escritorio`) que se conecta por gRPC sobre TLS.

El código anterior a la replanificación está en la etiqueta git `legado` (`git worktree add ../sicafin-legado legado`). Cada unidad porta desde allí lo que le sirve.

## Estructura

| Ruta / Proyecto | Rol / Capa | Puede depender de |
|---|---|---|
| `SICAFIN.slnx` | Solución XML estándar de .NET 10 | — |
| `SICAFIN.slnx.DotSettings` | Configuración compartida de equipo para JetBrains Rider 2026.3 | — |
| `src/SICAFIN.Dominio` | Dominio | — |
| `src/SICAFIN.Aplicacion` | Aplicación (casos de uso y puertos) | Dominio |
| `src/SICAFIN.Contratos` | Contratos gRPC (`.proto`) | — |
| `src/SICAFIN.Infraestructura.Datos` | Persistencia (SQLite3 Multiple Ciphers + Dapper) | Aplicación, Dominio |
| `src/SICAFIN.Infraestructura.Reportes` | PDF y Excel | Aplicación, Dominio |
| `src/SICAFIN.Infraestructura.Operacion` | Procesos programados y respaldo | Aplicación, Dominio, Datos |
| `src/SICAFIN.Servicio` | Host y raíz de composición | Contratos, Aplicación, las tres infraestructuras |
| `src/SICAFIN.Escritorio` | Interfaz Avalonia | Contratos |
| `tests/SICAFIN.Pruebas` | Pruebas (`xunit.v3` + Microsoft.Testing.Platform) | todos menos Contratos |
| `database/` | Diccionario de datos, modelo físico SQLite (`database/sqlite/`) y `caja-inicial.db` | — |
| `build/` | Targets de MSBuild (`AvisosTerceros.targets`) y textos SPDX de licencias | — |
| `docs/` | ADRs técnicos (`docs/adr/`) e inventario de licencias (`docs/LICENCIAS_TERCEROS.md`) | — |
| `sqlite/` | Artefactos de despliegue generados desde `database/sqlite/` (`U-02`) | — |

Las fronteras siguen Clean Architecture (`ADR-034`) y las vigila `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs`.

## Compilar y probar

Requiere el SDK de `.NET 10` (`C# 14`) fijado en `global.json`.

```powershell
dotnet restore SICAFIN.slnx --locked-mode
dotnet format SICAFIN.slnx --verify-no-changes
dotnet build SICAFIN.slnx -warnaserror
dotnet test --project tests/SICAFIN.Pruebas
```

`dotnet test` usa `Microsoft.Testing.Platform` (activado en `global.json` y `xunit.v3` 4.x). Para correr solo una parte, filtra por rasgo, por ejemplo `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=U-00"` o `--filter-trait "Categoria=Arquitectura"`. Para no enviar telemetría, define `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` y `AVALONIA_TELEMETRY_OPTOUT=1`.

Al agregar o actualizar un paquete hay que regenerar los `packages.lock.json` (`dotnet restore --force-evaluate`) y registrarlo en `docs/LICENCIAS_TERCEROS.md`; si no, fallan las pruebas de arquitectura.

El servicio no abre ningún puerto que no esté en `Kestrel:Endpoints` de `appsettings.json`; sin puntos de conexión configurados no arranca. El certificado y el puerto 5443 con TLS llegan en `U-01`.

## JetBrains Rider 2026.3

- Abrir directamente `SICAFIN.slnx`.
- El estilo y los analizadores de `C# 14` / `.NET 10` se rigen por `.editorconfig` (prioridad sobre capas del IDE) junto con la capa compartida `SICAFIN.slnx.DotSettings` (analizadores Roslyn y lectura de `.editorconfig` habilitados).
- Las preferencias personales (`*.DotSettings.user` y `.idea/`) permanecen fuera del control de versiones.
- En Rider, las pruebas de `xunit.v3` sobre `Microsoft.Testing.Platform` se descubren tras compilar el proyecto de pruebas (`Settings | Build, Execution, Deployment | Unit Testing | Testing Platform`).

## Datos y licencias

- `database/` es la fuente única del esquema SQLite y de la base entregada `database/sqlite/caja-inicial.db`. Solo se cambia por PR con la aprobación de `@PabloC2A` (`.github/CODEOWNERS`) y el check `proteccion-datos`.
- `docs/LICENCIAS_TERCEROS.md` registra toda dependencia directa y transitiva. Un paquete que no conste allí hace fallar las pruebas de arquitectura (`DEC-88`).

## Para agentes y desarrolladores

Las reglas comunes están en [`AGENTS.md`](AGENTS.md) (y en `CLAUDE.md`, `.agents/` y `.github/copilot-instructions.md` para cada herramienta), y el flujo de entrega SCRUM en [`docs/agentes/FLUJO-ENTREGA-SCRUM.md`](docs/agentes/FLUJO-ENTREGA-SCRUM.md). La especificación de cada unidad, el plan de sprints, los diagramas y la gobernanza viven en la copia local de planificación (`<PLAN>/`, indicada por `SICAFIN_PLAN_ROOT`), empezando por `07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md` y `07_especificaciones_ia/01_PLAN.md`.
