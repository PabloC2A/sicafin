using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class AsignarCargoACuentaAhorroValidator : AbstractValidator<AsignarCargoACuentaAhorro>
{
    public AsignarCargoACuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta es obligatoria.");
        RuleFor(x => x.CargoId).NotEmpty().WithMessage("El cargo es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.Valor.HasValue, () =>
            RuleFor(x => x.Valor!.Value).GreaterThan(0).WithMessage("El valor del cargo debe ser mayor a cero."));

        When(x => x.MesCobro.HasValue, () =>
            RuleFor(x => x.MesCobro!.Value).InclusiveBetween(1, 12).WithMessage("El mes de cobro debe estar entre 1 y 12."));

        When(x => x.DiaCobro.HasValue, () =>
            RuleFor(x => x.DiaCobro!.Value).InclusiveBetween(1, 31).WithMessage("El día de cobro debe estar entre 1 y 31."));

        When(x => x.Intervalo.HasValue, () =>
            RuleFor(x => x.Intervalo!.Value).GreaterThan(0).WithMessage("El intervalo debe ser mayor a cero."));
    }
}

internal sealed class PagarCargoCuentaAhorroValidator : AbstractValidator<PagarCargoCuentaAhorro>
{
    public PagarCargoCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoCuentaId).NotEmpty().WithMessage("El cargo de la cuenta es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.Monto.HasValue, () =>
            RuleFor(x => x.Monto!.Value).GreaterThan(0).WithMessage("El monto del cobro debe ser mayor a cero."));
    }
}

internal sealed class ExonerarCargoCuentaAhorroValidator : AbstractValidator<ExonerarCargoCuentaAhorro>
{
    public ExonerarCargoCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoCuentaId).NotEmpty().WithMessage("El cargo de la cuenta es obligatorio.");
        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("La exoneración exige motivo.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}

internal sealed class InactivarCargoCuentaAhorroValidator : AbstractValidator<InactivarCargoCuentaAhorro>
{
    public InactivarCargoCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoCuentaId).NotEmpty().WithMessage("El cargo de la cuenta es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}

internal sealed class PagarCargosVencidosAhorroValidator : AbstractValidator<PagarCargosVencidosAhorro>
{
    public PagarCargosVencidosAhorroValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
