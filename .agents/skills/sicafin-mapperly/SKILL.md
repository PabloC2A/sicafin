---
name: sicafin-mapperly
description: "Trigger: Mapperly, [Mapper], mapeo de objetos, DTO, MapProperty, MapEnum, partial mapper, RMG0xx. Escribe y revisa mapeos con Riok.Mapperly 4.3.1 (estable), sin API de la 5.0 preliminar."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Escribe, revisa y depura mapeos con **Riok.Mapperly 4.3.1** (estable, 22-dic-2025; `netstandard2.0`, sin dependencias). Fuentes: https://mapperly.riok.app, https://github.com/riok/mapperly (tag `v4.3.1`: docs y los 31 atributos de `Riok.Mapperly.Abstractions`) y compilación real en .NET 10. Es un generador de código en compilación: sin reflexión ni dependencia en ejecución.

## Hard Rules

- Solo API de **4.3.1**. La rama `next` (5.0.0-next.*) añade cosas que **no existen** en 4.3.1: `[MapperNoInlining]`, `[MappingTargetOriginalValue]`, `QueryableProjectionNullHandling`, `Justification` en los `MapperIgnore*`, varios `IncludeMappingConfiguration` por método, métodos genéricos implementados por el usuario. No usarlas ni proponerlas.
- Declarar `[Mapper] public partial class`/`static partial class` y métodos `partial`; la implementación la genera la compilación. El código generado se ve con `EmitCompilerGeneratedFiles` y **se excluye con `<Compile Remove="gen/**" />`**: si no, falla con `CS0757`.
- Mapeos estrictos por defecto desde 4.0: un miembro sin origen o sin destino es **warning** (`RMG012`, `RMG020`, `RMG037`, `RMG038`). Con `TreatWarningsAsErrors=true` rompe la compilación: resolver cada uno con `[MapProperty]`, `[MapperIgnoreSource]`/`[MapperIgnoreTarget]` o `[MapValue]`, nunca silenciar el diagnóstico.
- Enumeraciones: el valor por defecto es `ByValue`, que es un **cast**; un valor sin equivalente pasa **en silencio** a un entero indefinido. Para enums de dominio usar `[MapEnum(ByName)]` o `ByValueCheckDefined` y valores explícitos (`[MapEnumValue]`), y `RequiredEnumMappingStrategy` estricta.
- Un mapeo no debe lanzar excepciones de flujo (`Resultado<T>`): con origen no anulable un `null` da `NullReferenceException`; `ByValueCheckDefined` lanza `ArgumentOutOfRangeException`. Validar antes, o declarar origen anulable y destino anulable.
- Fechas y números a texto usan la **cultura actual** (`DateOnly` → `'12/6/2026'` en en-US y `'6/12/2026'` en es-EC). Fijar `StringFormat = "yyyy-MM-dd"` y un `[FormatProvider(Default = true)]` invariante.
- Dinero y tasas son `long`; un tipo envoltorio (`Dinero`, `Tasa`) se mapea con un método de usuario o constructor, nunca por `decimal`/`double`.
- Mapperly **no** hace copia profunda por defecto: comparte referencias de colecciones y objetos asignables. Usar `UseDeepCloning = true` solo si se necesita aislamiento.
- Compilar y leer el código generado antes de dar un mapeo por bueno; los diagnósticos solo aparecen al compilar, no al editar.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Cuándo sí/no usar Mapperly, patrones C# 14 (static mappers, patch sin nulos, cultura) y antipatrones | `references/cuando-usar-y-patrones.md` |
| `[Mapper]`, propiedades, ignorar, nulos, enums, cadenas y formato | `references/configuracion.md` |
| Métodos de usuario, constructores, fábricas, destino existente, `IQueryable`, externos, derivados, genéricos, privados | `references/avanzado.md` |
| Diagnósticos `RMG`, `.editorconfig`, trampas probadas, pruebas | `references/diagnosticos-y-pruebas.md` |

## Choques con el repositorio

`Directory.Packages.props` fija `Riok.Mapperly` 4.3.1 y `SICAFIN.Aplicacion` y `SICAFIN.Servicio` lo referencian con `PrivateAssets="all" ExcludeAssets="runtime"`, correcto. Hoy **no hay ningún `[Mapper]`** en `src`. Con `ExcludeAssets="runtime"` no sirven `UseReferenceHandling` ni `MapperlyAbstractionsScope=runtime`. Cambiar la versión exige `packages.lock.json` y `LICENCIAS_TERCEROS.md` (`DEC-88`). `SICAFIN.Dominio` tiene 0 dependencias: los mappers van en `Aplicacion`/`Servicio`, no en `Dominio`.

## Execution Steps

1. Confirmar versión y proyecto destino.
2. Leer la referencia que corresponda.
3. Escribir el mapper, compilar, leer el generado y resolver cada diagnóstico.

## Output Contract

Código del mapper mínimo, los diagnósticos que aparecieron y cómo se resolvieron, y qué se verificó en ejecución.

## References

- `references/cuando-usar-y-patrones.md`
- `references/configuracion.md`
- `references/avanzado.md`
- `references/diagnosticos-y-pruebas.md`
- `.agents/skills/sicafin-clean-architecture/SKILL.md`
