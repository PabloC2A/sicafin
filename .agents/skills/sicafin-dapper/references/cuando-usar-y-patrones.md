# Cuándo usar Dapper 2.1.100, dónde NO y patrones de valor (C# 14)

Guía agnóstica para decidir cuándo Dapper aporta máximo valor y cómo escribir repositorios limpios y seguros en **.NET 10 / C# 14** sin APIs obsoletas.

## 1. Dónde SÍ conviene usar Dapper

- **Consultas SQL explícitas y de alto rendimiento**: lecturas complejas con `JOIN`, CTEs, funciones de ventana, vistas y agregaciones donde querés control total del SQL y del plan de ejecución.
- **Arquitecturas con transacciones explícitas y cero magia de seguimiento (*change tracking*)**: microservicios, sistemas financieros/contables o SQLite con `BEGIN IMMEDIATE` donde cada escritura es determinista y explícita.
- **Proyecciones directas a DTOs / `record` / clases `init`**: cero sobrecarga de hidratación de grafos completos ni proxies dinámicos.
- **Volúmenes grandes en streaming**: `QueryUnbufferedAsync<T>` (`IAsyncEnumerable<T>`) procesa millones de filas con memoria constante.

## 2. Dónde NO conviene usar Dapper

- **Compilación AOT nativa (`PublishAot=true`) sin `Dapper.AOT`**: Dapper clásico usa emisión IL en tiempo de ejecución; en AOT nativo usar `Dapper.AOT` o `DbDataReader` directo.
- **Modelos de dominio con grafos profundos y *unit-of-work* automático de cambios**: si necesitás *change tracking* complejo sobre 10 entidades relacionadas con migraciones automáticas, un ORM completo aporta más que SQL manual repetitivo.
- **Inserciones masivas de decenas de miles de filas**: `ExecuteAsync(sql, lista)` ejecuta **un comando por elemento**, no *bulk copy*. Para carga masiva usar `SqlBulkCopy` / `COPY` / una sola transacción preparada con `DbCommand` reutilizado.
- **Consultas dinámicas construidas por concatenación de strings**: Dapper no sanitiza fragmentos de SQL; si los filtros son dinámicos usar cláusulas seguras con parámetros (`(@filtro IS NULL OR col = @filtro)`) o `SqlBuilder` con lista blanca de columnas para `ORDER BY`.

## 3. Patrones de alto valor en C# 14

### Lectura segura con `CommandDefinition` y DTO interno `init`
Evita los fallos silenciosos de `record` posicional cuando el orden de columnas o `TypeHandler` diverge:

```csharp
public sealed class ClienteRepositorio(DbConnection conexion)
{
    public async Task<ClienteResumen?> ObtenerPorIdAsync(
        Guid id,
        DbTransaction? tx,
        CancellationToken ct)
    {
        const string sql = """
            SELECT cliente_id AS ClienteId,
                   nombre AS Nombre,
                   saldo_centavos AS SaldoCentavos
            FROM cliente
            WHERE cliente_id = @id;
            """;

        var fila = await conexion.QuerySingleOrDefaultAsync<FilaCliente>(
            new CommandDefinition(sql, new { id }, tx, cancellationToken: ct));

        return fila is null ? null : new ClienteResumen(fila.ClienteId, fila.Nombre, fila.SaldoCentavos);
    }

    private sealed class FilaCliente
    {
        public Guid ClienteId { get; init; }
        public string Nombre { get; init; } = string.Empty;
        public long SaldoCentavos { get; init; }
    }
}
```

### Varios conjuntos en un solo viaje (`QueryMultipleAsync`) vs multi-mapeo
- Usar **`QueryMultipleAsync`** para traer cabecera + líneas sin producto cartesiano (`SELECT ... cabecera; SELECT ... lineas;`).
- Usar **multi-mapeo** (`QueryAsync<Pedido, Cliente, Pedido>(..., splitOn: "ClienteId")`) solo para relaciones `N:1` (sin multiplicar filas). Para `1:N` grandes, `QueryMultipleAsync` o 2 queries en la misma transacción evita duplicar datos en red/memoria.

### Streaming con memoria constante (`QueryUnbufferedAsync`)
```csharp
await foreach (var fila in conexion.QueryUnbufferedAsync<FilaMovimiento>(
    new CommandDefinition(sql, new { desde, hasta }, tx, cancellationToken: ct)))
{
    procesar(fila);
}
```

## 4. Antipatrones y APIs a evitar en 2.1.100

- **Nunca usar APIs obsoletas**: `SqlMapper.LookupDbType(...)` y `SqlMapper.SanitizeParameterValue(...)` están marcados `[Obsolete]` en 2.1.100.
- **No omitir `transaction` en `CommandDefinition`**: en proveedores como `Microsoft.Data.Sqlite`, omitirla no lanza error y la consulta puede quedar fuera de la transacción.
- **No pasar `IEnumerable<Guid>` directo a `IN @ids` con `TypeHandler<Guid>`**: `IN @lista` omite el manejador; proyectar primero (`[.. ids.Select(static id => id.ToString("D"))]`).
- **No usar `QueryFirst` cuando esperás unicidad**: oculta duplicados corruptos; usar `QuerySingle` / `QuerySingleOrDefault`.
