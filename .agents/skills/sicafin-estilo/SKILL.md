---
name: sicafin-estilo
description: "Trigger: convenciones C#, estilo, nombres, var, Async, ConfigureAwait, code review. Aplica las convenciones de Microsoft."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Activar al nombrar, escribir o revisar C#. Fuente: Microsoft Learn: «Common C# code conventions», «C# identifier naming rules» y «Task-based asynchronous pattern».

## Hard Rules

- PascalCase en tipos, namespaces, métodos, miembros públicos y constantes; camelCase en parámetros y locales.
- `I` en interfaces, `T` en parámetros de tipo descriptivos; sin abreviaturas poco conocidas.
- Campos privados e internos `_camelCase`; estáticos `s_`; `[ThreadStatic]` `t_`.
- Constructor primario: camelCase en clases y structs, PascalCase en records.
- `var` solo si el tipo se infiere de la expresión (`new`, cast, literal), también en `for` y consultas LINQ; tipo explícito en `foreach`.
- Sufijo `Async` en métodos que devuelven un awaitable; nunca en síncronos. El token se llama `cancellationToken`.
- `async`/`await` para E/S; `ConfigureAwait` cuando corresponda para evitar interbloqueos.
- Capturar excepciones específicas; `Exception` solo con filtro.
- Tipos con palabra clave (`string`, `int`); `int` antes que sin signo; `&&` y `||`.
- Namespace de archivo, `using` fuera de él, `using` declarativo, expresiones de colección, interpolación, `Func<>`/`Action<>`.
- Llaves Allman, cuatro espacios, una sentencia por línea; comentarios `//` en línea propia; XML en miembros públicos.
- Usar características modernas del lenguaje siempre que sea posible.

## Decision Gates

| Situación | Acción |
|---|---|
| El código vecino contradice una regla | No imitarlo |
| Renombrar rompe una API pública | Señalar el impacto antes de cambiar |

## Choques con el repositorio

En un choque con `AGENTS.md` manda esta skill. Verificado en `80caceb9`.

- `foreach (var` en `src/SICAFIN.Aplicacion/Comun/Contabilizar.cs:567`.
- Estáticos privados sin `s_`: `Contabilizar.cs:123`.
- Sin sufijo `Async` y con `ct`: `src/SICAFIN.Aplicacion/Puertos/IUnidadDeTrabajo.cs:61-95`.

## Execution Steps

1. Contrastar el cambio con las reglas.
2. Ejecutar `dotnet format --verify-no-changes` y `dotnet build`.

## Output Contract

Devolver regla, `ruta:línea`, incumplimiento, cambio mínimo y, si choca con una instrucción del repositorio, ambas posiciones.

## References

- `.editorconfig`
- `.agents/skills/sicafin-csharp14/SKILL.md`
