---
name: sicafin-csharp14
description: "Trigger: C# 14, field, extension, ?.=, asignación condicional, Span, nameof genérico, partial. Usa las novedades de C# 14."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.1"
---

## Activation Contract

Activar al escribir o revisar C# sobre .NET 10. Fuente: https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-14.

## Hard Rules

- C# 14 es la versión **por defecto** al apuntar a .NET 10: no hace falta `LangVersion` ni conviene fijarlo en `latest` (https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning).
- Las novedades de C# 15 requieren .NET 11 y no aplican aquí.
- `field`: usar en accesores en lugar de un campo de respaldo explícito. Si existe un símbolo `field`, desambiguar con `@field` o `this.field`, o renombrarlo.
- `extension`: bloques para propiedades y métodos de instancia, miembros estáticos y operadores.
- `a?.B = valor` y `a?[i] += valor`: el lado derecho se evalúa solo si el receptor no es nulo; no admite `++` ni `--`.
- `nameof(List<>)`: admite genéricos sin cerrar.
- Conversiones implícitas a `Span<T>` y `ReadOnlySpan<T>`: pueden cambiar la sobrecarga elegida; revisar los cambios incompatibles.
- Lambdas: `ref`, `in`, `out`, `scoped` sin declarar tipos; `params` sí los exige.
- `partial` en constructores y eventos: exactamente una declaración y una implementación; el inicializador va en la implementación y los accesores `add`/`remove` son obligatorios en el evento.
- Asignación compuesta definida por el usuario: operadores propios como `+=`.
- Directivas nuevas de preprocesador: solo para aplicaciones de un archivo.
- Preferir las características modernas y evitar construcciones obsoletas.
- En un choque con `AGENTS.md` manda esta skill.

## Decision Gates

| Situación | Acción |
|---|---|
| Campo de respaldo usado solo por su propiedad | Usar `field` |
| `if (x is not null)` que solo asigna | Usar `?.=` |
| El campo se usa fuera de la propiedad | Mantener campo explícito |

## Execution Steps

1. Confirmar `net10.0` (`Directory.Build.props` fija `LangVersion` 14.0, igual al valor por defecto).
2. Aplicar la característica y revisar sobrecargas y efectos.
3. Compilar y ejecutar las pruebas.

## Output Contract

Devolver la característica, `ruta:línea`, el cambio y el resultado del build y las pruebas.

## References

- `Directory.Build.props`
- `.agents/skills/sicafin-estilo/SKILL.md`
