using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Application.Ahorros.Validadores;

internal static class ReglasDeBloqueo
{
    public static IRuleBuilderOptions<T, string> AlcanceValido<T>(this IRuleBuilder<T, string> regla) =>
        regla.NotEmpty().WithMessage("El alcance del bloqueo es obligatorio.")
            .Must(valor => Enum.TryParse<AlcanceDeBloqueo>(valor, ignoreCase: true, out var alcance)
                           && Enum.IsDefined(alcance))
            .WithMessage("El alcance del bloqueo debe ser Creditos, Debitos o Total.");

    public static IRuleBuilderOptions<T, string> MotivoDeBloqueo<T>(this IRuleBuilder<T, string> regla) =>
        regla.NotEmpty().WithMessage("El motivo es obligatorio.")
            .MaximumLength(CuentaAhorro.LongitudMaximaMotivo)
            .WithMessage($"El motivo no puede superar {CuentaAhorro.LongitudMaximaMotivo} caracteres.");
}

internal sealed class BloquearCuentaAhorroValidator : AbstractValidator<BloquearCuentaAhorro>
{
    public BloquearCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.Alcance).AlcanceValido();
        RuleFor(x => x.Motivo).MotivoDeBloqueo();
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que bloquea es obligatorio.");
    }
}

internal sealed class DesbloquearCuentaAhorroValidator : AbstractValidator<DesbloquearCuentaAhorro>
{
    public DesbloquearCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.Alcance).AlcanceValido();
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que desbloquea es obligatorio.");
    }
}

internal sealed class RetenerFondosCuentaAhorroValidator : AbstractValidator<RetenerFondosCuentaAhorro>
{
    public RetenerFondosCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.Monto).MontoPositivoMoneda("El monto a retener debe ser mayor a cero.");
        RuleFor(x => x.Motivo).MotivoDeBloqueo();
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que retiene es obligatorio.");
    }
}

internal sealed class LiberarFondosCuentaAhorroValidator : AbstractValidator<LiberarFondosCuentaAhorro>
{
    public LiberarFondosCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.RetencionId).NotEmpty().WithMessage("La retención es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que libera es obligatorio.");
    }
}
