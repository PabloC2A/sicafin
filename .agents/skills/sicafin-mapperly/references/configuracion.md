# Configuración básica (Mapperly 4.3.1)

## Declarar

```csharp
[Mapper]
public partial class CuentaMapper
{
    public partial CuentaDto ADto(Cuenta origen);
}
```

Estático y de extensión: `public static partial class` con `public static partial CuentaDto ADto(this Cuenta origen);`. Los métodos `partial` privados sirven para configurar sin exponer.

Instalación: `<PackageReference Include="Riok.Mapperly" ExcludeAssets="runtime" PrivateAssets="all" />`. Requiere .NET 5+ o Framework 4.x, C# 9+, Roslyn 4.0+. Para ver lo generado: `EmitCompilerGeneratedFiles=true` y `CompilerGeneratedFilesOutputPath`, **más** `<Compile Remove="gen/**" />`.

## Valores por defecto de `MapperAttribute`

| Opción | Por defecto |
|---|---|
| `PropertyNameMappingStrategy` | `CaseSensitive` (`CaseInsensitive` opcional) |
| `EnumMappingStrategy` | `ByValue` |
| `EnumNamingStrategy` | `MemberName` |
| `EnumMappingIgnoreCase` | `false` |
| `ThrowOnMappingNullMismatch` | `true` |
| `ThrowOnPropertyMappingNullMismatch` | `false` |
| `AllowNullPropertyAssignment` | `true` |
| `UseDeepCloning` | `false` |
| `EnabledConversions` | `All` |
| `UseReferenceHandling` | `false` |
| `IgnoreObsoleteMembersStrategy` | `None` |
| `RequiredMappingStrategy` / `RequiredEnumMappingStrategy` | `Both` |
| `IncludedMembers` / `IncludedConstructors` | `AllAccessible` |
| `PreferParameterlessConstructors` | `true` |
| `AutoUserMappings` | `true` |

`[assembly: MapperDefaults(...)]` fija valores para todos los mappers del ensamblado.

## Propiedades

| Necesidad | Atributo |
|---|---|
| Distinto nombre | `[MapProperty(nameof(Cuenta.Modelo), nameof(CuentaDto.NombreModelo))]` |
| Ruta anidada | `[MapProperty([nameof(A.B), nameof(A.B.Id)], nameof(Dto.BId))]` o `"B.Id"` |
| Todo un sub-objeto | `[MapNestedProperties(nameof(Cuenta.Motor))]` (menor prioridad que lo directo) |
| El objeto origen entero a una propiedad | `[MapPropertyFromSource(nameof(Dto.Original))]` |
| Ignorar | `[MapperIgnoreTarget(nameof(Dto.X))]`, `[MapperIgnoreSource(nameof(Origen.Y))]` (varios por método) |
| Ignorar en la definición | `[MapperIgnore]` sobre la propiedad o sobre un método de conversión |
| Constante | `[MapValue(nameof(Dto.Sistema), "C1")]` |
| Valor generado | `[MapValue(nameof(Dto.Sistema), Use = nameof(ObtenerSistema))]` |
| Método propio | `[MapProperty(..., Use = nameof(Metodo))]` |
| Aplanado | Automático por PascalCase (`Titular.Cedula` → `TitularCedula`), con tope de 256 combinaciones desde 4.0 |
| Desaplanado | **No** es automático: configurar con `MapProperty` |

Los `MapperIgnore*` en otro proyecto necesitan `MapperlyAbstractionsScope=runtime`, que a su vez exige no excluir los activos de runtime.

## Nulos

- `AllowNullPropertyAssignment = false`: ignora los `null` del origen (fusión/actualización parcial). Probado: el generado es `if (c.Nota != null) { target.Nota = c.Nota; }`.
- `ThrowOnPropertyMappingNullMismatch = true`: `ArgumentNullException` si un origen `null` va a un destino no anulable.
- `ThrowOnMappingNullMismatch`: con `false`, un `null` de entrada devuelve `""`/`default`/nueva instancia; con `true` (por defecto) lanza.
- Un origen **no anulable** que llega `null` lanza `NullReferenceException` (probado). Declarar `Cuenta?` si puede llegar nulo.
- Se ignoran en proyecciones `IQueryable` y propiedades `required init`.

## Enumeraciones

| Estrategia | Efecto |
|---|---|
| `ByValue` (defecto) | Cast numérico. **Probado:** `Estado.Nuevo (2)` → `EstadoDto` 2 indefinido, sin error |
| `ByValueCheckDefined` | Cast comprobado; **lanza** `ArgumentOutOfRangeException` (probado) |
| `ByName` | Por nombre; admite `IgnoreCase`, `FallbackValue` y `NamingStrategy` |

```csharp
[MapEnum(EnumMappingStrategy.ByName, FallbackValue = EstadoDto.Inactivo)]
[MapEnumValue(Estado.Nuevo, EstadoDto.Activo)]       // explícito
[MapperIgnoreSourceValue(Estado.Obsoleto)]            // ignorar un valor
public partial EstadoDto A(Estado e);
```

`MapEnumValue` vale también para enum↔string. `FallbackValue` solo con `ByName` y `ByValueCheckDefined`. Los valores no mapeados se avisan con `RMG037` (origen) y `RMG038` (destino).

Estrategias de nombre (a/desde texto): `MemberName`, `CamelCase`, `PascalCase`, `SnakeCase`, `UpperSnakeCase`, `KebabCase`, `UpperKebabCase`, `ComponentModelDescriptionAttribute`, `SerializationEnumMemberAttribute`.

## Texto y cultura

```csharp
[Mapper]
public partial class M
{
    [FormatProvider(Default = true)]
    private IFormatProvider Invariante => CultureInfo.InvariantCulture;

    [MapProperty(nameof(Cuenta.Fecha), nameof(CuentaDto.Fecha), StringFormat = "yyyy-MM-dd")]
    public partial CuentaDto ADto(Cuenta c);   // c.Fecha.ToString("yyyy-MM-dd", Invariante)
}
```

Sin esto, `DateOnly`→`string` genera `ToString()` con la cultura actual. En SICAFIN las fechas persisten como `yyyy-MM-dd` y el UTC como `...Z`: formato explícito siempre.

## Conversiones automáticas (por prioridad)

Asignación directa, `IQueryable`, diccionario, enumerable, `Span`, tupla, `Memory`, cast implícito, `Parse`, constructor, string↔enum, enum↔enum, cast explícito, `ToString`, `ToTarget`, `DateTime`→`DateOnly`/`TimeOnly`, métodos estáticos (`ToX`, `CreateFromX`, `FromX`, `Create`, `CreateFrom`) y nueva instancia. Se limitan con `EnabledConversions = MappingConversionType.All & ~MappingConversionType.ToStringMethod` o se ponen en `None`. Excluir un método candidato: `[MapperIgnore]`.

`MappingConversionType`: `Constructor`, `ImplicitCast`, `ExplicitCast`, `ParseMethod`, `ToStringMethod`, `StringToEnum`, `EnumToString`, `EnumToEnum`, `DateTimeToDateOnly`, `DateTimeToTimeOnly`, `Queryable`, `Enumerable`, `Dictionary`, `Span`, `Memory`, `Tuple`, `EnumUnderlyingType`, `ToTargetMethod`, `StaticConvertMethods`, `All`, `None`. Si se desactiva `ExplicitCast`, desactivar también `EnumUnderlyingType`.

Para endurecer: `EnabledConversions = MappingConversionType.Constructor | MappingConversionType.EnumToEnum` y solo lo necesario.
