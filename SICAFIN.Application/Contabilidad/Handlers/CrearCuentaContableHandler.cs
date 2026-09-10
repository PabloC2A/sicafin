using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearCuentaContableHandler
    : IManejadorComando<CrearCuentaContable, Guid>
{
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IUnitOfWork _unitOfWork;

    public CrearCuentaContableHandler(ICuentaContableRepositorio cuentas, IUnitOfWork unitOfWork)
    {
        _cuentas = cuentas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearCuentaContable comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que crea es obligatorio.");

        if (!CuentaContable.EsCodigoValido(comando.Codigo))
            return DomainError.Invalid("El código debe ser numérico punteado SEPS (ej: 2.1.01.35.05).");

        var codigo = CuentaContable.Normalizar(comando.Codigo);
        var existente = await _cuentas.ObtenerPorCodigoAsync(codigo, ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe la cuenta '{codigo}'.");

        try
        {
            var cuenta = CuentaContable.Crear(codigo, comando.Nombre, comando.Posteable);

            if (cuenta.Nivel > 1)
            {
                var padre = await _cuentas.ObtenerPorCodigoAsync(cuenta.CodigoPadre(), ct);
                if (padre is null)
                    return DomainError.Invalid($"La cuenta padre '{cuenta.CodigoPadre()}' no existe.");

                if (padre.Posteable)
                    return DomainError.BusinessRule($"La cuenta padre '{padre.Codigo}' es posteable; debe ser agrupadora.");

                if (padre.Tipo != cuenta.Tipo)
                    return DomainError.BusinessRule("La cuenta debe ser del mismo tipo que su padre.");
            }

            cuenta.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _cuentas.AgregarAsync(cuenta, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
