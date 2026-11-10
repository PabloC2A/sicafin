# 03.7 — Lenguaje Ubicuo (DDD) y Convenciones de Git

Este documento establece el glosario de términos del negocio y el estándar oficial de control de versiones con Git en **SICAFIN**.

---

## 1. Lenguaje Ubicuo y Convención de Idioma

### 1.1 Español Técnico del Ámbito Cooperativo Ecuatoriano
Todos los identificadores de dominio, tablas, entidades, comandos, consultas y métodos se expresan rigurosamente en español técnico financiero:
- `TurnoCaja`, `AperturarTurno`, `CerrarTurno`, `ArqueoCaja`
- `Credito`, `CuotaCredito`, `PagarCuota`, `ReversarPago`
- `AsientoContable`, `Partida`, `TotalDebe`, `TotalHaber`, `PeriodoContable`
- `SaldoCapital`, `InteresDevengado`, `InteresMora`, `TasaEfectivaAnual`

### 1.2 Nomenclatura Dual: Cliente (Backend) vs Socio (UI)
- **En el Backend Técnico (`SICAFIN.Domain`, `SICAFIN.Application`, `SICAFIN.Infrastructure`)**:
  Se adopta el término **`Cliente`** (`Cliente`, `IClienteRepositorio`, `ClienteRepositorio`, `NumeroCliente`). Esto preserva compatibilidad 1:1 con el estándar core bancario de código abierto que sirve de referencia al producto (`m_client`).
- **En la Capa de Presentación y UI (`SICAFIN.Desktop`)**:
  Se expone la denominación **`Socio`**, alineada a la realidad jurídica de las cooperativas reguladas por la SEPS en Ecuador, donde los depositantes son socios copropietarios de la entidad.

---

## 2. Convenciones de Git y Commits (Conventional Commits v1.0.0)

Todo commit en el repositorio debe cumplir estrictamente la especificación **Conventional Commits v1.0.0**:

```text
<tipo>(<alcance>): <descripción concisa en imperativo y minúsculas>

[cuerpo opcional explicando en viñetas el qué y el porqué]

Co-Authored-By: <nombre del asistente que redactó el cambio> <correo>
```

El mensaje va en español. La descripción empieza en minúsculas y no termina en punto.

### 2.1 Tipos Permitidos
- `feat`: Nueva funcionalidad para el usuario final o nueva capacidad en el sistema.
- `fix`: Corrección de un defecto o bug en código existente.
- `refactor`: Cambio que no añade funcionalidad ni corrige un bug pero mejora la estructura del código.
- `perf`: Optimización de rendimiento de CPU, memoria, consultas de base de datos o del tiempo de las pruebas.
- `docs`: Modificación exclusiva sobre archivos de documentación.
- `test`: Adición o refactorización de pruebas automatizadas.
- `build`: Cambios en archivos `.csproj`, dependencias NuGet o configuración del compilador.
- `chore`: Tareas de mantenimiento general, scripts o tooling interno.
- `style`: Ajustes cosméticos o formato que no afectan la semántica del código, incluidos los comentarios.

### 2.2 Alcances Oficiales (`scope`)
- `domain`: Afecta a `SICAFIN.Domain`.
- `app`: Afecta a `SICAFIN.Application`.
- `infra`: Afecta a `SICAFIN.Infrastructure`.
- `desktop`: Afecta a `SICAFIN.Desktop`.
- `tests`: Afecta a `SICAFIN.Tests`.
- `docs`: Afecta a la documentación. Se escribe `docs(docs)` como en el historial.
- *(Combinaciones permitidas con `+`: ej. `app+infra`, `domain+tests`)*.

### 2.3 Ejemplo Canónico
```text
refactor(domain): modernizar expresiones de coleccion c# 14 y optimizar valueobject

- Activar TreatWarningsAsErrors en SICAFIN.Domain.csproj segun convencion seccion 0.1
- Modernizar instanciacion de listas en Direccion y DireccionCliente a expresiones de coleccion C# 14 ([])
- Optimizar GetHashCode en ValueObject usando System.HashCode para calculo secuencial sin asignaciones LINQ
```

### 2.4 Reglas de publicación
- **Un tipo y un alcance por commit.** Si un cambio toca código y documentación, van en commits separados.
- **Sin advertencias y con las pruebas en verde.** `TreatWarningsAsErrors` está activo en `Directory.Build.props`, y la
  suite completa (`dotnet test`) debe pasar antes de commitear.
- **Sin referencias a la fuente externa de la que se tomó una regla**, ni en el mensaje, ni en la documentación, ni en los
  comentarios de código. La verificación contra esa fuente se registra fuera del repositorio.
- No se hace `push` sin pedirlo explícitamente.
