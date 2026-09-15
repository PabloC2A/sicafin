# 03.3 — Validación de Entrada con FluentValidation 12

En **SICAFIN**, la validación de entrada es un pilar transversal de arquitectura diseñado para garantizar que ninguna petición corrupta, incompleta o mal formateada alcance la capa de negocio o la base de datos. Se fundamenta en **FluentValidation** integrado en el pipeline de ejecución de **MediatR**.

---

## 1. Arquitectura de Tres Barreras y Separación de Responsabilidades

SICAFIN implementa una estricta segregación de responsabilidades en tres capas secuenciales:

```text
[ Cliente / UI ]
       │  (Envía Comando)
       ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 1. BARRERA DE ENTRADA: FluentValidation (ValidationBehavior<T, R>)     │
│    - Sintaxis, formatos, nulabilidad, obligatoriedad, longitudes,     │
│      rangos numéricos, precisión monetaria y cuadratura estructural.   │
│    - Falla Rápido (Fail-Fast): Si es inválido, retorna Resultado.Fallido│
│      sin invocar al Handler ni tocar la base de datos ni repositorios. │
└──────────────────────────────────┬─────────────────────────────────────┘
                                   │  (Datos sintácticamente válidos)
                                   ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 2. BARRERA DE APLICACIÓN: MediatR Command Handlers                     │
│    - Orquestación de casos de uso y verificación de existencia.        │
│    - Búsqueda en repositorios (NotFound, Conflict).                    │
│    - Autorización de estado operacional (EstaActivo, EstaAbierto).    │
└──────────────────────────────────┬─────────────────────────────────────┘
                                   │  (Entidades cargadas en memoria)
                                   ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 3. BARRERA DE DOMINIO: Entidades y Agregados DDD                       │
│    - Invariantes financieras, transiciones de estado y cálculo de mora.│
│    - Reglas de negocio puras protegidas contra estados inválidos.      │
│    - Eventos de dominio generados tras la mutación atómica.           │
└────────────────────────────────────────────────────────────────────────┘
```

### 1.1 Registro e Inyección de Dependencias
Todos los validadores se registran automáticamente en el contenedor de servicios mediante escaneo de ensamblado en `DependencyInjection.cs`:

```csharp
// Registro automático de todos los AbstractValidator<T> del ensamblado de aplicación (incluyendo internal sealed)
services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);

// Registro del pipeline behavior en MediatR
services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
    cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>)); // Validación previa al handler
});
```

### 1.2 Funcionamiento del `ValidationBehavior<TRequest, TResponse>`
El behavior intercepta cada comando antes de su ejecución:
1. Resuelve todos los `IValidator<TRequest>` registrados para el mensaje.
2. Si no hay validadores asociados, continúa inmediatamente con `next()`.
3. Ejecuta la validación de forma asíncrona:
   ```csharp
   var context = new ValidationContext<TRequest>(request);
   var validationResults = await Task.WhenAll(
       validators.Select(v => v.ValidateAsync(context, cancellationToken)));
   ```
4. Agrupa los fallos (`ValidationFailure`) y los convierte a `DomainError.Invalid($"{f.PropertyName}: {f.ErrorMessage}")`.
5. Retorna `Resultado<T>.Fallido(errores)` mediante una fábrica compilada por expresiones (`ResultFactory<TResponse>`), garantizando **cero asignaciones por reflexión** en caliente y evitando el lanzamiento innecesario de excepciones como mecanismo de control de flujo.

---

## 2. Creación de Validadores (Getting Started)

### 2.1 Definición Básica con `AbstractValidator<T>`
Para definir reglas de validación para un comando o modelo, se crea una clase `internal sealed` que hereda de `AbstractValidator<TComando>`. Las reglas se declaran en el constructor:

```csharp
using FluentValidation;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class CrearCajaValidator : AbstractValidator<CrearCaja>
{
    public CrearCajaValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la caja es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario operador es obligatorio.");
    }
}
```

### 2.2 Encadenamiento de Validadores (Chaining Validators)
Es posible encadenar múltiples reglas sobre una misma propiedad. Se evalúan en el orden declarado:

```csharp
RuleFor(x => x.Codigo)
    .NotEmpty().WithMessage("El código no puede estar vacío.")
    .Length(3, 10).WithMessage("El código debe tener entre 3 y 10 caracteres.")
    .Matches("^[A-Z0-9]+$").WithMessage("El código solo admite letras mayúsculas y números.");
```

---

## 3. Propiedades Complejas y Colecciones

### 3.1 Propiedades Complejas (`SetValidator`)
Cuando un comando contiene objetos anidados, se reutilizan validadores especializados:

