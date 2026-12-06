# Tipos, manejadores y ajustes

Probado con Dapper 2.1.100 + `Microsoft.Data.Sqlite` 10.0.15.

## Qué hace Dapper por defecto con SQLite

| Tipo | Escribe | Lee | Problema |
|---|---|---|---|
| `Guid` | Texto en **mayúsculas** | **Falla** (`Error parsing column`) | Necesita manejador |
| `DateOnly` | `yyyy-MM-dd` | Correcto | Sin problema desde 2.1.86 |
| `DateTimeOffset` | `2026-12-06 13:47:21.69+00:00` (con espacio y desfase) | n/d | No es UTC `Z`: manejador si el formato importa |
| `bool` | `0`/`1` | Correcto | |
| `decimal`/`double` | `REAL` | Correcto | No usar para dinero |
| enum | entero | Falla si la columna es texto | Manejador + ajuste |
| `int` desde `3000000000` | n/d | `DataException` (desborda) | Usar `long` |
| `long` desde `1.7` | n/d | `2` (redondea) | No mezclar `REAL` con `long` |
| `long` desde `'12'` | n/d | `12` | Convierte texto sin avisar |

`DateOnly`/`TimeOnly` se deshabilitaron en 2.1.37 y se reactivaron corregidos en 2.1.86; **en 2.1.66-2.1.79 no existían**.

## Manejadores de tipo

```csharp
sealed class ManejadorGuid : SqlMapper.TypeHandler<Guid>
{
    public override void SetValue(IDbDataParameter p, Guid v)
    { p.DbType = DbType.String; p.Value = v.ToString("D"); }
    public override Guid Parse(object v) => Guid.ParseExact((string)v, "D");
}

SqlMapper.RemoveTypeMap(typeof(Guid));
SqlMapper.RemoveTypeMap(typeof(Guid?));
SqlMapper.AddTypeHandler(new ManejadorGuid());   // una vez, al arrancar
```

- Sin `RemoveTypeMap` el manejador de `Guid` **no se usa al escribir** (probado: seguía en mayúsculas).
- `TypeHandler<T>` cubre también `T?` en escritura y lectura (probado con `Guid?`).
- Registrar en un único lugar y de forma segura entre hilos (SICAFIN: `ManejadoresDeTipo.Registrar`).
- Los manejadores cambian la caché de consultas: registrarlos antes de la primera consulta.

### Listas con manejador

`new { l = new[] { guid } }` → `in @l`: el manejador **no se aplica**; con manejador en minúsculas devolvió **0 filas** sin error. Solución probada: pasar `string[]` ya convertidas.

## Enumeraciones como texto

Por defecto se escriben como entero. Para texto: registrar un `TypeHandler<E>` **y** activar `SqlMapper.Settings.PreferTypeHandlersForEnums = true`. Con ambos funcionó en escritura y lectura; sin el ajuste, el manejador no se usa para escribir y leer un texto falla.

## SqlMapper.Settings (globales)

| Ajuste | Por defecto | Nota |
|---|---|---|
| `CommandTimeout` | `null` | Tiempo por defecto de todas las consultas |
| `ApplyNullValues` | `false` | `false`: `NULL` no se asigna y deja el valor previo; `true`: lo asigna |
| `PadListExpansions` | `false` | Rellena `IN` con `NULL` para reutilizar planes; riesgoso con ANSI nulls off |
| `InListStringSplitCount` | `-1` | Solo SQL Server 2016+ |
| `UseSingleResultOptimization` / `UseSingleRowOptimization` | activas | Pueden ocultar errores posteriores al primer `select` |
| `SupportLegacyParameterTokens` | `true` | Aceptar `?` como parámetro; se desactivará |
| `PreferTypeHandlersForEnums` | `false` | Ver arriba |
| `UseIncrementalPseudoPositionalParameterNames`, `FetchSize` | | Snowflake/Oracle: no aplican |
| `SetDefaults()` | | Restablece todos |

Son estáticos y globales: cambiarlos afecta a todo el proceso, incluidas las pruebas en paralelo.

## Nulos

`NULL` hacia `long`/`int`/`bool` deja `0`/`false` sin error (probado). Si la columna puede ser nula, declarar la propiedad `long?`. Para detectar nulos inesperados, leer con tipos anulables y validar.
