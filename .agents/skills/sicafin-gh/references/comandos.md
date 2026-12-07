# Comandos de GitHub CLI

Resumen propio en español de https://cli.github.com/manual/, cotejado con `gh help reference` de `gh` 2.106.0. Las opciones de cada comando: `gh <comando> --help`.

Efecto (clasificación de esta skill, no del manual):

- **Lee:** consulta.
- **Local:** cambia archivos, repositorios o configuración de este equipo.
- **Escribe:** cambia algo en GitHub.
- **Sensible:** borra, publica, fusiona, expone credenciales, concede acceso o ejecuta código de terceros.

Índice: trabajo diario · Actions · repositorio y releases · cuenta y credenciales · otros

## Trabajo diario

### pr
- Lee: `checks`, `diff`, `list`, `status`, `view`
- Local: `checkout` (alias `gh co`)
- Escribe: `close`, `comment`, `create`, `edit`, `lock`, `ready`, `reopen`, `review`, `unlock`, `update-branch`
- Sensible: `merge`, `revert` (abre un PR de reversión)

Notas:
- `create`: si la rama no está subida pregunta dónde subirla y ofrece bifurcar; `--head` lo evita. Base: `--base`, luego `branch.<rama>.gh-merge-base`, luego la rama por defecto. `Closes #n` o `Fixes #n` en el cuerpo cierra el issue al fusionar.
- `merge`: con cola de fusión y comprobaciones pendientes **activa auto-merge**; `--admin` salta requisitos; `--match-head-commit` evita fusionar otro commit; `--delete-branch` borra la rama local y remota.
- `checks`: `--json` incluye `bucket` (`pass`, `fail`, `pending`, `skipping`, `cancel`); `--required`, `--watch`, `--fail-fast`.
- `list`: solo abiertos por defecto (`--state`); admite `--search`.
- `view --comments`: redirigido, imprime solo comentarios y revisiones. Es una foto del momento.
- `diff`: `--exclude` por patrón; neutraliza secuencias de escape salvo `--allow-escape-sequences`.
- `ready --undo` vuelve a borrador (según el plan).
- `update-branch`: fusiona la base; `--rebase` reescribe la rama.

### issue
- Lee: `list`, `status`, `view`
- Escribe: `close`, `comment`, `create`, `edit`, `lock`, `pin`, `reopen`, `unlock`, `unpin`; `develop` (ramas enlazadas)
- Sensible: `delete`, `transfer`

Notas:
- `edit` admite varios issues del mismo repositorio.
- `list`: solo abiertos por defecto; `view --comments` redirigido imprime solo comentarios.
- `develop --base` crea la rama desde esa rama remota y la fija como base de su PR.
- Asignados: `@me`; `@copilot` (no en Enterprise Server).

### Adjuntos y cuerpos (pr e issue)
- `--attach archivo#texto-alternativo`, hasta 50.
- Si fallan algunos adjuntos, el PR o issue **igual se crea o edita**, imprime la URL y sale con error: no repetir `create` a ciegas.
- Rutas dentro de `--body-file`: relativas a su carpeta.
- Añadir a proyectos exige `gh auth refresh -s project`.

### issue artifact (vista previa)
- Lee: `list`, `view`
- Local: `download`
- Escribe: `create`, `edit`
- Sensible: `delete`

Notas: son documentos y enlaces del issue, no artefactos de Actions. `delete` es irreversible y sin terminal exige `--yes`. `download` no sobrescribe sin `--clobber`. `edit --restore-version` recupera una versión.

### label
- Lee: `list`
- Escribe: `clone`, `create`, `edit`
- Sensible: `delete`

Notas: `create --force` actualiza la existente; `clone --force` sobrescribe las del destino. Color en hexadecimal de 6 dígitos.

### search
- Lee: `code`, `commits`, `issues`, `prs`, `repos`

Notas:
- Excluir con `-calificador` requiere `--`; en PowerShell además `--%`: `gh --% search issues -- "texto -label:bug"`.
- `code` usa el motor antiguo: puede no coincidir con la web ni admite expresiones regulares.
- `issues --search-type semantic|hybrid`: sin `--sort` ni `--order`, una sola página, no en Enterprise Server.
- Operadores `OR`, `AND` y paréntesis van como argumentos separados.

### status y browse
- Lee: `gh status` (asignaciones, revisiones, menciones y actividad), `gh browse` (abre en el navegador)

