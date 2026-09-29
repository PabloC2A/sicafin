# 02.3 — Colecciones Modernas, Expresiones de Colección y Gestión de Memoria

Este documento establece las directrices de C# 14 para la manipulación eficiente de colecciones, arreglos, patrones de listas y estructuras de memoria de alto rendimiento (`Span<T>`).

---

## 1. Expresiones de Colección (Collection Expressions `[]`)

A partir de C# 12 y consolidado en C# 14, las expresiones de colección unifican la instanciación de arreglos, listas, conjuntos y spans bajo la sintaxis concisa `[...]`:

```csharp
// Arreglos
string[] monedas = ["USD", "EUR"];

// Listas tipadas
List<string> partes = ["Calle Principal", "Piso 2"];

// Conjuntos (HashSet)
HashSet<Guid> clientesProcesados = [clienteId1, clienteId2];

// Spans en stack
ReadOnlySpan<byte> buffer = [0x01, 0x02, 0x03];

// Lista vacía inicializada
private readonly List<IDominioEvento> _eventos = [];
```

### 1.1 Operador Spread (`..`)
Permite insertar y combinar secuencias completas dentro de una nueva colección sin llamadas intermedias a `.Concat()`:

```csharp
string[] basePermisos = [Permisos.ClientesConsultar, Permisos.CreditosConsultar];
string[] permisosAuditor = [.. basePermisos, Permisos.ReportesVer, Permisos.ContabilidadConsultar];
```

---

## 2. Índices (`^`) y Rangos (`..`)

C# provee operadores integrados para indexación inversa y extracción de sub-segmentos:

```csharp
string[] periodos = ["2024-01", "2024-02", "2024-03", "2024-04"];

string ultimo = periodos[^1];       // "2024-04" (Length - 1)
string penultimo = periodos[^2];    // "2024-03"

// Extracción de rango (Slice)
string[] primerTrimestre = periodos[0..3]; // ["2024-01", "2024-02", "2024-03"]
```

---

## 3. List Patterns (Coincidencia de Patrones en Listas)

Permite inspeccionar secuencias y colecciones comparando de forma declarativa su longitud y elementos individuales:

```csharp
string ClasificarPartidas(IReadOnlyList<decimal> partidas) => partidas switch
{
    [] => "Asiento vacío",
    [var unico] => $"Partida única no permitida ({unico})",
    [var debe, var haber] when debe == haber => "Asiento simple balanceado",
    [_, _, ..] => "Asiento compuesto multi-partida",
    _ => "Estructura no reconocida"
};
```

---

## 4. `Span<T>` y `ReadOnlySpan<T>`: Rendimiento sin Asignaciones

`Span<T>` y `ReadOnlySpan<T>` representan vistas continuas y seguras sobre bloques de memoria (stack, heap administrado o memoria nativa), eliminando la necesidad de asignar nuevos arreglos y reduciendo la presión sobre el Garbage Collector:

```csharp
public static decimal SumarMontos(params ReadOnlySpan<decimal> montos)
{
    decimal total = 0m;
    foreach (var m in montos)
    {
        total += m;
    }
    return total;
}

// C# 14 permite pasar arreglos directamente a ReadOnlySpan<T> mediante conversión implícita:
decimal[] transacciones = [10.50m, 20.00m, 35.25m];
decimal total = SumarMontos(transacciones); // Cero llamadas a .AsSpan() requeridas
```

---

## 5. Inmutabilidad y Encapsulación en el Dominio

Para evitar que consumidores externos modifiquen colecciones internas de las raíces agregadas:
- **Prohibido exponer `List<T>` públicamente**.
- Las colecciones dependientes deben declararse con campos privados `private readonly List<T> _items = [];`.
- La propiedad pública debe exponerse como `IReadOnlyList<T>` mediante `_items.AsReadOnly();`.

```csharp
public sealed class Credito : AgregadoRaiz
{
    private readonly List<CuotaCredito> _cuotas = [];
    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas.AsReadOnly();

    public void AgregarCuota(CuotaCredito cuota)
    {
        // Validación de invariante antes de insertar
        _cuotas.Add(cuota);
    }
}
```

---

## 6. LINQ de Alto Rendimiento

1. **Evitar Doble Enumeración**: Nunca invocar `.Any()` y luego `.Aggregate()` / `.First()` sobre un `IEnumerable` generado por un iterador (`yield return`). Si se requiere recorrerlo más de una vez, materializarlo primero en una lista o usar `System.HashCode` / un bucle `foreach` simple.
2. **`Count` vs `Count()`**: Para colecciones que ya implementan `ICollection` o `IReadOnlyList`, usar la propiedad `.Count` (O(1)) en lugar del método de extensión LINQ `.Count()` (que realiza comprobaciones de tipo o recorrido).
3. **Proyección Temprana**: Proyectar los datos a DTOs en base de datos mediante `.Select(...)` antes de materializar (`.ToListAsync()`), evitando cargar entidades completas al `ChangeTracker`.
