using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class RegistrarCierreContableHandler
    : IManejadorComando<RegistrarCierreContable, Guid>
{
    private readonly ICierreContableRepositorio _cierres;
    private readonly ISucursalRepositorio _sucursales;
    private readonly IAuditoriaRepositorio _auditoria;
    private readonly IFechaOperativa _fecha;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarCierreContableHandler(
        ICierreContableRepositorio cierres,
        ISucursalRepositorio sucursales,
        IAuditoriaRepositorio auditoria,
        IFechaOperativa fecha,
        IUnitOfWork unitOfWork)
    {
        _cierres = cierres;
        _sucursales = sucursales;
        _auditoria = auditoria;
        _fecha = fecha;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarCierreContable comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cierra es obligatorio.");

        var sucursal = await _sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Agencia", comando.SucursalId);

        try
        {
            var ultimo = await _cierres.UltimoCierreAsync(comando.SucursalId, ct);
            if (ultimo is not null && comando.FechaCierre <= ultimo.FechaCierre)
                return DomainError.BusinessRule(
                    $"La fecha de cierre debe ser posterior al último cierre ({ultimo.FechaCierre:yyyy-MM-dd}).");

            var cierre = CierreContable.Crear(
                comando.SucursalId, comando.FechaCierre, comando.UsuarioId, comando.Comentario);
            cierre.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _cierres.AgregarAsync(cierre, ct);
            await _auditoria.AgregarAsync(AuditoriaComando.Registrar(
                comando.UsuarioId.Trim(), "CierreContable.Registrar", "CierreContable",
                _fecha.Hoy, true, cierre.Id.ToString(), null, sucursal.Codigo), ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cierre.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
