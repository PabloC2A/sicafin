# Guía de contribución (SICAFIN)

Guía práctica del flujo diario de desarrollo en SICAFIN.

## 1. Convención de commits

Este repositorio sigue [Conventional Commits](https://www.conventionalcommits.org/):

```text
<type>(<scope>): <descripción en imperativo y minúscula>

[cuerpo opcional: qué cambia y por qué, no cómo]

[pie opcional: Closes #123 / BREAKING CHANGE: ...]
```

### Tipos permitidos

| Tipo | Uso |
|---|---|
| `feat` | Nueva funcionalidad |
| `fix` | Corrección de un defecto |
| `refactor` | Reestructuración sin cambiar comportamiento externo |
| `perf` | Mejora de rendimiento |
| `test` | Pruebas nuevas o ajustadas |
| `docs` | Solo documentación |
| `style` | Formato sin cambio de lógica |
| `build` | Compilación, MSBuild o dependencias NuGet |
| `ci` | Flujos de GitHub Actions y scripts de CI/CD |
| `chore` | Mantenimiento que no toca `src/` ni `tests/` |
| `revert` | Reversión de un commit previo (citar el SHA en el pie) |

### Scopes recomendados

- **Negocio:** `ahorro`, `aportaciones`, `caja`, `cobranza`, `contabilidad`, `credito`, `gobierno`, `pla`, `riesgo`, `socios`, `tesoreria`
- **Técnico:** `dominio`, `aplicacion`, `contratos`, `datos`, `operacion`, `reportes`, `servicio`, `escritorio`, `pruebas`, `sqlite`, `installer`, `ci`, `deps`

### Reglas rápidas

1. Primera línea de hasta 50 caracteres (límite duro: 72), en imperativo, minúscula y sin punto final.
2. Separar asunto y cuerpo con una línea en blanco; envolver el cuerpo a 72 caracteres.
3. Indicar cambios incompatibles con `!` tras el tipo/scope o con `BREAKING CHANGE:` en el pie.
4. No incluir `Co-Authored-By` ni atribución de IA en los commits.

### Ejemplos

```text
feat(credito): validar limite de plazo segun segmento vigente
```

```text
fix(contabilidad): impedir asientos en periodo cerrado

La validacion previa omitia comprobar el estado del periodo antes de
construir las partidas del asiento automatico.

Closes #42
```

## 2. Ramas y Pull Requests

- Crear ramas cortas desde `master`: `feat/<slug>`, `fix/<slug>`, `refactor/<slug>`, `ci/<slug>`, `chore/<slug>`.
- Nunca hacer push directo ni force-push a `master`.
- Todo cambio entra por PR con revisión cruzada (`@PabloC2A` ↔ `@RDenis19`) y CI en verde.

## 3. Comandos diarios

```powershell
# Levantar servicio local con TLS/DPAPI en %LOCALAPPDATA%\SICAFIN\dev
.\scripts\dev-local.ps1

# Verificar dependencias bloqueadas, formato, compilación y pruebas
dotnet restore SICAFIN.slnx --locked-mode
dotnet format SICAFIN.slnx --verify-no-changes --no-restore
dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror
dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga" --filter-not-trait "Categoria=Medicion"

# Ejecutar una sola clase o categoría de pruebas (Microsoft Testing Platform)
dotnet test --project tests/SICAFIN.Pruebas -- --filter-class "*GeneradorAsientosPruebas"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"
```

## 4. Rutas protegidas y dependencias

- **`database/sqlite/` (`schema.sql` y `semilla.sql`):** requiere aprobación de `@PabloC2A` y etiqueta de excepción autorizada en el PR para el check `Protected Paths`.
- **Paquetes NuGet:** declarar versiones únicamente en `Directory.Packages.props`, regenerar lockfiles con `dotnet restore SICAFIN.slnx --force-evaluate` y registrar el paquete en `docs/LICENCIAS_TERCEROS.md`.
- **Decisiones técnicas relevantes:** documentarlas en `docs/adr/` usando `docs/adr/000-plantilla.md`.