```csharp
public sealed record RegistrarDireccionDto(string Calle, string Numero, string Ciudad, string Provincia);
public sealed record RegistrarCliente(string Nombres, string Apellidos, RegistrarDireccionDto Direccion);

internal sealed class DireccionDtoValidator : AbstractValidator<RegistrarDireccionDto>
{
    public DireccionDtoValidator()
    {
        RuleFor(x => x.Calle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Ciudad).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Provincia).NotEmpty().MaximumLength(100);
    }
}

internal sealed class RegistrarClienteValidator : AbstractValidator<RegistrarCliente>
{
    public RegistrarClienteValidator()
    {
        RuleFor(x => x.Nombres).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Apellidos).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Direccion)
            .NotNull().WithMessage("La dirección es obligatoria.")
            .SetValidator(new DireccionDtoValidator());
    }
}
```

### 3.2 Colecciones (`RuleForEach`)
Para validar cada elemento individual dentro de una lista:

```csharp
public sealed record AsignarPermisos(Guid RolId, List<string> Permisos);

internal sealed class AsignarPermisosValidator : AbstractValidator<AsignarPermisos>
{
    public AsignarPermisosValidator()
    {
        RuleFor(x => x.RolId).NotEmpty();

        RuleForEach(x => x.Permisos)
            .NotEmpty().WithMessage("El permiso en la posición {CollectionIndex} no puede estar vacío.")
            .MaximumLength(50);
    }
}
```

### 3.3 Diferencia entre `RuleFor` y `RuleForEach` en Colecciones
- `RuleFor(x => x.Partidas)`: Aplica reglas sobre la **colección como un todo** (ej. cantidad mínima de elementos, unicidad).
- `RuleForEach(x => x.Partidas)`: Aplica reglas sobre **cada elemento individual**.

```csharp
// Regla sobre la colección completa: mínimo 2 partidas para partida doble
RuleFor(x => x.Partidas)
    .NotEmpty().WithMessage("Debe incluir partidas contables.")
    .Must(p => p.Count >= 2).WithMessage("Un asiento requiere al menos 2 partidas.");

// Regla sobre cada elemento:
RuleForEach(x => x.Partidas)
    .Must(p => p.Debe > 0 || p.Haber > 0).WithMessage("Cada partida debe tener Debe o Haber mayor a cero.");
```

---

## 4. Configuración de Validadores y Mensajes

### 4.1 Marcadores de Posición (Placeholders)

| Marcador | Descripción | Aplicabilidad |
| :--- | :--- | :--- |
| `{PropertyName}` | Nombre de la propiedad evaluada | Todos |
| `{PropertyValue}` | Valor actual que tomó la propiedad | Todos |
| `{PropertyPath}` | Ruta completa de la propiedad (ej. `Direccion.Calle`) | Todos |
| `{ComparisonValue}` | Valor con el que se compara | `Equal`, `NotEqual`, `GreaterThan`, etc. |
| `{MinLength}` / `{MaxLength}` | Longitudes mínima y máxima | `Length`, `MinimumLength`, `MaximumLength` |
| `{From}` / `{To}` | Límites inferior y superior | `InclusiveBetween`, `ExclusiveBetween` |
| `{CollectionIndex}` | Índice numérico del elemento | `RuleForEach` |

```csharp
RuleFor(x => x.Monto)
    .GreaterThan(0)
    .WithMessage("El campo {PropertyName} debe ser mayor a {ComparisonValue}. Valor recibido: {PropertyValue}");
```

### 4.2 Condiciones de Ejecución (`When` / `Unless`)
```csharp
RuleFor(x => x.NumeroCheque)
    .NotEmpty().WithMessage("El número de cheque es obligatorio para pagos con cheque.")
    .When(x => x.EsPagoCheque);
```

---

## 5. Catálogo de Validadores Nativos y Precisión Financiera

| Validador | Propósito / Regla | Ejemplo de Sintaxis |
| :--- | :--- | :--- |
| **`NotNull`** | Comprueba que el valor no sea `null`. | `RuleFor(x => x.Id).NotNull();` |
| **`NotEmpty`** | No permite `null`, vacíos, espacios en blanco ni ceros. | `RuleFor(x => x.Nombres).NotEmpty();` |
| **`Length`** | Longitud exacta o rango de caracteres. | `RuleFor(x => x.Codigo).Length(3, 10);` |
| **`GreaterThan`** | Valor estrictamente mayor que (`>`). | `RuleFor(x => x.Monto).GreaterThan(0m);` |
| **`GreaterThanOrEqualTo`**| Valor mayor o igual que (`>=`). | `RuleFor(x => x.SaldoMinimo).GreaterThanOrEqualTo(0m);` |
| **`InclusiveBetween`** | Valor dentro de un rango cerrado `[from, to]`. | `RuleFor(x => x.Mes).InclusiveBetween(1, 12);` |
| **`PrecisionScale`** | Control exacto de dígitos enteros y decimales en `decimal`. | `RuleFor(x => x.Monto).PrecisionScale(19, 2, ignoreTrailingZeros: false);` |
| **`Matches`** | Expresión regular (`Regex`). | `RuleFor(x => x.Telefono).Matches(@"^\d{10}$");` |
| **`EmailAddress`** | Formato de correo electrónico válido. | `RuleFor(x => x.Email).EmailAddress();` |
| **`IsInEnum`** | Verifica pertenencia formal al `enum`. | `RuleFor(x => x.TipoMovimiento).IsInEnum();` |
| **`Must`** | Predicado personalizado `Func<TProperty, bool>`. | `RuleFor(x => x.Cedula).Must(ValidadorIdentificacion.EsCedulaValida);` |

