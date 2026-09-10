using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoContableHandler
    : IManejadorComando<CrearMapeoContable, Guid>
{
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IUnitOfWork _unitOfWork;

    public CrearMapeoContableHandler(
        IMapeoContableRepositorio mapeos,
        ICuentaContableRepositorio cuentas,
        IUnitOfWork unitOfWork)
    {
        _mapeos = mapeos;
        _cuentas = cuentas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearMapeoContable comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que crea es obligatorio.");

        if (string.IsNullOrWhiteSpace(comando.Operacion))
            return DomainError.Invalid("El código de operación es obligatorio.");

        foreach (var codigo in new[] { comando.CuentaDebeCodigo, comando.CuentaHaberCodigo })
        {
            var cuenta = await _cuentas.ObtenerPorCodigoAsync(codigo, ct);
            if (cuenta is null)
                return DomainError.Invalid($"La cuenta '{codigo}' no existe.");

            if (!cuenta.Posteable)
                return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' es agrupadora; use una cuenta posteable.");

            if (!cuenta.Activa)
                return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' no está activa.");
        }

        var existente = await _mapeos.ObtenerAsync(comando.Operacion, comando.ProductoId, ct);
        if (existente is not null && (comando.ProductoId != Guid.Empty || existente.ProductoId == Guid.Empty))
            return DomainError.Conflict(
                $"Ya existe un mapeo para la operación '{comando.Operacion}' en ese alcance.");

        try
        {
            var mapeo = MapeoContable.Crear(
                comando.ProductoId,
                comando.Operacion,
                comando.CuentaDebeCodigo,
                comando.CuentaHaberCodigo,
                comando.Descripcion);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await _mapeos.AgregarAsync(mapeo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
