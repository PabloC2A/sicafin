using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class AsignarOficialClienteValidator : AbstractValidator<AsignarOficialCliente>
{
    public AsignarOficialClienteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza la asignación es obligatorio.");

        When(x => x.OficialId.HasValue, () =>
        {
            RuleFor(x => x.OficialId!.Value)
                .NotEmpty().WithMessage("El identificador del oficial no puede ser vacío.");
        });
    }
}
