using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class TransferirEntreCuentasAhorroValidator : AbstractValidator<TransferirEntreCuentasAhorro>
{
    public TransferirEntreCuentasAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaOrigenId).NotEmpty().WithMessage("La cuenta de origen es obligatoria.");
        RuleFor(x => x.CuentaDestinoId).NotEmpty().WithMessage("La cuenta de destino es obligatoria.");
        RuleFor(x => x)
            .Must(x => x.CuentaOrigenId != x.CuentaDestinoId)
            .WithMessage("La cuenta de origen y la de destino deben ser distintas.")
            .OverridePropertyName(nameof(TransferirEntreCuentasAhorro.CuentaDestinoId));
        RuleFor(x => x.Monto).MontoPositivoMoneda("El monto a transferir debe ser mayor a cero.");
        RuleFor(x => x.Concepto)
            .MaximumLength(200).WithMessage("El concepto no puede superar 200 caracteres.")
            .When(x => x.Concepto is not null);
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que transfiere es obligatorio.");
    }
}
