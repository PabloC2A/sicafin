using FluentValidation;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class AbrirTurnoValidator : AbstractValidator<AbrirTurno>
{
    public AbrirTurnoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CajaId)
            .NotEmpty().WithMessage("La caja es obligatoria.");

        RuleFor(x => x.PersonalId)
            .NotEmpty().WithMessage("El personal responsable es obligatorio.");

        RuleFor(x => x.SaldoInicial)
            .MontoNoNegativoMoneda("El saldo inicial no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que abre el turno es obligatorio.");
    }
}
