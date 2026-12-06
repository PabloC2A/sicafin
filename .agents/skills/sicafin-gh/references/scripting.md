# Scripts y automatización con gh

Resumen propio de `gh help formatting`, `exit-codes`, `environment` y las páginas `api` y `auth login` de https://cli.github.com/manual/.

## Salida estructurada

- La salida normal es para personas; en scripts usar `--json campo1,campo2` donde el comando lo admita.
- `--json` sin campos lista los disponibles.
- `--jq` filtra (no requiere instalar `jq`); `--template` usa plantillas Go. Ambos exigen `--json`.
- Los listados tienen tope (por ejemplo `gh pr list`: 30): subirlo con `--limit`.

```
gh pr list --limit 100 --json number,title --jq '.[].title'
```

## Códigos de salida

| Código | Significado |
|---|---|
| 0 | Éxito |
| 1 | Falló |
| 2 | Cancelado |
| 4 | Requiere autenticación |
| 8 | `gh pr checks`: pendientes. `gh event listen`: venció `--timeout` |

- Un comando puede tener códigos propios: revisar su ayuda.
- `gh run watch` y `gh run view` solo fallan por una ejecución fallida con `--exit-status`.
- `gh auth status --json` sale con 0 aunque haya problemas de autenticación.

## Variables de entorno

| Variable | Uso |
|---|---|
| `GH_TOKEN`, `GITHUB_TOKEN` | Credencial para github.com; prevalece sobre la guardada |
| `GH_ENTERPRISE_TOKEN` | Credencial para GitHub Enterprise Server |
| `GH_HOST` | Host por defecto |
| `GH_REPO` | Repositorio `[HOST/]DUEÑO/REPO` sin depender del directorio |
| `GH_PROMPT_DISABLED` | Sin preguntas interactivas |
| `GH_PAGER` | Paginador |
| `GH_DEBUG` | Detalle en la salida de error; `api` añade el tráfico HTTP |
| `GH_CONFIG_DIR` | Directorio de configuración |
| `GH_NO_UPDATE_NOTIFIER` | Sin avisos de versión nueva |
| `NO_COLOR`, `GH_FORCE_TTY` | Controlar color y formato de terminal |
| `GH_TELEMETRY`, `DO_NOT_TRACK` | Controlar telemetría |

## gh api

- Método: `GET`; pasa a `POST` si se añade algún parámetro. Para consultar con parámetros, `--method GET`.
- `-f` envía texto; `-F` convierte `true`, `false`, `null` y enteros, y lee archivos con `@`.
- `{owner}`, `{repo}` y `{branch}` se completan desde el repositorio actual. En PowerShell, entre comillas.
- `--paginate` recorre las páginas; `--slurp` las agrupa en un arreglo. En GraphQL la consulta debe aceptar `$endCursor` y pedir `pageInfo`.
- `--input` envía el cuerpo desde un archivo o `-`.

## Autenticación

- `gh auth login` usa el navegador y guarda en el almacén de credenciales del sistema; si no puede, en texto plano.
- Automatización: `GH_TOKEN` (en GitHub Actions, `${{ github.token }}`).
- Con `--with-token`, los permisos mínimos son `repo`, `read:org` y `gist`.

## Textos largos

- `--body-file <archivo>` o `-` (entrada estándar) evita problemas de comillas.
- Repositorios, issues y PR: `-R [HOST/]DUEÑO/REPO`.
- `gh pr create --dry-run` muestra lo que haría, pero igualmente puede subir cambios de git.
- `gh pr create` y `gh issue create` sin título y cuerpo preguntan de forma interactiva.
