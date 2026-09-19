using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common.Behaviors;

/// <summary>
/// Pipeline behavior de MediatR que ejecuta todos los validadores de FluentValidation
/// registrados para el comando o consulta antes de invocar el handler correspondiente.
/// Si falla la validación, retorna automáticamente un Resultado<T>.Fallido con los errores.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    static ValidationBehavior()
    {
        ValidatorOptions.Global.LanguageManager = new Validaciones.SicafinLanguageManager();
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);
        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var fallos = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (fallos.Count == 0)
            return await next(cancellationToken);

        var erroresDominio = fallos
            .Select(f =>
            {
                var mensaje = string.IsNullOrWhiteSpace(f.PropertyName)
                    ? f.ErrorMessage
                    : $"{f.PropertyName}: {f.ErrorMessage}";
                return DomainError.Invalid(mensaje);
            })
            .ToList();

        if (ResultFactory<TResponse>.EsResultado)
        {
            return ResultFactory<TResponse>.CrearFallido(erroresDominio);
        }

        throw new ValidationException(fallos);
    }
}

/// <summary>
/// Fábrica compilada de alto rendimiento para instanciar Resultado<T>.Fallido(...)
/// evitando reflexión en cada invocación del pipeline.
/// </summary>
internal static class ResultFactory<TResponse>
{
    private static readonly Func<IReadOnlyList<DomainError>, TResponse>? _creador = CompilarFabrica();

    public static bool EsResultado => _creador is not null;

    public static TResponse CrearFallido(IReadOnlyList<DomainError> errores)
    {
        if (_creador is null)
            throw new InvalidOperationException($"El tipo {typeof(TResponse).Name} no es un Resultado<T>.");
        return _creador(errores);
    }

    private static Func<IReadOnlyList<DomainError>, TResponse>? CompilarFabrica()
    {
        var tipo = typeof(TResponse);
        if (!tipo.IsGenericType || tipo.GetGenericTypeDefinition() != typeof(Resultado<>))
            return null;

        var tipoValor = tipo.GetGenericArguments()[0];
        var metodo = typeof(Resultado<>)
            .MakeGenericType(tipoValor)
            .GetMethod(nameof(Resultado<object>.Fallido), [typeof(IReadOnlyList<DomainError>)]);

        if (metodo is null)
            return null;

        var parametro = Expression.Parameter(typeof(IReadOnlyList<DomainError>), "errores");
        var llamada = Expression.Call(metodo, parametro);
        return Expression.Lambda<Func<IReadOnlyList<DomainError>, TResponse>>(llamada, parametro).Compile();
    }
}
