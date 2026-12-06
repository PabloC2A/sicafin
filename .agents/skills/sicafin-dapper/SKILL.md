---
name: sicafin-dapper
description: "Trigger: Dapper, micro-ORM, QueryAsync, Execute, CommandDefinition, TypeHandler, DynamicParameters, SqlBuilder, SQL parametrizado. Escribe y revisa acceso a datos con Dapper 2.1.100."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Diseña, escribe y revisa código con Dapper. Fuentes: https://github.com/DapperLib/Dapper (Readme y releases), https://dapperlib.dev y el código fuente. Versión: **2.1.100** (20-nov, `net8.0`/`net10.0` sin dependencias). Probado con `Microsoft.Data.Sqlite` 10.0.15 en .NET 10.

## Hard Rules

- SQL siempre con parámetros (`@nombre`). Nunca concatenar valores: probado, `' or '1'='1` concatenado devuelve todo y como parámetro devuelve 0.
- Usar `CommandDefinition` con `cancellationToken` en toda llamada asíncrona; pasar la `transaction` ahí. Con `Microsoft.Data.Sqlite` omitirla **no da error** y el comando puede quedar fuera de la transacción.
- Elegir el método por la cardinalidad esperada: `QuerySingle` (exactamente 1), `QueryFirst` (≥1), `...OrDefault` (0 o 1). Lanzan `InvalidOperationException` si no se cumple; con `OrDefault` un valor `long` ausente da `0`, no `null`.
- Una columna sin propiedad, o con nombre mal escrito, **se ignora en silencio** y la propiedad queda en su valor por defecto. Un `NULL` hacia un tipo valor también queda en `0`/`default`. Mapear con alias exactos (`select nombre as Nombre`) y probar.
- Tipos con formato propio (`Guid`, `DateOnly`, `DateTimeOffset`, `Dinero`, `Tasa`, enumeraciones como texto) solo con `SqlMapper.TypeHandler<T>` registrado una vez. Para `Guid`, `DateOnly` y similares con mapa interno, **`RemoveTypeMap` antes de `AddTypeHandler`**; si no, el manejador se ignora al escribir.
- `IN @lista` **no pasa por el manejador** de tipo: una lista de `Guid` se compara en mayúsculas y devuelve 0 filas sin error. Convertir a texto antes (`ids.Select(i => i.ToString("D"))`).
- Dapper necesita generación de código en ejecución: no es compatible con AOT nativo (`PublishAot`) sin Dapper.AOT.
- Parámetros y SQL de dinero con `long` (centavos); un `REAL` leído como `long` se **redondea** sin aviso (`1.7` → `2`): no mezclar.
- Verificar siempre con una prueba que lea lo escrito; los errores de mapeo son silenciosos.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Cuándo sí/no usar Dapper, patrones C# 14 (`QueryMultiple`, streaming, DTO `init`) y antipatrones | `references/cuando-usar-y-patrones.md` |
| Métodos, `CommandDefinition`, parámetros, listas, multi-mapeo, `QueryMultiple`, no bufferizado, `SqlBuilder` | `references/api.md` |
| Tipos en SQLite, manejadores, `Settings`, enumeraciones, nulos | `references/tipos-y-ajustes.md` |
| Transacciones, seguridad, rendimiento, caché, pruebas | `references/practicas.md` |

## Choques con el repositorio

`Directory.Packages.props` fija `Dapper` 2.1.100 y `ManejadoresDeTipo` ya aplica `RemoveTypeMap` + `AddTypeHandler` (`src/SICAFIN.Infraestructura.Datos/Persistencia/ManejadoresDeTipo.cs`); no hay choque. Cambiar la versión exige actualizar `packages.lock.json` y `LICENCIAS_TERCEROS.md` (`DEC-88`): no es tarea de esta skill. `Dapper.SqlBuilder` y `Dapper.Contrib` no están referenciados.

## Execution Steps

1. Confirmar la versión del paquete y el proveedor.
2. Leer la referencia que corresponda.
3. Escribir con `CommandDefinition`, parámetros y manejadores; probar leyendo lo guardado.

## Output Contract

Código mínimo y probado, más una nota de qué comportamiento silencioso se verificó y qué no.

## References

- `references/cuando-usar-y-patrones.md`
- `references/api.md`
- `references/tipos-y-ajustes.md`
- `references/practicas.md`
- `.agents/skills/sicafin-sqlite3mc/SKILL.md`
- `.agents/skills/sicafin-sqlite-regulatorio/SKILL.md`
