using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ActualizarCuentaContableHandler(
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarCuentaContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarCuentaContable comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        try
        {
            if (comando.Nombre is not null || comando.Descripcion is not null)
                cuenta.ActualizarNombre(comando.Nombre ?? cuenta.Nombre, comando.Descripcion);

            if (comando.PermiteAsientoManual is { } permite)
                cuenta.PermitirAsientoManual(permite);

            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}

internal sealed class ReactivarCuentaContableHandler(
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ReactivarCuentaContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(ReactivarCuentaContable comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        cuenta.Reactivar();
        cuenta.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        cuentas.Actualizar(cuenta);
        await unitOfWork.GuardarCambiosAsync(ct);
        return cuenta.Id;
    }
}
