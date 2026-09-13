using FluentValidation;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class RegistrarMovimientoTurnoValidator : AbstractValidator<RegistrarMovimientoTurno>
{
    public RegistrarMovimientoTurnoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.TurnoId)
            .NotEmpty().WithMessage("El turno de caja es obligatorio.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de movimiento es obligatorio.")
            .IsEnumName(typeof(TipoMovimientoCaja), caseSensitive: false)
            .WithMessage("Tipo de movimiento de caja no válido.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
