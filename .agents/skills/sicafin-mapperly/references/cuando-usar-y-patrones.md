# Cuándo usar Riok.Mapperly 4.3.1, dónde NO y patrones de valor (C# 14)

Guía agnóstica para decidir cuándo Mapperly aporta valor real frente al mapeo manual y cómo escribir mappers idiomáticos en **.NET 10 / C# 14** con **Riok.Mapperly 4.3.1** (cero APIs obsoletas y cero APIs preliminares de 5.0).

## 1. Dónde SÍ conviene usar Mapperly

- **Fronteras con muchos DTOs/contratos repetitivos** (Dominio ↔ Aplicación ↔ Protobuf/HTTP/ViewModels): elimina cientos de líneas de asignación mecánica con **cero reflexión y cero sobrecarga en ejecución** (código C# puro generado al compilar).
- **Seguridad en compilación con `TreatWarningsAsErrors=true`**: cuando agregás o renombrás una propiedad en un modelo, los diagnósticos `RMG012`/`RMG020` rompen la compilación al instante en lugar de dejar campos en `null`/`0` en producción.
- **Compatibilidad total con AOT nativo y trimming**: al ser *source generator*, no depende de `Reflection.Emit` ni expresiones dinámicas.
- **Proyecciones `IQueryable<T>`** (cuando usás EF Core): genera árboles de expresión (`Expression<Func<T, TDto>>`) traducibles a SQL en tiempo de compilación.

## 2. Dónde NO conviene usar Mapperly

- **Mapeos triviales de 2–4 propiedades o con lógica de negocio compleja**: si un mapeo exige validaciones que retornan `Resultado<T>`, consultas externas o cálculos condicionales, un método estático explícito en C# es más claro y seguro.
- **Objetos de dominio que solo deben construirse vía fábrica con invariantes** (`Crear(...)` retornando `Resultado<T>`): Mapperly no modela flujos funcionales de error; usalo para proyectar **desde** el dominio hacia DTOs/Protobuf o entre DTOs ya validados.
- **Grafos con ciclos sin runtime de abstracciones**: `UseReferenceHandling = true` requiere los tipos de runtime de `Riok.Mapperly.Abstractions` (incompatibles con `ExcludeAssets="runtime"`).

## 3. Patrones de alto valor en C# 14

### Mapper estático con métodos de usuario para tipos de valor y formato invariante
```csharp
using System.Globalization;
using Riok.Mapperly.Abstractions;

[Mapper(
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    RequiredMappingStrategy = RequiredMappingStrategy.Both,
    RequiredEnumMappingStrategy = RequiredMappingStrategy.Both)]
public static partial class PedidoMapper
{
    [MapProperty(nameof(Pedido.Cliente.Nombre), nameof(PedidoDto.NombreCliente))]
    [MapProperty(nameof(Pedido.Fecha), nameof(PedidoDto.FechaIso), StringFormat = "yyyy-MM-dd")]
    public static partial PedidoDto ADto(this Pedido origen);

    [FormatProvider(Default = true)]
    private static readonly IFormatProvider CulturaInvariante = CultureInfo.InvariantCulture;

    // Método de usuario descubierto automáticamente para convertir Money -> long
    private static long MapearCentavos(Money monto) => monto.Centavos;
}
```

### Actualización parcial (*patch*) ignorando nulos del origen
```csharp
[Mapper(AllowNullPropertyAssignment = false)]
public static partial class ActualizacionPerfilMapper
{
    public static partial void AplicarCambios(ActualizarPerfilDto origen, [MappingTarget] Perfil destino);
}
```

### Diagnósticos estrictos en lugar de supresión
- Resolver `RMG012`/`RMG020` con `[MapProperty]`, `[MapperIgnoreSource]` o `[MapperIgnoreTarget]` en el método exacto — **nunca** bajar la severidad globalmente ni usar `#pragma warning disable`.

## 4. Antipatrones y límites de versión 4.3.1

- **No mezclar APIs de 5.0-next**: `[MapperNoInlining]`, `[MappingTargetOriginalValue]`, `QueryableProjectionNullHandling` y `Justification` en `MapperIgnore*` **no existen** en 4.3.1.
- **No dejar `EnumMappingStrategy.ByValue` por defecto en contratos públicos**: hace un cast silencioso a enteros indefinidos; preferir `ByName` o `ByValueCheckDefined` con `[MapEnumValue]`.
- **No olvidar `StringFormat` + `[FormatProvider(Default = true)]`**: sin ellos, `DateOnly`/números usan la cultura del SO.
- **No asumir copia profunda**: Mapperly reutiliza referencias de colecciones asignables salvo `UseDeepCloning = true`.
