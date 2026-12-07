---
name: sicafin-gh
description: "Trigger: gh, GitHub CLI, pull request, PR, issue, release, workflow, run, gh api, secretos de Actions. Usa gh según su manual."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.1"
---

## Activation Contract

Activar al operar GitHub desde la terminal o escribir scripts con `gh`. Fuente: https://cli.github.com/manual/ (cotejado con `gh` 2.106.0; la 2.106.1, del 2026-12-04, trae correcciones de autenticación y eventos).

## Hard Rules

- No inventar comandos ni opciones: confirmar con `gh <comando> --help`, que corresponde a la versión instalada.
- En scripts: `--json` con `--jq` o `--template`; no analizar la salida para personas.
- Decidir por el código de salida (0, 1, 2, 4) y revisar los propios del comando.
- Pasar todo lo necesario como opciones, para que no pregunte de forma interactiva.
- Fuera del repositorio, indicar `-R [HOST/]DUEÑO/REPO` o `GH_REPO`.
- Antes de repetir una escritura que falló, comprobar si ya se aplicó: algunos comandos crean y luego salen con error.
- Antes de elegir o ejecutar, leer las notas del comando en `references/comandos.md`.
- No imprimir ni pegar credenciales: nada de `gh auth token` o `--show-token` en la salida; pasar secretos por entrada estándar, no escritos en el comando.
- La skill documenta comandos, no autoriza ejecutarlos: lo marcado como escritura o sensible exige que el usuario lo haya pedido.

## Decision Gates

| Necesidad | Usar |
|---|---|
| Existe un comando para la tarea | El comando, no `gh api` |
| No existe comando | `gh api` |
| Elegir comando y conocer su efecto | `references/comandos.md` |
| Scripts, JSON, entorno, autenticación | `references/scripting.md` |
| Esperar cambios de un PR | `gh event listen` en lugar de sondear |
| Función marcada «vista previa» | Avisar que puede cambiar |

## Execution Steps

1. Identificar el comando y su efecto.
2. Leer su `--help`.
3. Consultar el estado actual antes de modificarlo.
4. Ejecutar y comprobar el resultado.

## Output Contract

Devolver el comando exacto, su efecto, el código de salida o la URL resultante y lo que quedó pendiente.

## References

- `references/comandos.md`
- `references/scripting.md`
- `.agents/skills/sicafin-devops-operacion/SKILL.md`
