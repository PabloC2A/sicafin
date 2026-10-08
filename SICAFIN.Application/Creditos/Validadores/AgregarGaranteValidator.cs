using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AgregarGaranteValidator : AbstractValidator<AgregarGarante>
{
    public AgregarGaranteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        When(x => x.Tipo == TipoGarante.Socio, () =>
        {
            RuleFor(x => x.ClienteGaranteId)
                .NotEmpty().WithMessage("El cliente garante es obligatorio.");
        });

        When(x => x.Tipo == TipoGarante.Externo, () =>
        {
            RuleFor(x => x.Nombres)
                .NotEmpty().WithMessage("Los nombres del garante externo son obligatorios.");
            RuleFor(x => x.Cedula)
                .NotEmpty().WithMessage("La cédula del garante externo es obligatoria.");
        });

        RuleFor(x => x.MontoGarantia)
            .MontoPositivoMoneda("El monto de la garantía debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
