using FluentValidation;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Common.Validaciones;

/// <summary>
/// Métodos de extensión reutilizables para reglas de validación declarativa en FluentValidation.
/// </summary>
public static class CustomValidationExtensions
{
    /// <summary>
    /// Valida que el monto monetario en USD sea estrictamente positivo (> 0) y tenga máximo 2 decimales.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal> MontoPositivoMoneda<T>(
        this IRuleBuilder<T, decimal> ruleBuilder, string? mensajePositivo = null)
    {
        var regla = ruleBuilder.GreaterThan(0);
        regla = mensajePositivo is not null
            ? regla.WithMessage(mensajePositivo)
            : regla.WithMessage("El monto debe ser mayor a cero.");

        return regla
            .PrecisionScale(19, 2, ignoreTrailingZeros: false)
            .WithMessage("'{PropertyName}' admite como máximo 2 decimales en USD.");
    }

    /// <summary>
    /// Valida que el monto monetario en USD sea mayor o igual a cero (>= 0) y tenga máximo 2 decimales.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal> MontoNoNegativoMoneda<T>(
        this IRuleBuilder<T, decimal> ruleBuilder, string? mensajeNoNegativo = null)
    {
        var regla = ruleBuilder.GreaterThanOrEqualTo(0);
        regla = mensajeNoNegativo is not null
            ? regla.WithMessage(mensajeNoNegativo)
            : regla.WithMessage("El monto no puede ser negativo.");

        return regla
            .PrecisionScale(19, 2, ignoreTrailingZeros: false)
            .WithMessage("'{PropertyName}' admite como máximo 2 decimales en USD.");
    }

    /// <summary>
    /// Valida que una tasa o porcentaje esté en un rango cerrado y tenga como máximo 4 decimales.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal> PorcentajeTasa<T>(
        this IRuleBuilder<T, decimal> ruleBuilder, decimal min = 0, decimal max = 100)
    {
        return ruleBuilder
            .InclusiveBetween(min, max)
            .WithMessage($"'{{PropertyName}}' debe estar entre {min} y {max}%.")
            .PrecisionScale(7, 4, ignoreTrailingZeros: false)
            .WithMessage("'{PropertyName}' admite como máximo 4 decimales.");
    }

    /// <summary>
    /// Valida que el texto sea una cédula ecuatoriana válida según el algoritmo módulo 10.
    /// </summary>
    public static IRuleBuilderOptions<T, string> CedulaEcuatoriana<T>(
        this IRuleBuilder<T, string> ruleBuilder, string? mensajeInvalida = null)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("La cédula es obligatoria.")
            .Must(ValidadorCedula.EsValida)
            .WithMessage(mensajeInvalida ?? "La cédula ecuatoriana no es válida.");
    }

    /// <summary>
    /// Valida que el texto sea un RUC ecuatoriano válido según normativa tributaria.
    /// </summary>
    public static IRuleBuilderOptions<T, string> RucEcuatoriano<T>(
        this IRuleBuilder<T, string> ruleBuilder, string? mensajeInvalido = null)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("El RUC es obligatorio.")
            .Must(ValidadorCedula.EsRucValido)
            .WithMessage(mensajeInvalido ?? "El RUC ecuatoriano no es válido.");
    }
}
