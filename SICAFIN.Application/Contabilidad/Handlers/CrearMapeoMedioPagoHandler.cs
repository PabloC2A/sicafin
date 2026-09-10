using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoMedioPagoHandler
    : IManejadorComando<CrearMapeoMedioPago, Guid>
{
    private readonly IMedioPagoRepositorio _medios;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IMapeoMedioPagoCuentaRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearMapeoMedioPagoHandler(
        IMedioPagoRepositorio medios,
        ICuentaContableRepositorio cuentas,
        IMapeoMedioPagoCuentaRepositorio mapeos,
        IUnitOfWork unitOfWork)
    {
        _medios = medios;
        _cuentas = cuentas;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearMapeoMedioPago comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var medio = await _medios.ObtenerPorIdAsync(comando.MedioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", comando.MedioPagoId);

        var cuenta = await _cuentas.ObtenerPorCodigoAsync(comando.CuentaCodigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta contable", comando.CuentaCodigo);
        if (!cuenta.Posteable)
            return DomainError.BusinessRule($"La cuenta '{comando.CuentaCodigo}' es agrupadora.");
        if (!cuenta.Activa)
            return DomainError.BusinessRule($"La cuenta '{comando.CuentaCodigo}' no está activa.");

        var existente = await _mapeos.ObtenerPorMedioAsync(comando.MedioPagoId, ct);
        if (existente is not null)
            return DomainError.Conflict($"El medio '{medio.Nombre}' ya tiene cuenta asignada.");

        try
        {
            var mapeo = MapeoMedioPagoCuenta.Crear(comando.MedioPagoId, comando.CuentaCodigo);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _mapeos.AgregarAsync(mapeo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
