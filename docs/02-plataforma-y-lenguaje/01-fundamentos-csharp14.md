# 02.1 — Fundamentos de C# 14, Precisión Financiera y Control de Flujo

Este documento detalla las directrices del lenguaje C# 14 para variables, tipos primitivos, precisión matemática en operaciones financieras, sentencias de control de flujo, métodos y excepciones.

---

## 1. Variables, Tipos de Datos Primitivos y Literales

### 1.1 Declaración y Ámbito de Variables
Las variables deben declararse lo más cerca posible de su primer uso, acotando su ciclo de vida al bloque léxico mínimo necesario (`{ ... }`):

```csharp
// Declaración con inicialización inmediata
decimal montoDeposito = 150.50m;
int cuotasPactadas = 24;
```

### 1.2 Tipos Numéricos Integrales
C# ofrece una familia completa de enteros con y sin signo. La elección del tipo responde al dominio de los datos:

| Tipo | Tamaño | Rango | Uso en SICAFIN |
| :--- | :--- | :--- | :--- |
| `byte` / `sbyte` | 8 bits | `0` a `255` / `-128` a `127` | Búferes binarios, hashes criptográficos, salts (16 bytes). |
| `short` / `ushort` | 16 bits | `-32,768` a `32,767` / `0` a `65,535` | Años contables, códigos de sucursal cortos, puertos de red. |
| `int` / `uint` | 32 bits | `~ -2.14` a `~ 2.14 mil millones` | **Tipo entero por defecto**: días de gracia, plazos en meses, número de cuotas, paginación. |
| `long` / `ulong` | 64 bits | `~ -9.22` a `~ 9.22 trillones` | Secuenciales globales de transacciones, contadores de auditoría masiva. |
| `nint` / `nuint` | Nativo | Dependiente de arquitectura (64 bits) | Punteros nativos e interoperabilidad SQLite nativa. |

Formatos de literales y separadores:
```csharp
int decimalLiteral = 1_000_000;          // Separador de millares '_' para legibilidad
int hexLiteral = 0x00FF_A5C0;            // Prefijo 0x para hexadecimal
int binaryLiteral = 0b_0001_0010_1100;   // Prefijo 0b para binario
```

### 1.3 Tipos de Coma Flotante y Precisión Financiera

> [!CAUTION]
> **REGLA SAGRADA DE ARQUITECTURA FINANCIERA**:
> Queda **TERMINANTEMENTE PROHIBIDO** el uso de `float` o `double` para cálculos monetarios, saldos de cuentas, liquidación de intereses, comisiones, impuestos o amortizaciones.
> `float` y `double` implementan la norma IEEE 754 de coma flotante binaria, la cual introduce errores de redondeo por representación fraccionaria inexacta (ejemplo: `0.1 + 0.2 != 0.3`).
> En SICAFIN, **TODO** valor dinerario debe utilizar estrictamente el tipo `decimal` (128 bits en base 10 con 28-29 dígitos de precisión exacta) y el redondeo HALF_EVEN de Fineract (`MidpointRounding.ToEven`), que se aplica siempre con `Redondeo.ADosDecimales` y no se elige a mano en cada cálculo.

```csharp
// CORRECTO: Precisión monetaria exacta en base 10
decimal saldoAhorro = 1250.75m;
decimal tasaInteres = 0.125m; // 12.5%

// PROHIBIDO para finanzas (solo permitido para cálculos gráficos en UI o telemetría):
double factorEscala = 1.25d;
float opacidadGrafico = 0.85f;
```

### 1.4 Cadenas de Texto (`string`)
`string` es un tipo por referencia inmutable. Para optimizar memoria y legibilidad:
- Usar **interpolación de cadenas** `$"{valor}"` en lugar de concatenación con `+` o `string.Format`.
- Usar **literales verbatim** `@"..."` para rutas de archivo o expresiones regulares.
- Para validaciones de vacío o espacios en blanco, invocar `string.IsNullOrWhiteSpace(str)`.
- Para comparaciones insensibles a mayúsculas/minúsculas, utilizar siempre `StringComparison.OrdinalIgnoreCase` o `StringComparison.Ordinal` para evitar inconsistencias por cultura regional del sistema operativo.

```csharp
string codigoSucursal = "SUC-01";
int secuencial = 42;
string numeroCliente = $"{codigoSucursal}-{secuencial:D6}"; // "SUC-01-000042"

string rutaAlmacen = @"C:\sicafin\datos\contabilidad.db";

bool esMismoCodigo = string.Equals(codigo1, codigo2, StringComparison.OrdinalIgnoreCase);
```

### 1.5 Cadenas sin Formato (Raw String Literals)
Se delimitan con un mínimo de tres comillas dobles `"""..."""` para evitar secuencias de escape:

```csharp
// JSON institucional sin necesidad de escapar comillas:
string jsonConfig = """
{
    "Moneda": "USD",
    "Decimales": 2,
    "CalculoInteres": "Frances360"
}
""";

// SQL nativo para consultas de infraestructura:
string querySql = """
SELECT c.Id, c.Nombres, c.Apellidos, c.SaldoTotal
FROM Clientes c
WHERE c.Estado = 'Activo'
ORDER BY c.Apellidos ASC
""";
```

