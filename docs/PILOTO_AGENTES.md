# SICAFIN · Piloto de entrega para cualquier historia SCRUM

**Inicio para la persona:** elige la historia, el responsable y el alcance. Entrega al agente el encargo siguiente. No se necesita una reunión por cada paso.

> Aplica el piloto de entrega a <SCRUM-n>. Rol: <rol>. Alcance: <capas y criterios>. Modo: <análisis / implementación autorizada>. Consulta la planificación aprobada; no supongas que la memoria local está compartida. Entrega evidencia y señala solo decisiones que requieren a una persona.

El piloto admite cualquier historia para análisis; solo implementa unidades V1 aprobadas. No concede permisos de publicación, instalación, acceso remoto, operación en producción ni edición de rutas protegidas.

## 1. Preparar cada computadora una vez

Pablo y Denis validan sus propios entornos. Cada uno define en su sesión PowerShell `$env:SICAFIN_PLAN_ROOT` con la ruta absoluta de su copia de Planificacion. No se versionan rutas personales, credenciales ni bases locales. Si falta una herramienta, se informa el componente, versión requerida y fuente oficial; su instalación requiere autorización del propietario. No se actualiza todo el entorno para igualar números.

| Capacidad | Comprobación local | Referencia probada en el equipo de Pablo |
|---|---|---|
| Git y GitHub CLI | `git --version`, `gh --version`; no probar credenciales sin autorización | Git 2.56.1.windows.1; gh 2.106.0 |
| SDK y pruebas | `dotnet --version` desde la solución; respetar global.json; `python --version` | .NET 10.0.404, Python 3.13.17 |
| Orquestación y memoria | `gentle-ai version`, `engram version`; comprobar que el agente dispone del conector Engram | Gentle AI 5.1.0, Engram 3.7.2 |
| Índice semántico | `codegraph --version`; comprobar el estado en el worktree seleccionado | CodeGraph 1.6.4 |

## 2. Seleccionar y contrastar la historia

Este bloque no escribe. Sustituye el identificador y ejecuta desde el worktree:

```powershell
$historia = '<SCRUM-n>'
if ($historia -notmatch '^SCRUM-[1-9][0-9]*$') { throw 'Indique la historia.' }
if (-not $env:SICAFIN_PLAN_ROOT) { throw 'Configure SICAFIN_PLAN_ROOT.' }
$unidades = Join-Path $env:SICAFIN_PLAN_ROOT '07_especificaciones_ia/unidades'
$ficha = @(Get-ChildItem -LiteralPath $unidades -File -Filter "${historia}_*.md" -ErrorAction Stop)
if ($ficha.Count -ne 1) { throw 'Se requiere exactamente una ficha.' }
Get-FileHash -LiteralPath $ficha[0].FullName -Algorithm SHA256
git worktree list
git status --short --branch
git rev-parse HEAD
```

Leer ficha, plan de dependencias y páginas de diagramas citadas. Identificar criterios, permisos, archivos que crea/extiende y decisiones vigentes. Comparar entre equipos el SHA de base, la huella de la ficha y de los diagramas utilizados (mismo Get-FileHash). Una huella igual acredita archivos iguales, no aprobación. Si difieren, conciliar antes de ejecutar el criterio afectado. No copiar índices ni atribuir al compañero recuerdos de Engram.

## 3. Ejecutar por rol

Para implementación, asignar una rama con nombre y un worktree por entrega independiente desde una base verificada; no escribir en master ni en HEAD desacoplado. No crear una rama por cada rol. Resolver el proyecto Engram con el directorio absoluto. Consultar antecedentes y contrastarlos con la ficha y el código. Si falta el índice, usar `gentle-ai codegraph init --cwd <raíz-del-worktree>` al preparar el entorno autorizado; en un análisis de solo lectura solo informar que falta. Consultar MCP con projectPath explícito.

| Rol | Entrega verificable | Escala si… |
|---|---|---|
| Producto / normativa | Estado, criterio, alcance y fuente aprobada | Hay que interpretar norma o cambiar alcance. |
| Arquitectura | Página del diagrama, contrato y discrepancia concreta | Hay dos comportamientos aprobados incompatibles. |
| Backend / datos / escritorio | Cambio en superficie autorizada y prueba del efecto observable | Necesita modificar contrato o ruta protegida fuera del permiso. |
| QA independiente | Criterio → caso → resultado esperado/observado; incluye persistencia o UI cuando corresponde | Falta el resultado esperado o se agotaron dos correcciones. |
| DevSecOps | Evidencia sobre permisos, sesión, secretos, datos o cadena de suministro afectados | Hay riesgo residual que aceptar o hallazgo sensible. |
| DevOps | Build reproducible y prueba de instalación o restauración si cambia esa capacidad | Se requiere intervenir en un entorno real o publicar. |
| Git/GitHub | Base, SHA, revisión cruzada, checks, hilos y estado comprobados | Hace falta aprobación humana o permiso remoto. |

Activar solo roles pertinentes. Usar las skills del repositorio para comandos y controles. CI verde no demuestra por sí sola que se cumplió un criterio. No ensayar con datos financieros reales. Guardar en Engram decisiones duraderas; compartir en PR/Jira lo necesario para revisar sin acceso a esa memoria.

## 4. Entregar sin saturar a quien revisa

Completar la plantilla oficial de PR. Añadir este resumen en «Resumen»:

```text
Resultado y exclusión:
Fuente: historia / criterio / revisión de ficha / página del diagrama.
Revisar primero: archivo o decisión y motivo.
Evidencia: SHA / prueba y resultado / check enlazado / no verificado.
Acción humana: quién decide qué.
```

