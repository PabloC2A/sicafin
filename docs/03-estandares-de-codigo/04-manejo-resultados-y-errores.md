# 03.4 — Manejo Explícito de Resultados (`Resultado<T>`) y Errores

Este documento establece las directrices para el manejo funcional de resultados y errores en **SICAFIN**, eliminando el uso de excepciones como mecanismo de control de flujo en la lógica de negocio.

---

## 1. Principio de Bordes Funcionales

En SICAFIN, los errores de validación, registros no encontrados o reglas de negocio insatisfechas son **resultados esperados**, no fallos catastróficos.
- **Prohibido**: Lanzar excepciones (`throw new Exception(...)`) para indicar condiciones de negocio normales (ej. "saldo insuficiente" o "cliente inactivo").
- **Obligatorio**: Todo handler de comando o consulta retorna un `Resultado<T>` tipado que modela explícitamente el éxito o el fallo.

---

## 2. La Estructura `Resultado<T>`

La clase `Resultado<T>` reside en `SICAFIN.Domain.Common` y encapsula el valor de retorno o la lista de errores:

```csharp
namespace SICAFIN.Domain.Common;

public sealed class Resultado<T>
{
    public bool EsExitoso { get; }
    public bool TieneValor => EsExitoso;
    public IReadOnlyList<DomainError> Errores { get; }

    public T Valor => EsExitoso
        ? _valor!
        : throw new InvalidOperationException("No se puede obtener el valor de un resultado fallido.");

    // Fábricas estáticas
    public static Resultado<T> Exitoso(T valor) => new(valor);
    public static Resultado<T> Fallido(params DomainError[] errores) => ...;
    public static Resultado<T> Fallido(IReadOnlyList<DomainError> errores) => ...;

    // Conversiones implícitas ergonómicas
    public static implicit operator Resultado<T>(T valor) => Exitoso(valor);
    public static implicit operator Resultado<T>(DomainError error) => Fallido(error);

    // Mapeo funcional
    public Resultado<TSalida> Map<TSalida>(Func<T, TSalida> transformacion);
    public async Task<Resultado<TSalida>> MapAsync<TSalida>(Func<T, Task<TSalida>> transformacion);
}
```

---

## 3. Catálogo Estructurado `DomainError`

Los fallos se comunican mediante la estructura `DomainError`, la cual clasifica el error según su naturaleza:

```csharp
public sealed record DomainError(string Codigo, string Mensaje)
{
    // 1. Recurso no encontrado en el sistema (404 conceptual)
    public static DomainError NotFound(string entidad, object id)
        => new("NOT_FOUND", $"{entidad} con id '{id}' no encontrado.");

    // 2. Parámetro sintácticamente o formativamente inválido
    public static DomainError Invalid(string mensaje)
        => new("INVALID", mensaje);

    // 3. Conflicto con el estado actual del sistema (unicidad, concurrencia)
    public static DomainError Conflict(string mensaje)
        => new("CONFLICT", mensaje);

    // 4. Violación de una regla o política del negocio financiero
    public static DomainError BusinessRule(string mensaje)
        => new("BUSINESS_RULE", mensaje);
}
```

---

## 4. Patrón de Consumo en Handlers

```csharp
public async Task<Resultado<Guid>> Handle(AprobarCredito comando, CancellationToken ct)
{
    var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
    if (credito is null)
    {
        return DomainError.NotFound("Crédito", comando.CreditoId); // Conversión implícita a Resultado<Guid>
    }

    if (!credito.PuedeSerAprobado())
    {
        return DomainError.BusinessRule("El crédito se encuentra en un estado que no admite aprobación.");
    }

    credito.Aprobar(comando.UsuarioId, fechaOperativa.Hoy);
    await uow.GuardarCambiosAsync(ct);

    return credito.Id; // Conversión implícita a Resultado<Guid>.Exitoso(...)
}
```

---

## 5. Consumo en la Capa de Presentación (UI / ViewModels)

En los ViewModels de Avalonia UI, la respuesta se consume evaluando `resultado.EsExitoso`:

```csharp
[RelayCommand]
private async Task AprobarAsync()
{
    var resultado = await mediador.Send(new AprobarCredito(CreditoId, UsuarioActual));

    if (!resultado.EsExitoso)
    {
        // Notificación amigable en UI sin excepciones
        MensajeError = string.Join("\n", resultado.Errores.Select(e => e.Mensaje));
        return;
    }

    NavegarADetalle(resultado.Valor);
}
```
