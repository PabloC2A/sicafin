using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ProcesarCierreDiarioSistemaValidator : AbstractValidator<ProcesarCierreDiarioSistema>
{
    public ProcesarCierreDiarioSistemaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que ejecuta el cierre es obligatorio.");
    }
}