### 1.6 Inferencia de Tipos con `var`
- **USAR `var`**: Cuando el tipo resultante es evidente a la derecha de la asignación (ej. constructores con `new`, llamadas a métodos de fábrica explícitos o casts directos).
- **NO USAR `var`**: Cuando oscurece tipos primitivos (`int`, `decimal`, `bool`) o cuando el retorno de un método complejo no aclara el tipo a simple vista.

```csharp
// Permitido y recomendado (tipo evidente):
var cliente = new Cliente(id, "Carlos", "Mora");
var turnos = new List<TurnoCaja>();
var nuevoId = Guid.CreateVersion7();

// No recomendado (tipo no evidente a simple vista):
Resultado<Guid> resultado = await mediador.Send(comando, ct); // Mejor que 'var resultado'
decimal totalCalculado = calculadora.ObtenerSaldo();          // Mejor que 'var totalCalculado'
```

---

## 2. Control de Flujo

### 2.1 Cláusulas de Guarda con `if` (Fail-Fast)
Para evitar el anidamiento profundo (*Arrow Anti-Pattern*), validar condiciones previas al inicio del bloque y retornar tempranamente:

```csharp
public Resultado<Guid> Ejecutar(AprobarCredito comando)
{
    // Cláusulas de guarda tempranas
    if (comando.CreditoId == Guid.Empty)
        return DomainError.Validation("El ID del crédito es obligatorio.");

    if (string.IsNullOrWhiteSpace(comando.UsuarioId))
        return DomainError.Validation("El usuario aprobador es obligatorio.");

    // Flujo principal plano y limpio
    ...
}
```

### 2.2 Expresiones `switch` Modernas y Pattern Matching
Reemplazar sentencias `switch` imperativas por expresiones funcionales con coincidencia de patrones relacionales, lógicos y de propiedades:

```csharp
// Expresión switch con patrones relacionales y lógicos combinados:
decimal ObtenerTasaRiesgo(int diasMora) => diasMora switch
{
    0 => 0.00m,
    > 0 and <= 30 => 0.02m,
    > 30 and <= 90 => 0.05m,
    > 90 and <= 180 => 0.15m,
    _ => 0.30m // Caso por defecto (descarte)
};

// Pattern matching sobre tipos y propiedades:
string DescribirEstado(Transaccion tx) => tx switch
{
    { EsReversada: true } => "Transacción ANULADA",
    { Monto: > 10000m, RequiereUAFE: true } => "Transacción SUJETA A REPORTE UAFE",
    { Estado: EstadoTx.Confirmada } => "Transacción LIQUIDADA",
    _ => "Transacción PENDIENTE"
};
```

---

## 3. Funciones, Métodos y Parámetros

### 3.1 Miembros con Expresión de Cuerpo (Expression-Bodied Members)
Para métodos, propiedades y constructores de una sola sentencia, utilizar la sintaxis flecha `=>`:

```csharp
public decimal CalcularInteresSimple(decimal capital, decimal tasaAnual, int dias) =>
    Redondeo.ADosDecimales(capital * tasaAnual * dias / 360m);
```

### 3.2 Modificadores de Parámetros (`in`, `out`, `ref`)
- `in`: Pasa el argumento por referencia de solo lectura. Ideal para estructuras grandes evitando copias en memoria.
- `out`: Pasa el argumento por referencia como canal de salida. El método llamado está obligado a asignarle un valor antes de retornar.
- `ref`: Pasa el argumento por referencia bidireccional (debe estar inicializado antes de la llamada).

### 3.3 Parámetros Colección Modernos (`params ReadOnlySpan<T>`)
En C# 13/14, el modificador `params` admite `ReadOnlySpan<T>` e `IEnumerable<T>`, eliminando asignaciones innecesarias de arrays en el heap:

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

// Llamada con cero asignaciones en el heap:
decimal total = SumarMontos(10.50m, 20.00m, 35.25m);
```

---

## 4. Fechas, Horas e Intervalos Temporales

| Tipo | Propósito | Regla de Uso en SICAFIN |
| :--- | :--- | :--- |
| `DateTimeOffset` | Punto exacto en la línea temporal con offset UTC. | Marcas de auditoría técnica (`CreadoEl`, `ModificadoEl`) y logs. |
| `DateOnly` | Fecha civil sin componente horario (año, mes, día). | **OBLIGATORIO** para fechas de nacimiento, vencimiento de cuotas, feriados bancarios y cierres contables. |
| `TimeOnly` | Hora civil del día sin fecha asociada. | Horarios de apertura/cierre de turnos de ventanilla y cronogramas. |
| `TimeSpan` | Duración o intervalo de tiempo. | Lapsos de gracia, timeouts de conexión y expiraciones. |

---

## 5. Manejo Robusto de Excepciones

```csharp
try
{
    await conexion.AbrirAsync(ct);
    await transaccion.EjecutarAsync(ct);
}
catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // Filtro de excepción (when)
{
    logger.LogError(ex, "Violación de restricción de unicidad en base de datos.");
    return DomainError.Conflict("El registro ya existe en el sistema.");
}
catch (Exception ex)
{
    logger.LogCritical(ex, "Error imprevisto en operación financiera.");
    throw; // Preserva íntegramente la pila de llamadas original
}
finally
{
    await conexion.CerrarAsync();
}
```

> [!WARNING]
> **RE-LANZAMIENTO DE EXCEPCIONES**:
> Utilizar siempre `throw;` solitario.
> **PROHIBIDO** hacer `throw ex;`, ya que reinicia el Stack Trace y destruye el origen exacto del fallo en producción.