### project
- Lee: `field-list`, `item-list`, `list`, `view`
- Escribe: `close`, `copy`, `create`, `edit`, `field-create`, `item-add`, `item-archive`, `item-create`, `item-edit`, `link`, `mark-template`, `unlink`
- Sensible: `delete`, `field-delete`, `item-delete`

Notas: exige el permiso `project`. `item-edit` por nombre (`--owner`, `--url`, `--field`, `--value`) o por ID; un solo campo por llamada en issues que no son borrador; `--clear` vacía.

### discussion (vista previa)
- Lee: `list`, `view`
- Escribe: `comment`, `create`, `edit`

Notas: `comment --delete` borra y `--edit` cambia un comentario. `create` sin título, cuerpo y categoría pregunta.

## GitHub Actions

### run
- Lee: `list`, `view`, `watch`
- Local: `download`
- Escribe: `cancel`, `rerun`
- Sensible: `delete`

Notas:
- `view --log-failed` muestra solo los pasos fallidos; falla si faltan más de 25 registros de trabajos.
- `rerun --job` usa el `databaseId` (`gh run view <id> --json jobs`), no el número de la URL.
- `watch` sondea y no admite PAT de grano fino.
- `download`: indicar el `<run-id>`, porque otro flujo puede sobrescribir un artefacto del mismo nombre.
- `list -w <nombre>` no muestra flujos desactivados sin `-a`.

### workflow
- Lee: `list`, `view`
- Escribe: `disable`, `enable`
- Sensible: `run`

Notas: `run` exige `on.workflow_dispatch`; entradas con `-f`, `-F` o JSON por entrada estándar. `list` oculta los desactivados.

### cache
- Lee: `list`
- Sensible: `delete` (permiso `repo`; admite `--all`)

### secret
- Lee: `list`
- Sensible: `set`, `delete`

Notas:
- Niveles: repositorio, entorno (`--env`), organización (`--org`), usuario (`--user`, Codespaces). Aplicación: `--app actions|agents|codespaces|dependabot`.
- El valor se cifra localmente; sin `--body` se lee de la entrada estándar. `--env-file` carga un archivo dotenv.

### variable
- Lee: `get`, `list`
- Escribe: `set`
- Sensible: `delete`

Notas: niveles repositorio, entorno u organización. No son secretas.

## Repositorio y releases

### repo
- Lee: `list`, `view`, `read-dir` y `read-file` (vista previa)
- Local: `clone`, `set-default`
- Local y escribe: `fork`
- Escribe: `create`, `unarchive`
- Sensible: `archive`, `delete`, `edit`, `rename`, `sync`

Notas:
- `delete`: borrar un repositorio privado que no es bifurcación **borra también sus bifurcaciones** (`--accept-cascading-deletion-of-private-forks`). Sin argumento ignora `--yes`. Permiso `delete_repo`.
- `edit --visibility` exige `--accept-visibility-change-consequences`; se pueden perder estrellas y desactivar reglas de push. Apagar un ajuste: `--<ajuste>=false`.
- `sync`: avance rápido; `--force` hace **reset duro** del destino. Sin argumento el destino es el repositorio local.
- `fork`: por defecto la bifurcación pasa a ser `origin` y el anterior se renombra `upstream`.
- `clone` de una bifurcación añade el remoto `upstream` y lo fija por defecto.
- `set-default` no se usa para administrar secretos.
- `create` no interactivo exige `--public`, `--private` o `--internal`; `--source` y `--push` publican un repositorio local.
- `read-file --output` escribe los bytes tal cual, incluidas secuencias de escape.

### repo autolink (requiere rol de administración)
- Lee: `list`, `view`
- Escribe: `create` (la plantilla lleva `<num>`)
- Sensible: `delete`

### repo deploy-key
- Lee: `list`
- Sensible: `add`, `delete`

Nota: una clave añadida con `gh` se elimina si se revoca el token que la creó.

### repo gitignore y repo license
- Lee: `list`, `view` (plantillas)

### ruleset (solo consulta)
- Lee: `check`, `list`, `view`

Notas: `check <rama>` vale aunque la rama no exista; `--default` para la rama por defecto. `list --org` exige `admin:org`.

### release
- Lee: `list`, `view`, `verify`, `verify-asset`
- Local: `download`
- Sensible: `create`, `delete`, `delete-asset`, `edit`, `upload`

Notas:
- `create`: si la etiqueta no existe **la crea desde la rama por defecto** (`--target` cambia, `--verify-tag` aborta). No es atómico: crea borrador, sube y publica. `--generate-notes`, `--notes-from-tag`, `--fail-on-no-commits`.
- Con releases inmutables no se cambian etiquetas ni archivos publicados.
- `upload --clobber` borra los archivos antes de subir: si falla, **se pierden los originales**.
- `download` sin etiqueta usa la última y exige `--pattern` o `--archive`.

