# Diagnósticos, trampas y pruebas

## Diagnósticos vistos en 4.3.1

| ID | Significado | Qué hacer |
|---|---|---|
| `RMG007` | No se pudo mapear un miembro (p. ej. `Dinero` → `long`) | Método de usuario (estático en proyecciones) o `MapProperty(Use=...)` |
| `RMG012` | Miembro del **destino** sin origen (warning desde 4.0) | `MapProperty`, `MapValue` o `MapperIgnoreTarget` |
| `RMG020` | Miembro del **origen** sin destino (warning desde 4.0) | `MapperIgnoreSource` o mapearlo |
| `RMG037` / `RMG038` | Valor de enum sin equivalente en origen / destino | `MapEnumValue`, `MapperIgnoreSourceValue/TargetValue`, `FallbackValue` |
| `RMG060` | Varios mapeos de usuario para el mismo par | `UserMapping(Default = true)` |
| `RMG066` | Ningún miembro mapeado | Revisar tipos o ignorar a propósito |
| `RMG068` | Método de usuario no *inlineable* en proyección | Una sola expresión, estático, sin grupos de métodos |
| `RMG074` | Varias configuraciones para el mismo destino | Dejar una |
| `RMG083` | Tipo inmutable sin forma de asignar | Constructor o `MapperConstructor` |

Retirados o fusionados en 4.0: `RMG009` (reemplazado por `RMG083` en inmutables), `RMG017`/`RMG027` → `RMG074`, `RMG026` y `RMG028` eliminados.

Severidad en `.editorconfig`:

```editorconfig
[*.cs]
dotnet_diagnostic.RMG012.severity = error
dotnet_diagnostic.RMG020.severity = error
dotnet_diagnostic.RMG037.severity = error
dotnet_diagnostic.RMG038.severity = error
```

Suprimir una regla (`none`, `SuppressMessage` o `#pragma`) es **excepción documentada**, no costumbre. En SICAFIN `TreatWarningsAsErrors=true` ya convierte los avisos en errores.

## Trampas probadas

| Situación | Resultado |
|---|---|
| Carpeta `gen/` dentro del proyecto sin `Compile Remove` | `CS0757` (declaraciones parciales duplicadas) |
| Enum `ByValue` con valor sin equivalente | Cast silencioso a entero indefinido |
| Enum `ByValueCheckDefined` sin equivalente | `ArgumentOutOfRangeException` |
| Origen no anulable recibido `null` | `NullReferenceException` |
| `DateOnly` → `string` sin formato | Cultura actual (`12/6/2026` vs `6/12/2026`) |
| `DateOnly` → `string` con `StringFormat` + `FormatProvider` | `ToString("yyyy-MM-dd", Inv)` |
| `Dinero` ↔ `long` | Método de usuario hacia `long`; hacia `Dinero`, constructor `new Dinero(long)` |
| Propiedad anulable → no anulable | Se asigna solo si `!= null` (por defecto); el destino queda con su valor inicial |
| Método de usuario de instancia en mapper estático | `RMG007` |

## Pruebas

- Mapeos como pruebas de unidad corrientes (xUnit v3): instanciar el mapper, mapear y afirmar **cada** campo; el generado no se prueba.
- Una prueba por enum con todos los valores, incluido el de borde.
- Una prueba por mapeo con `null` y con cultura distinta (`CultureInfo.CurrentCulture = new("en-US")`) cuando haya texto.
- Round-trip `Cuenta → Dto → Cuenta` donde corresponda.
- Compilar con `-warnaserror` es la prueba de que no quedó ningún miembro sin tratar.

## Revisión rápida

- [ ] Versión 4.3.1 y solo API de 4.3.1.
- [ ] Sin `RMG012/020/037/038` pendientes ni suprimidos.
- [ ] Enums por nombre o explícitos; nada de `ByValue` en dominio.
- [ ] Fechas y números con formato e idioma invariantes.
- [ ] Orígenes anulables declarados; sin excepciones de flujo.
- [ ] Dinero/tasas como `long`.
- [ ] `ExcludeAssets="runtime"` sin referencias circulares ni `MapperlyAbstractionsScope`.
- [ ] Código generado leído y mapper probado.
