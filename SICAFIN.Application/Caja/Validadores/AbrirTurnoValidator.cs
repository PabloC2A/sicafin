using FluentValidation;
using SICAFIN.Application.Caja.Comandos;

namespace SICAFIN.Application.Caja.Validadores;

public sealed class AbrirTurnoValidator : AbstractValidator<AbrirTurno>
{
    public AbrirTurnoValidator()
    {
        RuleFor(x => x.CajaId)
            .NotEmpty().WithMessage("La caja es obligatoria.");

        RuleFor(x => x.PersonalId)
            .NotEmpty().WithMessage("El personal responsable es obligatorio.");

        RuleFor(x => x.SaldoInicial)
            .GreaterThanOrEqualTo(0).WithMessage("El saldo inicial no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que abre el turno es obligatorio.");
    }
}
