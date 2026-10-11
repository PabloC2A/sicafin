using FluentValidation;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Validadores;

/// <summary>
/// Forma de los términos: nombres de enumeración, días del año permitidos, importes en USD no negativos y tasas entre
/// 0 y 100. Las reglas que cruzan campos (sobregiro contra gravamen, frecuencia con unidad) las decide el dominio.
/// </summary>
internal sealed class TerminosAhorroDtoValidator : AbstractValidator<TerminosAhorroDto>
{
    public TerminosAhorroDtoValidator()
    {
        RuleFor(x => x.Capitalizacion)
            .Must(EsNombreDe<PeriodoCapitalizacion>)
            .When(x => x.Capitalizacion is not null)
            .WithMessage("El período de capitalización no es válido.");

        RuleFor(x => x.Abono)
            .Must(EsNombreDe<PeriodoAbono>)
            .When(x => x.Abono is not null)
            .WithMessage("El período de abono no es válido.");

        RuleFor(x => x.MetodoSaldo)
            .Must(EsNombreDe<MetodoSaldoInteres>)
            .When(x => x.MetodoSaldo is not null)
            .WithMessage("El método de saldo para el interés no es válido.");

        RuleFor(x => x.BloqueoUnidad)
            .Must(EsNombreDe<UnidadBloqueo>)
            .When(x => x.BloqueoUnidad is not null)
            .WithMessage("La unidad del bloqueo no es válida.");

        RuleFor(x => x.DiasDelAnio)
            .Must(d => TerminosAhorro.DiasDelAnioPermitidos.Contains(d!.Value))
            .When(x => x.DiasDelAnio is not null)
            .WithMessage("Los días del año para el interés deben ser 360, 364 o 365.");

        RuleFor(x => x.BloqueoFrecuencia)
            .GreaterThanOrEqualTo(0)
            .WithMessage("La frecuencia del bloqueo no puede ser negativa.");

        RuleFor(x => x.LimiteSobregiro).Monto("El límite de sobregiro");
        RuleFor(x => x.SaldoMinimoInteresSobregiro).Monto("El saldo mínimo de sobregiro para interés");
        RuleFor(x => x.SaldoMinimoRequerido).Monto("El saldo mínimo requerido");
        RuleFor(x => x.LimiteGravamen).Monto("El límite de gravamen");
        RuleFor(x => x.SaldoMinimoParaInteres).Monto("El saldo mínimo para generar interés");

        RuleFor(x => x.TasaSobregiroAnual)
            .InclusiveBetween(0m, 100m)
            .WithMessage("La tasa de sobregiro debe estar entre 0 y 100%.")
            .PrecisionScale(7, 3, ignoreTrailingZeros: false)
            .WithMessage("La tasa de sobregiro admite como máximo 3 decimales.");
    }

    private static bool EsNombreDe<TEnum>(string? valor) where TEnum : struct, Enum =>
        valor is not null
        && !int.TryParse(valor, out _)
        && Enum.TryParse<TEnum>(valor, ignoreCase: true, out var parsed)
        && Enum.IsDefined(parsed);
}

internal sealed class InactividadAhorroDtoValidator : AbstractValidator<InactividadAhorroDto>
{
    public InactividadAhorroDtoValidator()
    {
        RuleFor(x => x.DiasAInactiva).GreaterThan(0)
            .WithMessage("Los días para pasar a inactiva deben ser mayores a cero.");
        RuleFor(x => x.DiasADormida).GreaterThan(0)
            .WithMessage("Los días para pasar a dormida deben ser mayores a cero.");
        RuleFor(x => x.DiasAAbandono).GreaterThan(0)
            .WithMessage("Los días para pasar a abandonada deben ser mayores a cero.");
    }
}

internal static class MontoTerminosExtensions
{
    /// <summary>Importe opcional en USD: no negativo y con dos decimales como máximo.</summary>
    public static IRuleBuilderOptions<T, decimal?> Monto<T>(this IRuleBuilder<T, decimal?> regla, string que) =>
        regla
            .GreaterThanOrEqualTo(0m).WithMessage($"{que} no puede ser negativo.")
            .PrecisionScale(19, 2, ignoreTrailingZeros: false).WithMessage($"{que} admite como máximo 2 decimales en USD.");
}
