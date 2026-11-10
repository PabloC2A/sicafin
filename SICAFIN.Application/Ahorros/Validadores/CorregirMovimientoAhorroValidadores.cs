using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class DeshacerMovimientoAhorroValidator : AbstractValidator<DeshacerMovimientoAhorro>
{
    public DeshacerMovimientoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.MovimientoId)
            .NotEmpty().WithMessage("El movimiento es obligatorio.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo es obligatorio.")
            .MaximumLength(200).WithMessage("El motivo no puede superar 200 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que corrige es obligatorio.");
    }
}

internal sealed class AjustarMovimientoAhorroValidator : AbstractValidator<AjustarMovimientoAhorro>
{
    public AjustarMovimientoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.MovimientoId)
            .NotEmpty().WithMessage("El movimiento es obligatorio.");

        RuleFor(x => x.NuevoMonto)
            .MontoPositivoMoneda("El nuevo monto debe ser mayor a cero.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo es obligatorio.")
            .MaximumLength(200).WithMessage("El motivo no puede superar 200 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que corrige es obligatorio.");
    }
}
