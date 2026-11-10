using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class MarcarCuentaAhorroInactivaValidator : AbstractValidator<MarcarCuentaAhorroInactiva>
{
    public MarcarCuentaAhorroInactivaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que marca la inactividad es obligatorio.");
    }
}

internal sealed class MarcarCuentaAhorroDormidaValidator : AbstractValidator<MarcarCuentaAhorroDormida>
{
    public MarcarCuentaAhorroDormidaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que marca la dormancia es obligatorio.");
    }
}

internal sealed class DeclararAbandonoCuentaAhorroValidator : AbstractValidator<DeclararAbandonoCuentaAhorro>
{
    public DeclararAbandonoCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que declara el abandono es obligatorio.");
    }
}
