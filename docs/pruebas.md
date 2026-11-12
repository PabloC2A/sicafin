# Pruebas de SICAFIN

Todas las pruebas viven en `SICAFIN.Tests`. **El tipo de una prueba lo define la carpeta donde está**; no hay
atributos que mantener. Una prueba nueva va en la carpeta del tipo más barato que pueda demostrar lo que se quiere.

## Tipos

| Tipo | Carpetas | Qué prueba | Qué usa | Costo |
|---|---|---|---|---|
| Unidad | `Domain`, `Application` | Reglas de negocio: dinero, estados, contabilidad, validaciones, permisos de cada comando | Entidades en memoria y dobles (NSubstitute). Sin base ni archivos | Segundos |
| Arquitectura | `Arquitectura` | Reglas que el código debe cumplir siempre: dependencias entre capas, encapsulamiento, redondeo, convenciones de XAML y de presentación | Reflexión y lectura del código fuente | Segundos |
| Integración | `Persistencia`, `Infrastructure`, `Arranque` | Que las piezas reales encajan: mapeo de EF Core, migraciones hacia adelante y hacia atrás, interceptores de inmutabilidad, cifrado, semillas, arranque y contenedor | SQLite/SQLCipher en archivos temporales | Minutos |
| Extremo a extremo | `E2E` | Una operación completa por el camino real: comando → validación → permiso → handler → base → asiento | Aplicación arrancada con base temporal y reloj fijo | Minutos |
| Interfaz | `Desktop` | ViewModels, controles y recorridos de pantalla | Avalonia sin ventana (headless) | Minutos |

## Cómo correrlas

```powershell
./scripts/pruebas.ps1               # rapidas = unidad + arquitectura
./scripts/pruebas.ps1 integracion
./scripts/pruebas.ps1 e2e
./scripts/pruebas.ps1 ui
./scripts/pruebas.ps1 todas
```

Lo que sigue al tipo se pasa a `dotnet test` (por ejemplo `--no-build`, o `--filter` propio con `todas`).

| Momento | Qué correr |
|---|---|
| Mientras se programa | `rapidas`, o la clase que se toca: `dotnet test --filter "FullyQualifiedName~CreditoTests"` |
| Antes de un commit | `rapidas` y el tipo de lo que se tocó (`integracion` si hubo migración o mapeo, `ui` si hubo pantalla) |
| Antes de fusionar a `master` | `todas` |
| CI | Las cuatro etapas en orden, de la más rápida a la más lenta |

## Reglas

- **No correr dos veces la suite a la vez** sobre la misma carpeta de compilación (por ejemplo Rider y la terminal):
  las pruebas de interfaz comparten una sola sesión de Avalonia por proceso y los resultados dejan de ser confiables.
- **Variables de entorno `SICAFIN_*`**: la prueba que las lea o cambie va en la colección `BootstrapLifecycle`
  (corre sola). El resto corre en paralelo.
- **Archivos temporales**: siempre bajo `CarpetasPrueba.Raiz`; se borran al terminar. `SICAFIN_CONSERVAR_PRUEBAS=1` los conserva.
- **Fechas**: una prueba nunca depende del reloj real. Las E2E fijan su fecha operativa y aseguran el período contable
  de esa fecha (el arranque solo asegura el del mes real).
- **El libro confirmado es inmutable**: la historia se construye operando con el reloj de prueba, no editando la base.

## Qué merece una prueba

Sí: dinero que debe cuadrar (saldo = suma del libro, debe = haber), transiciones de estado, rechazos que no deben dejar
rastro, permisos, migraciones con datos existentes y todo defecto ya corregido que podría volver.

No: propiedades que solo guardan un valor, el mismo caso repetido en otro nivel (si la regla ya está probada en
`Domain`, el handler solo prueba lo que él agrega), ni medidas en píxeles de una pantalla.
