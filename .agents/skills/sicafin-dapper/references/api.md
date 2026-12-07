# API de Dapper 2.1.100

Todo son métodos de extensión sobre `IDbConnection`; los asíncronos exigen una `DbConnection`.

## Métodos

| Necesidad | Método |
|---|---|
| INSERT/UPDATE/DELETE, devuelve filas afectadas | `Execute` / `ExecuteAsync` |
| Varias filas | `Query<T>` / `QueryAsync<T>` (bufferizado por defecto) |
| Exactamente una / al menos una | `QuerySingle`, `QueryFirst` |
| Cero o una | `QuerySingleOrDefault`, `QueryFirstOrDefault` |
| Un valor | `ExecuteScalar<T>` |
| Varias tablas de resultados | `QueryMultiple` → `GridReader.Read<T>()` |
| Cursor manual | `ExecuteReader` (`GetRowParser<T>` para tipos distintos por fila) |
| Sin cargar todo en memoria | `QueryUnbuffered<T>`, `QueryUnbufferedAsync<T>` (`IAsyncEnumerable`) o `buffered: false` |

## CommandDefinition (preferido)

```csharp
var cmd = new CommandDefinition(
    "select id, nombre from persona where id = @id",
    new { id },
    transaction,                  // la del UnidadDeTrabajo, si existe
    commandTimeout: 30,
    cancellationToken: ct);
var fila = await conexion.QuerySingleOrDefaultAsync<Persona>(cmd);
```

`CommandFlags.Buffered` es el predeterminado; `Pipelined` es solo para SQL Server. Probado: un token cancelado lanza `OperationCanceledException`.

## Parámetros

- Objeto anónimo o POCO: `new { A = 1 }` → `@A`.
- `Dictionary<string, object>` o `DynamicParameters` (`Add(nombre, valor, DbType, ParameterDirection, size)`; `Get<T>` para salida).
- Los parámetros que no aparecen en el SQL se descartan. Un `@x` en el SQL **sin** valor lanza `InvalidOperationException: Must add values for the following parameters` (probado en SQLite).
- Prefijos probados en SQLite: `@`, `$`, `:`. Preferir `@`. `?` es heredado (`SupportLegacyParameterTokens`).
- Lista: `where id in @ids` se expande a `(@ids1, @ids2…)`. Lista vacía → 0 filas (probado). Cuidado con `Guid` (ver `tipos-y-ajustes.md`).
- Literales: `{=nombre}` inserta un número o `bool` como literal (no parámetro): solo para valores fijos de la consulta.
- `DbString` para `varchar`/longitud fija (relevante en SQL Server, no en SQLite).

## Escribir varias filas

```csharp
await conexion.ExecuteAsync(new CommandDefinition(
    "insert into t(id, n) values (@id, @n)", filas, transaccion, cancellationToken: ct));
```

`filas` es un `IEnumerable<T>`: se ejecuta una vez por elemento y devuelve el total (probado: 2 elementos → 2; vacío → 0). No es una inserción por lotes: cada una es un comando.

## Mapeo

- Por nombre de columna ↔ propiedad, sin distinguir mayúsculas. `DefaultTypeMap.MatchNamesWithUnderscores = true` mapea `nombre_x` → `NombreX` (apagado por defecto, probado: queda `null`).
- Constructores: un `record` posicional se mapea si hay un constructor cuyos tipos coincidan **con el orden de las columnas**; con otro orden falla con `InvalidOperationException` (probado). Seleccionar las columnas en el orden del constructor, o usar propiedades `init`/`set`.
- Multi-mapeo: `Query<A, B, A>(sql, (a, b) => { a.B = b; return a; }, splitOn: "Id")`. Dapper divide en la columna `Id`; indicar `splitOn` si se llama distinto. Hasta 7 tipos con las sobrecargas tipadas, o un arreglo de tipos.
- `dynamic` (`Query(sql)`) solo para exploración.

## Procedimientos

`commandType: CommandType.StoredProcedure`. SQLite no los tiene: no aplica a SICAFIN.

## Dapper.SqlBuilder (paquete aparte)

```csharp
var b = new SqlBuilder();
var t = b.AddTemplate("select n from t /**where**/");
b.Where("nombre = @x", new { x = "a" });
// t.RawSql → "select n from t WHERE nombre=@x"; t.Parameters
```

Cuidado con `OrWhere` y la combinación de `Where` (ver las advertencias de la documentación del paquete). No está en SICAFIN; añadirlo exige `DEC-88`.
