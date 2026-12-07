# Cuándo usar FsCheck, patrones de valor y antipatrones

Guía de criterio de ingeniería para decidir **dónde FsCheck aporta valor real**, **dónde no conviene usarlo** y **cómo formular propiedades que encuentran bugs reales**.

## 1. Dónde SÍ conviene usar FsCheck (alto retorno)

- **Codecs, parsers, formateadores y serializadores**: JSON/XML/CSV/Protobuf, codificación Base64/Hex, mapeos bidireccionales, compresión.
- **Aritmética y cálculos numéricos/financieros**: redondeos, prorrateos, intereses, conversión de unidades, aritmética entera exacta sin desbordamiento silencioso.
- **Reglas de negocio y validadores puros**: políticas de descuento, límites, permisos, rangos de fechas (`DateOnly`/`TimeOnly`), clasificadores.
- **Estructuras de datos, colecciones y algoritmos**: ordenamiento, búsqueda, cachés, colas, árboles, grafos, particionamiento.
- **Optimizaciones y refactorizaciones**: comparar una implementación rápida/compleja contra una versión ingenua pero obviamente correcta (oráculo).
- **Objetos y servicios con estado**: colas, reservas, cuentas, máquinas de estado donde el orden de las operaciones importa (`FsCheck.Experimental.Machine<TActual, TModel>`).

## 2. Dónde NO conviene usar FsCheck (bajo retorno o contraproducente)

- **Lógica con I/O lento, red, disco o UI por cada caso**: ejecutar 100 iteraciones levantando bases de datos, servidores HTTP o ventanas vuelve la suite lenta e inestable. Si necesitás probar persistencia/estado, separá la lógica pura o usá `MaxTest` muy acotado (10–20) con un modelo en memoria.
- **Contratos puntuales de un solo camino o DTOs triviales**: verificar que una constante tiene un valor o que una propiedad copia un campo se prueba mejor y más legible con `[Fact]`/`[Theory]`.
- **Requisitos con valores exactos fijados por especificación externa**: tablas fijas de códigos de error o ejemplos normativos concretos deben quedar como `[Theory]`/`[InlineData]` (documentación viva), no esconderse tras entradas aleatorias.
- **Cuando no podés expresar la propiedad sin copiar la implementación**: si el test termina siendo `Assert.Equal(Calcular(x), MismaFormula(x))`, estás escribiendo una tautología sin valor.

## 3. Los 7 patrones de propiedades que sacan valor real

1. **Ida y vuelta (*Round-trip*)**: `Decode(Encode(x)) == x` o `Parse(Format(x)) == x`. Encuentra problemas de escape, cultura, truncamiento y bordes de Unicode/fechas.
2. **Invariantes que nunca cambian**: propiedades que se conservan tras cualquier transformación:
   - Conservación: la suma de cuotas o partes siempre iguala el total (`partes.Sum() == total`).
   - Límites: el saldo nunca es negativo; el porcentaje resultante está en `[0, 100]`.
   - Tamaño/cardinalidad: `Ordenar(xs).Length == xs.Length` y contiene exactamente los mismos elementos.
3. **Idempotencia**: aplicar la operación dos veces equivale a aplicarla una vez: `f(f(x)) == f(x)` (normalización de texto, deduplicación, ordenamiento, comandos idempotentes).
4. **Propiedades algebraicas**: conmutatividad (`a + b == b + a`), asociatividad, elemento neutro (`x + 0 == x`), simetría (`round(-x) == -round(x)`), invertibilidad (`(a + b) - b == a`).
5. **Oráculo / Modelo de referencia (*Test Oracle*)**: comparar una implementación optimizada o compleja contra una implementación trivial y lenta (`MiSortRapido(xs) == xs.OrderBy(x => x)`).
6. **Relaciones metamórficas**: cuando no conocés la salida exacta, verificás cómo debe cambiar la salida al perturbar la entrada (ej. si sube el capital o la tasa, el interés nunca baja; si duplicás la entrada lineal, se duplica la salida; si permutás los elementos, el agregado conmutativo no cambia).
7. **Pruebas basadas en estado (*Model-based / Stateful*)**: definir un modelo simple en memoria y aplicar secuencias aleatorias de operaciones sobre el sistema real y el modelo, comprobando equivalencia tras cada paso (`Machine<TActual, TModel>`).

## 4. Antipatrones que destruyen el valor de FsCheck

| Antipatrón | Qué rompe | Cómo corregirlo |
|---|---|---|
| **Tautología** (copiar la fórmula del SUT en el test) | Si el SUT tiene un bug, el test tiene el mismo bug y siempre pasa en verde. | Usar uno de los 7 patrones (oráculo independiente, invariante, ida y vuelta o metamórfica). |
| **Filtrado excesivo** (`When`/`Where` que descarta >20 %) | Sesga la distribución a casos triviales o falla con `Arguments exhausted`. | Construir datos válidos directamente con `Gen.Choose`, `Select`, `Arb.Convert` o wrappers (`PositiveInt`, `NonEmptyString`). |
| **Mutar argumentos generados** | Corrompe el *shrinking*: FsCheck reporta contraejemplos falsos o irreproducibles. | Usar tipos inmutables, instanciar el objeto mutable dentro de la propiedad o envolver en `DoNotShrink<T>`. |
| **Descartar el shrinker** (`gen.ToArbitrary()` por costumbre) | Al fallar, recibís un contraejemplo gigante difícil de diagnosticar. | Derivar desde un `Arbitrary` existente con `arb.Convert(to, from)` o pasar shrinker a `Arb.From(gen, shrinker)`. |
| **Asumir que `string`/clases generan `null`** | En FsCheck v3 los tipos referencia no generan `null` por defecto: nunca probás el camino nulo. | Usar `NullableRef<T>` (nuevo en 3.6.0) o `Gen.OrNull` cuando el nulo sea parte del contrato. |
| **No auditar la distribución** | Creés que probaste 100 casos ricos, pero el 80 % eran listas vacías o ceros. | Usar `Classify`, `Trivial` y `Collect` al diseñar el generador y revisar el reporte en consola. |
| **Dejar `Replay` fijo en el repositorio** | Anula la generación aleatoria en CI y convierte la propiedad en un test estático opaco. | Usar `Replay` solo para depurar; luego convertir el contraejemplo mínimo en un `[Fact]`/`[Theory]` explícito y quitar `Replay`. |