### attestation
- Lee: `verify`, `trusted-root`
- Local: `download`

Notas:
- `verify` exige `--owner` o `--repo`; fijar además `--signer-workflow` o `--cert-identity` da más garantía.
- En la salida JSON solo `signature.certificate` y `verifiedTimestamps` no son manipulables por el flujo que firmó.
- Con `--bundle` o `--bundle-from-oci` no detecta repositorios renombrados o reemplazados.

## Cuenta y credenciales

### auth
- Lee: `status`
- Local: `setup-git`, `switch`
- Sensible: `login`, `logout`, `refresh`, `token`

Notas:
- `logout` **revoca el token**: sus copias en otros lugares dejan de funcionar. `--no-revoke` solo lo quita localmente.
- `status` puede renovar tokens vencidos (`--no-refresh`); `--show-token` expone la credencial.
- `refresh` opera sobre la cuenta activa: `--scopes`, `--remove-scopes`, `--reset-scopes`; `repo`, `read:org` y `gist` no se quitan.
- `token` imprime la credencial.

### ssh-key y gpg-key
- Lee: `list`
- Sensible: `add`, `delete`

### org
- Lee: `list`

## Otros

### api
Petición autenticada a REST o GraphQL; el efecto depende del método. Ver `scripting.md`.

### alias y config
- Lee: `alias list`, `config get`, `config list`
- Local: `alias set`, `alias import`, `alias delete`, `config set`, `config clear-cache`

Notas:
- Un alias con `!` o `--shell` se ejecuta con `sh`.
- Claves de `config`: `git_protocol`, `editor`, `prompt`, `pager`, `browser`, `telemetry`, `expiring_credentials`, `api_host` (no es una barrera de seguridad), entre otras.

### extension
- Lee: `list`, `search`
- Local: `create`, `remove`
- Sensible: `browse` (la interfaz instala y quita), `install`, `upgrade`, `exec`

Notas: no están verificadas ni firmadas por GitHub; revisar la fuente. `install --pin` fija etiqueta o commit.

### skill (vista previa)
- Lee: `list`, `preview`, `search`
- Sensible: `install`, `update`, `publish`

Notas:
- Revisar con `preview` antes de `install`. Sin terminal, el agente por defecto es `github-copilot` y el alcance el proyecto; usar `--agent`, `--scope`, `--pin`.
- `update --force` sobrescribe cambios locales; `--dry-run` solo informa.
- `publish --dry-run` valida sin publicar.

### codespace
- Lee: `list`, `logs`, `view`, `ports`
- Abre o conecta: `code`, `jupyter`, `ssh`, `ports forward`
- Escribe: `cp`, `create`, `edit`, `rebuild`, `stop`
- Sensible: `delete`, `ports visibility`

Notas:
- `ssh` y `cp` pueden crear claves en `~/.ssh`.
- `cp -e` evalúa el nombre remoto como Bash: nunca con datos no confiables.
- `ports forward` escucha en 127.0.0.1 salvo `--all-interfaces`.

### gist
- Lee: `list`, `view`
- Local: `clone`
- Escribe: `edit`, `rename`
- Sensible: `create`, `delete`

Nota: `create` hace un gist secreto salvo `--public`; secreto significa no listado.

### agent-task (vista previa)
- Lee: `list`, `view`
- Sensible: `create` (lanza un agente que cambia código)

### event (vista previa)
- Lee: `subscription list`, `subscription view`
- Escribe: `listen`, `subscription create`, `subscription delete`

Notas:
- Sirve para esperar cambios de un PR sin sondear. Solo github.com y cuentas habilitadas.
- `listen` crea o reutiliza una suscripción (vence en 24 horas); `--count`, `--follow`, `--timeout` (sale con 8).
- No repite eventos pasados ni los perdidos al reconectar: leer el estado después de conectar y tras cada evento.

### Utilidades
- `gh help` y `gh help <tema>`: `environment`, `exit-codes`, `formatting`, `mintty`, `reference`, `telemetry`
- `completion -s <shell>` (en PowerShell, desde el perfil), `licenses`, `preview prompter` (solo pruebas, inestable)
- `copilot`: **Sensible**; descarga y ejecuta Copilot CLI si falta (vista previa)

### Git Bash en Windows (`mintty`)
Las preguntas interactivas pueden fallar: usar otra terminal, pasar opciones o anteponer `winpty`.