> [!TIP]
> **Precisión Financiera en SICAFIN**: Todos los campos monetarios (`decimal`) que representan montos en dólares (USD) deben validarse con `.PrecisionScale(19, 2, false)` o con `Math.Round(monto, 2) == monto` para asegurar que no existan micro-fracciones de centavo.

---

## 6. Métodos de Extensión Reutilizables

```csharp
public static class CustomValidationExtensions
{
    public static IRuleBuilderOptions<T, string> CedulaEcuatoriana<T>(
        this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("La cédula es obligatoria.")
            .Must(cedula => ValidadorIdentificacion.EsCedulaValida(cedula))
            .WithMessage("'{PropertyName}' no es una cédula ecuatoriana válida (algoritmo módulo 10).");
    }

    public static IRuleBuilderOptions<T, decimal> MontoPositivoMoneda<T>(
        this IRuleBuilder<T, decimal> ruleBuilder)
    {
        return ruleBuilder
            .GreaterThan(0).WithMessage("El monto debe ser estrictamente positivo.")
            .Must(monto => Math.Round(monto, 2) == monto)
            .WithMessage("El monto admite como máximo 2 decimales en USD.");
    }
}
```

---

## 7. Modos de Cascada (`CascadeMode`)

Controla si la evaluación debe detenerse al encontrar el primer fallo:

```csharp
internal sealed class CrearProductoCreditoValidator : AbstractValidator<CrearProductoCredito>
{
    public CrearProductoCreditoValidator()
    {
        // Detiene validadores subsiguientes en la misma propiedad si el primero falla:
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .Length(3, 100).WithMessage("El nombre debe tener entre 3 y 100 caracteres.");
    }
}
```

---

## 8. Validación Polimórfica (`SetInheritanceValidator`)

Para jerarquías de subtipos en comandos (ej. garantías hipotecarias vs prendarias):

```csharp
RuleFor(x => x.GarantiaPrincipal)
    .NotNull().WithMessage("La garantía principal es obligatoria.")
    .SetInheritanceValidator(v =>
    {
        v.Add<GarantiaHipotecariaDto>(new GarantiaHipotecariaValidator());
        v.Add<GarantiaPrendariaDto>(new GarantiaPrendariaValidator());
    });
```

---

## 9. Pruebas Unitarias con `FluentValidation.TestHelper`

Los validadores deben probarse como componentes de "caja negra":

```csharp
using FluentValidation.TestHelper;
using Xunit;

public sealed class AprobarClienteValidatorTests
{
    private readonly AprobarClienteValidator _validator = new();

    [Fact]
    public void Validar_ComandoCompleto_NoGeneraErrores()
    {
        var comando = new AprobarCliente(Guid.NewGuid(), "admin");
        var resultado = _validator.TestValidate(comando);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validar_SinUsuario_FallaConErrorEspecifico()
    {
        var comando = new AprobarCliente(Guid.NewGuid(), "");
        var resultado = _validator.TestValidate(comando);

        resultado.ShouldHaveValidationErrorFor(x => x.UsuarioId)
            .WithErrorMessage("El usuario que aprueba es obligatorio.")
            .WithSeverity(Severity.Error)
            .Only(); // Garantiza que SOLO falló esta propiedad y con ese mensaje exacto
    }
}
```

> [!CAUTION]
> **Prohibido Mockear `IValidator<T>` con Librerías Dinámicas**: Mockear `IValidator<T>` con `NSubstitute` acopla las pruebas a detalles de implementación internos frágiles. En su lugar, pase la instancia real del validador con datos inválidos o utilice `InlineValidator<T>` nativo.

---

## 10. Guía de Compatibilidad FluentValidation 12

1. **Requisitos de Plataforma**: .NET 8+ obligatorio. 100% compatible con .NET 10 y C# 14.
2. **Eliminación de `Transform`**: El saneamiento de datos (`.Trim()`) se realiza en el constructor del comando o DTOs inmutables.
3. **Eliminación Definitiva de `CascadeMode.StopOnFirstFailure`**:
   - Usar `ClassLevelCascadeMode = CascadeMode.Continue;` y `RuleLevelCascadeMode = CascadeMode.Stop;`.
4. **Eliminación de `InjectValidator()`**: Inyectar validadores dependientes a través del constructor tradicional.
