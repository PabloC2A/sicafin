---
name: sicafin-csharp14
description: "Trigger: C# 14, .NET 10, extension members, field, ?.=, asignación condicional, Span, ReadOnlySpan, nameof genérico, lambda modifiers, partial constructor, partial event, operator +=, file-based apps, #:package. Guía de maestría de las 9 características oficiales de C# 14."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "3.0"
---

# C# 14 (.NET 10) — Guía de Maestría, Sintaxis Oficial y Buenas Prácticas

## 1. Propósito y Contrato de Activación

Activar al escribir, refactorizar o revisar código C# sobre **.NET 10 SDK** (donde **C# 14** es la versión predeterminada).
Fuente normativa: [What's new in C# 14 (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-14) y [Compiler breaking changes — .NET 10](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/breaking-changes/compiler%20breaking%20changes%20-%20dotnet%2010).

- C# 14 es el estándar por defecto con `<TargetFramework>net10.0</TargetFramework>`; no fijar `<LangVersion>latest</LangVersion>`.
- No usar características de C# 15 (.NET 11) ni sintaxis obsoleta de versiones anteriores cuando C# 14 ofrece una forma más clara y segura.

---

## 2. Mapa de Decisión: las 9 Características de C# 14 (Cuándo SÍ / Cuándo NO)

| # | Característica C# 14 | Cuándo SÍ usar | Cuándo NO usar / Riesgo |
|---|---|---|---|
| 1 | **Extension members** (`extension(...)`) | Agrupar propiedades, métodos, miembros estáticos y operadores de extensión sobre un tipo existente sin contaminarlo. | Si el tipo es propio y puedes agregar el miembro directamente en la clase/struct (prefiere cohesión nativa). |
| 2 | **Null-conditional assignment** (`?.=`, `?[]=`) | Reemplazar `if (x is not null) x.Prop = Expr();` cuando el lado derecho solo debe evaluarse si `x` no es `null`. | Prohibido con `++` / `--`. No usarlo para silenciar `null` que en realidad viola un invariante de dominio. |
| 3 | **`nameof` con genéricos sin cerrar** (`nameof(List<>)`) | Logging, diagnósticos, mensajes de error o atributos sobre tipos genéricos abiertos sin inventar un argumento ficticio (`List<int>`). | No confundir con `typeof(List<>).FullName` cuando necesitas el nombre calificado con espacio de nombres o aridad (`List`1`). |
| 4 | **Conversiones implícitas `Span<T>` / `ReadOnlySpan<T>`** | Pasar `T[]` o `string` directo a APIs basadas en `ReadOnlySpan<T>` / `Span<T>`, usar `Span` como receptor de extensiones y mejorar inferencia genérica sin asignaciones. | **Breaking change:** puede cambiar la resolución de sobrecargas (ej. `Enumerable.Reverse` vs `MemoryExtensions.Reverse`, o `T[]` eligiendo una sobrecarga `ReadOnlySpan<T>`). Verificar pruebas y llamadas con `Expression<Func<...>>`. |
| 5 | **Modificadores en parámetros lambda simples** | Lambdas con `out`, `ref`, `in`, `scoped` o `ref readonly` donde el tipo del delegado ya es conocido (`(text, out n) => int.TryParse(text, out n)`). | `params` sigue exigiendo tipos explícitos en todos los parámetros de la lambda. |
| 6 | **Propiedades respaldadas por `field`** | Validación, normalización, inicialización perezosa (`??=`) o `OnPropertyChanged` cuando el respaldo solo pertenece a esa propiedad. | Si otros métodos de la clase necesitan leer/escribir el campo directamente; o si ya existe un miembro llamado `field` (desambiguar con `@field` o `this.field`, o renombrarlo). |
| 7 | **`partial` constructors y `partial` events** | Código con *source generators* (MVVM, DI, interop, serialización) donde el generador y el desarrollador comparten inicialización o eventos sin *boilerplate*. | No dividir constructores/eventos en código manual sin generadores: solo fragmenta la lectura. |
| 8 | **Operadores de asignación compuesta definidos por el usuario** (`void operator +=`) | Tipos mutables de alto rendimiento (buffers, acumuladores, vectores, matrices) para mutar *in-place* sin asignaciones temporales. | **Nunca** en tipos inmutables (`record`, `readonly record struct`, objetos de valor financieros como `Dinero`/`Tasa`): ahí sigue usando operadores binarios puros (`+`, `-`). |
| 9 | **Directivas de preprocesador para *File-based apps*** (`#:package`, `#:sdk`, `#:property`, `#:project`) | Utilidades sueltas, scripts CLI y prototipos ejecutados con `dotnet run herramienta.cs` sin `.csproj`. | **Nunca** dentro de soluciones multi-proyecto (`.slnx`/`.sln`) con gestión centralizada de paquetes (`Directory.Packages.props` y `packages.lock.json`). |

---

## 3. Catálogo Técnico de las 9 Características (Patrones y Antipatrones)

### 3.1 Extension Members (`extension(...)`)

Permite declarar **propiedades de extensión**, **métodos de extensión**, **miembros estáticos** y **operadores** agrupados por receptor dentro de una clase `static`.

```csharp
public static class SecuenciaExtensiones
{
    // Bloque de instancia: el receptor tiene nombre ("origen")
    extension<T>(IEnumerable<T> origen)
    {
        // Propiedad de extensión de instancia: lista.EstaVacia
        public bool EstaVacia => !origen.Any();

        // Método de extensión de instancia: lista.FiltrarNoNulos()
        public IEnumerable<T> FiltrarNoNulos() => origen.Where(x => x is not null);
    }

    // Bloque estático: solo tipo receptor (sin nombre de parámetro)
    extension<T>(IEnumerable<T>)
    {
        // Propiedad estática de extensión: IEnumerable<int>.Identidad
        public static IEnumerable<T> Identidad => [];

        // Método estático de extensión: IEnumerable<int>.Combinar(a, b)
        public static IEnumerable<T> Combinar(IEnumerable<T> primero, IEnumerable<T> segundo) =>
            [.. primero, .. segundo];

        // Operador estático de extensión: secuenciaA + secuenciaB
        public static IEnumerable<T> operator +(IEnumerable<T> izquierda, IEnumerable<T> derecha) =>
            izquierda.Concat(derecha);
    }
}
```

- **Bien:** agrupar múltiples extensiones del mismo tipo bajo un único bloque `extension(...)` y usar propiedades de extensión para consultas O(1) sin efectos secundarios.
- **Mal:** ocultar operaciones costosas o con I/O detrás de una propiedad de extensión (para I/O o cálculos pesados usa un método async explícito).

---

### 3.2 Null-Conditional Assignment (`?.=` y `?[]=`)

Permite usar `?.` y `?[]` en el lado izquierdo de `=` y asignaciones compuestas (`+=`, `-=`, etc.). **El lado derecho solo se evalúa si el receptor no es `null`.**

```csharp
// Bien (C# 14): corto-circuita CalcularResumen() si cliente es null
cliente?.UltimoResumen = CalcularResumen();
cache?[clave] += delta;

// Mal (antes de C# 14): boilerplate innecesario
if (cliente is not null)
{
    cliente.UltimoResumen = CalcularResumen();
}

// Inválido en C# 14: ++ y -- NO están permitidos con ?.
// contador?.Valor++; // Error de compilación
```

---

### 3.3 `nameof` con Tipos Genéricos Sin Cerrar

Evalúa el nombre simple del tipo genérico sin requerir un argumento de tipo ficticio.

```csharp
// Bien (C# 14)
var nombreLista = nameof(List<>);         // "List"
var nombreMapa = nameof(Dictionary<,>);   // "Dictionary"

// Antes de C# 14 (ruido innecesario con tipos dummy)
var nombreAntiguo = nameof(List<object>); // "List"
```

---

### 3.4 Conversiones Implícitas para `Span<T>` y `ReadOnlySpan<T>`

C# 14 reconoce de primera clase las conversiones implícitas entre `T[]`, `Span<T>` y `ReadOnlySpan<T>`, permitiendo usarlos como receptores de métodos/miembros de extensión y participar en inferencia genérica.

```csharp
public static class TextoSpanExtensiones
{
    extension(ReadOnlySpan<char> texto)
    {
        public bool EmpiezaConPrefijo(ReadOnlySpan<char> prefijo) =>
            texto.StartsWith(prefijo, StringComparison.Ordinal);
    }
}

// Un string o char[] ahora convierte implícitamente al receptor ReadOnlySpan<char>
bool ok = "E-SEG-PERMISO".EmpiezaConPrefijo("E-SEG-");

// T[] convierte implícitamente a Span<T> / ReadOnlySpan<T> en inferencia genérica
int[] datos = [1, 2, 3];
ReadOnlySpan<int> vista = datos;
```

- **Atención (Breaking change en .NET 10):** con `T[]`, llamadas como `array.Reverse()` ahora pueden resolver `MemoryExtensions.Reverse<T>(Span<T>)` (que muta *in-place* y devuelve `void`) en lugar de `Enumerable.Reverse<T>(IEnumerable<T>)` (que devuelve una secuencia nueva). Cuando quieras la versión LINQ sin mutar el arreglo, usa `Enumerable.Reverse(array)` o `array.AsEnumerable().Reverse()`.

---

### 3.5 Modificadores en Parámetros Lambda Simples

Permite usar `scoped`, `ref`, `in`, `out` y `ref readonly` en lambdas sin repetir el tipo de cada parámetro cuando el tipo de delegado ya es inferible.

```csharp
delegate bool IntentarConvertir<T>(string texto, out T valor);

// Bien (C# 14): modificador sin repetir tipos explícitos
IntentarConvertir<int> parsearEntero = (texto, out valor) => int.TryParse(texto, out valor);

// Excepción: params sigue exigiendo tipos explícitos
Func<int[], int> sumar = (params int[] numeros) => numeros.Sum();
```

---

### 3.6 Propiedades Respaldadas por `field`

La palabra clave contextual `field` accede al campo de respaldo sintetizado por el compilador sin declararlo manualmente.

```csharp
public sealed class ConfiguracionCanal
{
    // Validación en init/set sin declarar campo privado _direccion
    public string Direccion
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("La dirección es obligatoria.", nameof(value))
            : value.Trim();
    } = "https://localhost:5443";

    // Inicialización perezosa
    public Uri UriBase => field ??= new Uri(Direccion);

    // Notificación de cambio (MVVM manual cuando no aplica [ObservableProperty])
    public string Titulo
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            NotificarCambio(nameof(Titulo));
        }
    } = string.Empty;
}
```

- **Breaking change:** si una clase ya tenía un campo/miembro llamado `field`, dentro de un accesor `field` ahora apunta al respaldo de la propiedad; usa `this.field` o `@field` (o renombra el miembro existente).
- **Cuándo mantener campo explícito:** si otro método de la clase necesita leer o mutar ese campo fuera de la propiedad.

---

### 3.7 Constructores y Eventos `partial`

Complementan `partial` methods y `partial` properties (C# 13) para habilitar *source generators* limpios.

```csharp
// Parte 1: declaración definitoria (sin cuerpo ni inicializador)
public partial class VentanaPrincipal
{
    public partial VentanaPrincipal(string titulo);
    public partial event EventHandler? Cargada;
}

// Parte 2: declaración de implementación (puede generarse por Source Generator)
public partial class VentanaPrincipal
{
    private EventHandler? _cargada;

    // Solo la implementación puede llevar : this(...) o : base(...)
    public partial VentanaPrincipal(string titulo) : this()
    {
        Titulo = titulo;
    }

    // El evento partial DEBE implementar explícitamente add y remove
    public partial event EventHandler? Cargada
    {
        add => _cargada += value;
        remove => _cargada -= value;
    }
}
```

- Reglas duras: exactamente **una** declaración definitoria y **una** de implementación; solo una declaración parcial del tipo puede tener *primary constructor*.

---

### 3.8 Operadores de Asignación Compuesta Definidos por el Usuario (`void operator +=`)

Permiten mutar la instancia *in-place* en lugar de desazucarar `x += y` a `x = x + y` (evitando asignaciones temporales). También aplica a `++` / `--` de instancia (`public void operator ++()`).

```csharp
public sealed class AcumuladorBuffer
{
    private readonly List<byte> _bytes = [];

    // C# 14: mutación in-place sin crear un nuevo AcumuladorBuffer
    public void operator +=(ReadOnlySpan<byte> fragmento)
    {
        _bytes.AddRange(fragmento);
    }

    public ReadOnlySpan<byte> ComoSpan() =>
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_bytes);
}
```

- **Regla crítica:** definir `operator +=` **NO** define `operator +`; si necesitas `c = a + b`, declara también el operador binario estático.
- **Antipatrón:** NO implementar `void operator +=` en *value objects* inmutables (`readonly record struct`, dinero, tasas, fechas) — la mutación in-place rompe la semántica de inmutabilidad.

---

### 3.9 Directivas de Preprocesador para *File-Based Apps*

Permiten ejecutar un único archivo `.cs` con `dotnet run script.cs` sin crear `.csproj`:

```csharp
#!/usr/bin/env dotnet
#:sdk Microsoft.NET.Sdk
#:property TargetFramework=net10.0
#:property PublishAot=false
#:package Spectre.Console@0.49.1
#:project ../Herramientas/Herramientas.csproj
#:include Utilidades.cs

Console.WriteLine("Script ejecutable en .NET 10 / C# 14");
```

- **Cuándo SÍ:** scripts operativos locales, verificadores rápidos o prototipos de un archivo.
- **Cuándo NO:** nunca dentro de proyectos compilados por `.slnx` / `.csproj` sujetos a `Directory.Packages.props` y `packages.lock.json` (`DEC-88`).

---

## 4. Checklist de Verificación al Revisar Código C# 14

1. Confirmar que no existen campos privados huérfanos que solo respaldan una propiedad (simplificar con `field`).
2. Confirmar que los `if (x is not null) x.Prop = ...;` triviales usan `?.=` cuando no enmascaran errores de dominio.
3. Revisar llamadas a `.Reverse()` u otras sobrecargas sobre `T[]` por el cambio de resolución implícita a `Span<T>`.
4. Confirmar que `void operator +=` solo se usa en tipos explícitamente mutables y nunca en *value objects* inmutables.
5. Compilar con `-warnaserror` y verificar pruebas unitarias después de cada refactorización.