Con autorización para el repositorio y la sesión, verificar el destino con `gh pr view <PR> --repo <dueño/repo> --json url,baseRefName,headRefOid,reviewDecision,statusCheckRollup`. Leer también los hilos de líneas y sus respuestas en GitHub; ese resumen no los sustituye.

- **Cambios solicitados dentro del alcance:** corregir en la misma rama y PR, probar, responder en el hilo con SHA y evidencia. Agrupar las correcciones antes de pedir otra revisión. No abrir un issue por comentario.
- **Defecto independiente:** buscar duplicados; con permiso, abrir un issue con observado, esperado, reproducción, impacto y enlace de origen. No usar `Closes #n` salvo que la entrega lo resuelva. No publicar datos sensibles.
- **Decisión humana:** enviar un solo mensaje: «Decide: … / conflicto y fuentes: … / recomiendo: … / impacto: … / trabajo que puede continuar: …». No aprobar trabajo propio ni eludir controles.
- **Cierre:** revisión Pablo ↔ Denis, checks del SHA vigente y merge autorizado. Actualizar Jira según el alcance integrado; si queda frontend o QA, no cerrar la historia. Antes de limpiar comprobar cambios locales, trabajo no publicado y PR dependientes.

## 5. Controles de SICAFIN según el cambio

| Cambio | Responsable y evidencia antes de solicitar revisión |
|---|---|
| Regla financiera o persistencia | Backend y QA contrastan el CA-n con el resultado, los centavos persistidos y la bitácora que exige la ficha. Para reversos comprueban que el original se conserva. Las pruebas usan una copia temporal, nunca la caja operativa. |
| Escritorio o contrato | Arquitectura comprueba que Escritorio consume Contratos sin abrir la base. QA ejecuta el flujo Avalonia contra el servicio de prueba vía gRPC/TLS y verifica tanto el resultado visible como el error previsto por la ficha. |
| Seguridad | DevSecOps comprueba los límites afectados: permiso, sesión revocada, certificado no confiable, custodia de claves o integridad de dependencias. Registra el rechazo esperado y la ausencia de efectos no autorizados; no adjunta tokens, claves ni datos de socios. |
| Instalación, servicio o recuperación | DevOps identifica el artefacto x64 por hash. En entorno descartable verifica instalación o actualización, arranque del servicio y conexión LAN. Si cambia el respaldo, restaura una copia cifrada y comprueba su contenido con datos sintéticos. No usa la base operativa ni distribuye claves con la evidencia. |
| Git, GitHub y Jira | El responsable comprueba base master, SHA del PR, revisión cruzada, checks y propietarios aplicables. Una etiqueta de excepción no reemplaza a CODEOWNERS. Si solo se integró una capa, Jira conserva las capas pendientes y su responsable. |

### QA de Windows 10 y Windows 11 x64

Cuando el cambio afecta escritorio, integración con Windows, instalador o distribución, probar **el mismo artefacto** en Windows 10 x64 y Windows 11 x64 (equipo o VM de prueba). Registrar edición, compilación y arquitectura reales. No se infiere soporte oficial de una edición por superar una prueba funcional. Para cambios documentales no se repite la matriz; para lógica sin dependencia de plataforma se justifica la selección de pruebas. Antes de declarar una entrega compatible con ambos destinos se necesita evidencia de ambos.

| Destino | Escenario mínimo según alcance | Registro obligatorio |
|---|---|---|
| Windows 10 x64 | Inicio y flujo afectado; instalación o actualización cuando corresponda | Edición/build, hash, CA-n, esperado/observado y resultado |
| Windows 11 x64 | Mismo artefacto, datos y criterio; anotar diferencias | Edición/build, hash, CA-n, esperado/observado y resultado |

La CI de este repositorio usa `windows-latest`: que pase no sustituye ninguna fila de escritorio. Si falta un entorno, marcar **pendiente**; no pedir revisión del código otra vez solo para comunicarlo. Informar una vez al responsable de entrega si el pendiente impide liberar.

Para la historia seleccionada, QA ejecuta desde la raíz:

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=$historia"
```

Confirmar que se ejecutaron casos de la historia: cero casos no acredita un criterio. Ejecutar además la compuerta del proyecto y los controles específicos afectados; conservar resultado y SHA. No relajar aserciones para obtener verde.

## 6. Material operativo

- [Preparación de cada equipo](agentes/PREPARACION.md) y [encargo de inicio](../.github/prompts/iniciar-entrega-sicafin.prompt.md).
- [QA Windows 10/11 x64](agentes/QA-WINDOWS.md) y [entrega Windows/LAN](agentes/OPERACION-LAN.md).
- Roles especializados: [DevSecOps](../.github/agents/devsecops.agent.md) y [Git/GitHub](../.github/agents/git-github.agent.md).
- Entrega compartida: [PR](../.github/PULL_REQUEST_TEMPLATE.md), [defecto independiente](../.github/ISSUE_TEMPLATE/defecto-sicafin.md) y [traspaso Jira](agentes/TRASPASO-JIRA.md).
Referencias: [Git worktree](https://git-scm.com/docs/git-worktree), [GitHub CLI](https://cli.github.com/manual/gh_pr_view), [respuesta a revisiones](https://docs.github.com/en/pull-requests/concepts/resolving-reviews), [CodeGraph](https://colbymchenry.github.io/codegraph/guides/indexing/), [selección de SDK .NET](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json).
