using FluentValidation;
using SICAFIN.Application.Caja.Comandos;

namespace SICAFIN.Application.Caja.Validadores;

public sealed class CerrarTurnoValidator : AbstractValidator<CerrarTurno>
{
    public CerrarTurnoValidator()
    {
        RuleFor(x => x.TurnoId)
            .NotEmpty().WithMessage("El turno de caja es obligatorio.");

        RuleFor(x => x.SaldoConteo)
            .GreaterThanOrEqualTo(0).WithMessage("El saldo final de conteo no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
