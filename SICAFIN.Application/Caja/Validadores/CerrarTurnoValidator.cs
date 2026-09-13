using FluentValidation;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class CerrarTurnoValidator : AbstractValidator<CerrarTurno>
{
    public CerrarTurnoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.TurnoId)
            .NotEmpty().WithMessage("El turno de caja es obligatorio.");

        RuleFor(x => x.SaldoConteo)
            .MontoNoNegativoMoneda("El saldo final de conteo no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
