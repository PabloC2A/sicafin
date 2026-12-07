# Mapeos avanzados (Mapperly 4.3.1)

## Métodos implementados por el usuario

Un método con cuerpo dentro del mapper se usa solo cuando Mapperly necesita ese par de tipos. Los tipos deben coincidir **exactamente**, incluida la nulabilidad.

```csharp
[Mapper]
public partial class CuentaMapper
{
    public partial CuentaDto ADto(Cuenta c);
    private long ADinero(Dinero d) => d.Centavos;     // usado para Dinero -> long (probado)
}
```

| Necesidad | Cómo |
|---|---|
| Solo los marcados | `[Mapper(AutoUserMappings = false)]` + `[UserMapping]` en cada uno |
| Excluir uno | `[UserMapping(Ignore = true)]` |
| Cuál gana si hay varios | `[UserMapping(Default = true)]`; sin él, `RMG060` |
| Antes/después de mapear | Envolver el `partial` privado en un método público `[UserMapping(Default = true)]` |
| Nombre propio | `[NamedMapping("Nombre")]` y `Use = "Nombre"` |

## Constructores y `record`

Orden de elección: constructor con `[MapperConstructor]`; luego, con `PreferParameterlessConstructors = true` (defecto), el sin parámetros y después los de más parámetros; el primero que permita mapear todos. Los parámetros se emparejan sin distinguir mayúsculas. Probado: un `record CuentaRec(Guid Id, string Nombre)` genera `new CuentaRec(c.Id, c.Nombre)`.

Para un parámetro con otro nombre: `[MapProperty(nameof(Origen.NombreModelo), "model")]` (cadena literal si el parámetro no coincide con una propiedad).

## Fábricas de objetos

```csharp
[ObjectFactory] private CuentaDto Crear() => CuentaDto.Nueva();
```

Firmas admitidas: `T Crear()`, `T Crear(Origen o)`, `T Crear<S>(S o)`, `T Crear<T>()`, `TTarget Crear<TSource,TTarget>(TSource o)`. Con una fábrica **no** se mapean propiedades `init` ni parámetros de constructor.

## Destino existente

```csharp
public partial void Actualizar(CuentaDto origen, [MappingTarget] Cuenta destino);
```

Con `AllowNullPropertyAssignment = false` ignora los `null` del origen: útil para actualizaciones parciales. Con `this` y `[MappingTarget]` se vuelve método de extensión. Probado con `[MappingTarget]` en el segundo parámetro; sin el atributo, la documentación indica el destino como segundo parámetro de un método `void`.

## Parámetros adicionales

`partial CuentaDto Mapear(Cuenta c, string nombre)`: el parámetro se empareja por nombre sin distinguir mayúsculas (prioridad menor que `MapProperty`, mayor que la coincidencia por nombre). Límites: no pasa a mapeos anidados, no puede ser el mapeo por defecto, y no vale en genéricos ni derivados.

## `IQueryable<T>` (EF Core y similares)

```csharp
[Mapper]
public static partial class CuentaProyeccion
{
    public static partial IQueryable<CuentaDto> Proyectar(this IQueryable<Cuenta> q);
    private static long ADinero(Dinero d) => d.Centavos;   // estático y de una sola expresión
}
```

Usa `Expression<T>`: no aplica fábricas ni referencias, `AllowNullPropertyAssignment` ni `ThrowOnPropertyMappingNullMismatch`, no admite `ByName` ni clonado profundo. Los métodos de usuario se *inlinean* solo si son de una expresión; si no, `RMG068`. **Probado:** un método de usuario de instancia no sirve en un mapper estático (`RMG007`); declararlo `static`. SICAFIN no usa EF Core: usarlo solo con `IQueryable` real.

## Mappers externos

- `[UseStaticMapper(typeof(OtroMapper))]` para métodos estáticos.
- `[UseMapper] private readonly OtroMapper _otro = new();` para instancias; la inicialización es del usuario.
- Referencia a un método por ruta: `Use = nameof(@PrecioMapper.Mapear)` o cadena con tipo completo.
- Reutilizar configuración: `[IncludeMappingConfiguration(nameof(OtroMetodo))]` (**uno** por método en 4.3.1). Incluye `MapProperty`, `MapPropertyFromSource`, `MapperIgnoreTarget/Source`, `MapperIgnoreObsoleteMembers`, `MapperRequiredMapping`, `MapValue` y `MapDerivedType`.

## Tipos derivados e interfaces

```csharp
[MapDerivedType<Banano, BananoDto>]            // C# 11 o superior
[MapDerivedType(typeof(Manzana), typeof(ManzanaDto))]
public static partial FrutaDto Mapear(Fruta f);
```

Genera un `switch` por tipo y lanza `ArgumentException` si llega uno desconocido: tratarlo como error de programación, no de usuario.

## Genéricos y tipo en ejecución

`partial TTarget Mapear<TTarget>(Fruta f)` y `partial object Mapear(object o, Type destino)` se resuelven con los mapeos definidos en el mismo mapper; una combinación desconocida lanza `ArgumentException`. Los métodos genéricos **escritos a mano** son de la 5.0 preliminar: no existen en 4.3.1.

## Miembros privados

`IncludedMembers = MemberVisibility.All` / `IncludedConstructors = MemberVisibility.All` usan `UnsafeAccessor` (.NET 8+, sin reflexión). En SICAFIN evitarlo: rompe el encapsulamiento del dominio.

## Referencias circulares

`UseReferenceHandling = true` (reutiliza la instancia de destino por instancia de origen) y `[ReferenceHandler] IReferenceHandler` como parámetro. Necesita los activos de runtime: **incompatible** con `ExcludeAssets="runtime"`; si no, `FileNotFoundException` con `Riok.Mapperly.Abstractions`.
