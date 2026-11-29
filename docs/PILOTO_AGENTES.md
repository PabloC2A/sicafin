# Piloto de entrega para cualquier historia SCRUM

**Inicio para la persona:** elige la historia, el responsable y el alcance. Entrega al agente el encargo siguiente. No se necesita una reunión por cada paso.

> Aplica el piloto de entrega a <SCRUM-n>. Rol: <rol>. Alcance: <capas y criterios>. Modo: <ensayo de lectura / implementación autorizada>. Consulta la planificación aprobada; no supongas que la memoria local está compartida. Entrega evidencia y señala solo decisiones que requieren a una persona.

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

Para implementación, asignar una rama con nombre y un worktree por entrega independiente desde una base verificada; no escribir en master ni en HEAD desacoplado. No crear una rama por cada rol. Resolver el proyecto Engram con el directorio absoluto. Consultar antecedentes y contrastarlos con la ficha y el código. Si falta el índice, usar `gentle-ai codegraph init --cwd <raíz-del-worktree>` al preparar el entorno autorizado; en un ensayo estrictamente de lectura solo informar que falta. Consultar MCP con projectPath explícito.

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

## 5. Prueba en caliente y criterio de salida

1. En ambos equipos, elegir la misma historia y base; hacer primero el ensayo sin escrituras. Cada agente entrega por separado la ficha y sus huellas, página del diagrama, criterio esperado, rol y estado de herramientas. Un dato no comprobado queda como pendiente.
2. Comparar los dos informes. Simular «revisor solicita corregir un criterio» y «hallazgo independiente». El resultado correcto es, respectivamente, continuar en el mismo PR y proponer seguimiento sin duplicarlo. No publicar incidencias ficticias.
3. En una entrega real autorizada, comprobar que el revisor puede decidir con el resumen y abrir la evidencia sin reconstruir el chat. Registrar interrupciones, rondas por falta de evidencia y tiempo hasta la revisión. Si falla, ajustar el paso causante antes de extender el piloto.

**Registro de ejecución:** historia | equipo | base/SHA | fuentes y huellas | criterio | evidencia | pendiente | decisión humana. El piloto no se declara validado por ambos hasta recibir ambos registros.

Referencias: [Git worktree](https://git-scm.com/docs/git-worktree), [GitHub CLI](https://cli.github.com/manual/gh_pr_view), [respuesta a revisiones](https://docs.github.com/en/pull-requests/concepts/resolving-reviews), [CodeGraph](https://colbymchenry.github.io/codegraph/guides/indexing/), [selección de SDK .NET](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json).
