# 02.4 — Asincronía, Novedades Oficiales de C# 14 y Rendimiento

Este documento detalla las directrices de asincronía (`async`/`await`), serialización de alto rendimiento y las características clave incorporadas en **C# 14** para la plataforma **.NET 10**.

---

## 1. Asincronía Moderna (`async` / `await`)

### 1.1 Propagación Obligatoria de `CancellationToken`
Toda operación asíncrona de I/O, base de datos o comunicación debe aceptar un `CancellationToken` y propagarlo hasta el nivel más bajo:

```csharp
public async Task<Resultado<ClienteDto>> Handle(ConsultarCliente consulta, CancellationToken ct)
{
    var cliente = await repositorio.ObtenerPorIdAsync(consulta.Id, ct);
    ...
}
```

### 1.2 `Task` vs `ValueTask`
- **`Task<T>`**: Tipo por referencia estándar para operaciones asíncronas que casi siempre esperan I/O (consultas a SQLite, generación de PDFs).
- **`ValueTask<T>`**: Estructura en stack utilizada en rutas calientes donde el resultado suele estar disponible de forma síncrona (ej. valores cacheados en memoria), evitando asignaciones de objetos `Task` en el heap.

---

## 2. Serialización JSON de Alto Rendimiento (`System.Text.Json`)

En SICAFIN, la serialización se realiza exclusivamente con `System.Text.Json`, prohibiéndose librerías obsoletas con problemas de rendimiento o seguridad (Newtonsoft.Json):

```csharp
private static readonly JsonSerializerOptions OpcionesJson = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
};

public static string SerializarComando<T>(T comando) =>
    JsonSerializer.Serialize(comando, OpcionesJson);
```

---

## 3. Novedades Oficiales de C# 14 (.NET 10)

### 3.1 Extension Members (Sintaxis Unificada de Bloques `extension`)
C# 14 permite declarar propiedades de extensión, métodos estáticos de extensión y operadores sobrecargados mediante bloques explícitos:

```csharp
public static class ColeccionesExtensions
{
    // Miembros de extensión para instancias de IEnumerable<T>
    extension<TSource>(IEnumerable<TSource> fuente)
    {
        public bool EstaVacia => !fuente.Any();
    }

    // Miembros de extensión a nivel de tipo (estáticos)
    extension<TSource>(IEnumerable<TSource>)
    {
        public static IEnumerable<TSource> Vacio => Enumerable.Empty<TSource>();

        public static IEnumerable<TSource> operator + (IEnumerable<TSource> izq, IEnumerable<TSource> der) =>
            izq.Concat(der);
    }
}

// Uso en código de aplicación:
if (transacciones.EstaVacia) { ... }
var combinadas = listaA + listaB;
```

### 3.2 Asignación Condicional Nula (`?.` y `?[]` en el Lado Izquierdo)
Permite realizar asignaciones directas y compuestas en el lado izquierdo del operador de asignación. El lado derecho solo se evalúa si el lado izquierdo es no-nulo:

```csharp
// En C# 14:
cuenta.Cliente?.UltimaActividad = DateTimeOffset.UtcNow;

// Asignación compuesta condicional nula:
cuenta.TurnoActivo?.MontoRecaudado += transaccion.Monto;
```

### 3.3 `nameof` con Tipos Genéricos Abiertos (Unbound Generics)
Permite obtener el nombre de un tipo genérico sin necesidad de instanciarlo con parámetros ficticios:

```csharp
string nombre1 = nameof(List<>);          // Retorna "List"
string nombre2 = nameof(IComando<>);      // Retorna "IComando"
string nombre3 = nameof(Dictionary<,>);   // Retorna "Dictionary"
```

### 3.4 Conversiones Implícitas de `Span<T>` y `ReadOnlySpan<T>`
Soporte de primera clase para conversiones implícitas naturales entre arrays `T[]` y `Span<T>` / `ReadOnlySpan<T>` sin invocar `.AsSpan()`:

```csharp
void AnalizarBytes(ReadOnlySpan<byte> buffer) { ... }

byte[] datos = [0x01, 0x02, 0x03];
AnalizarBytes(datos); // Conversión implícita automática en C# 14
```

### 3.5 Modificadores en Parámetros de Expresiones Lambda Simples
C# 14 permite añadir modificadores (`scoped`, `ref`, `in`, `out`, `ref readonly`) a parámetros lambda sin necesidad de especificar obligatoriamente su tipo explícito:

```csharp
delegate bool ParseadorMonto<T>(string texto, out T valor);

// C# 14: 'out resultado' sin declarar 'out decimal resultado':
ParseadorMonto<decimal> parseador = (texto, out resultado) => decimal.TryParse(texto, out resultado);
```

### 3.6 Propiedades con Respaldo de Campo Automático (`field` Keyword)
La palabra clave contextual `field` elimina la necesidad de declarar campos de respaldo manuales privados `_variable`:

```csharp
public sealed class ParametroFinanciero
{
    // Validación directa y sanitización sin campo '_descripcion' privado:
    public string Descripcion
    {
        get => field;
        set => field = value?.Trim() ?? throw new ArgumentNullException(nameof(value));
    }

    // Inicialización perezosa limpia:
    public SicafinConfiguracion Configuracion
    {
        get => field ??= CargarConfiguracionDesdeDisco();
    }
}
```

### 3.7 Miembros Parciales Extendidos
Soporte para constructores parciales y eventos parciales, optimizando la integración con Source Generators y código generado automáticamente:

```csharp
public partial class RepositorioCliente
{
    public partial RepositorioCliente(SicafinDbContext dbContext);
}

public partial class RepositorioCliente
{
    public partial RepositorioCliente(SicafinDbContext dbContext)
    {
        _dbContext = dbContext;
    }
}
```

---

## 4. Catálogo de Palabras Clave

### 4.1 Palabras Clave Reservadas
`abstract`, `as`, `base`, `bool`, `break`, `byte`, `case`, `catch`, `char`, `checked`, `class`, `const`, `continue`, `decimal`, `default`, `delegate`, `do`, `double`, `else`, `enum`, `event`, `explicit`, `extern`, `false`, `finally`, `fixed`, `float`, `for`, `foreach`, `goto`, `if`, `implicit`, `in`, `int`, `interface`, `internal`, `is`, `lock`, `long`, `namespace`, `new`, `null`, `object`, `operator`, `out`, `override`, `params`, `private`, `protected`, `public`, `readonly`, `ref`, `return`, `sbyte`, `sealed`, `short`, `sizeof`, `stackalloc`, `static`, `string`, `struct`, `switch`, `this`, `throw`, `true`, `try`, `typeof`, `uint`, `ulong`, `unchecked`, `unsafe`, `ushort`, `using`, `virtual`, `void`, `volatile`, `while`.

### 4.2 Palabras Clave Contextuales
`add`, `alias`, `allows`, `and`, `args`, `ascending`, `async`, `await`, `by`, `closed`, `descending`, `dynamic`, `equals`, `extension`, `field`, `file`, `from`, `get`, `global`, `group`, `init`, `into`, `join`, `let`, `managed`, `nameof`, `nint`, `not`, `notnull`, `nuint`, `on`, `or`, `orderby`, `partial`, `record`, `remove`, `required`, `safe`, `scoped`, `select`, `set`, `unmanaged`, `value`, `var`, `when`, `where`, `with`, `yield`.
