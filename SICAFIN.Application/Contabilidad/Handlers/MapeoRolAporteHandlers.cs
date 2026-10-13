using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoRolAporteHandler(
    IMapeoRolAporteRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IProductoAporteRepositorio productos,
    IMedioPagoRepositorio mediosPago,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearMapeoRolAporte, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearMapeoRolAporte comando, CancellationToken ct)
    {
        if (await productos.ObtenerPorIdAsync(comando.ProductoAporteId, ct) is null)
            return DomainError.NotFound(nameof(ProductoAporte), comando.ProductoAporteId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, comando.Rol.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        var canal = comando.MedioPagoId ?? MapeoRolAporte.CanalPorDefecto;
        if (canal != MapeoRolAporte.CanalPorDefecto && await mediosPago.ObtenerPorIdAsync(canal, ct) is null)
            return DomainError.NotFound(nameof(MedioPago), canal);

        var existente = await mapeos.ObtenerAsync(comando.ProductoAporteId, comando.Rol, canal, ct);
        if (existente is not null)
            return DomainError.Conflict(
                $"Ya existe una cuenta para el rol '{comando.Rol}' en ese canal de pago.");

        try
        {
            var mapeo = MapeoRolAporte.Crear(
                comando.ProductoAporteId, comando.Rol, comando.CuentaCodigo, comando.MedioPagoId);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await mapeos.AgregarAsync(mapeo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}

internal sealed class ActualizarMapeoRolAporteHandler(
    IMapeoRolAporteRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarMapeoRolAporte, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarMapeoRolAporte comando, CancellationToken ct)
    {
        var mapeo = await mapeos.ObtenerPorIdAsync(comando.MapeoId, ct);
        if (mapeo is null)
            return DomainError.NotFound("Mapeo de rol de aporte", comando.MapeoId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, mapeo.Rol.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        try
        {
            mapeo.CambiarCuenta(comando.CuentaCodigo);
            mapeo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            mapeos.Actualizar(mapeo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}

internal sealed class ListarMapeosRolAporteHandler(IMapeoRolAporteRepositorio mapeos)
    : IManejadorConsulta<ListarMapeosRolAporte, IReadOnlyList<MapeoRolAporteDto>>
{
    public async Task<Resultado<IReadOnlyList<MapeoRolAporteDto>>> Handle(
        ListarMapeosRolAporte consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarPorProductoAsync(consulta.ProductoAporteId, ct);
        IReadOnlyList<MapeoRolAporteDto> dtos = lista
            .Select(m => new MapeoRolAporteDto(
                m.Id, m.ProductoAporteId, m.Rol.ToString(),
                m.MedioPagoId == MapeoRolAporte.CanalPorDefecto ? null : m.MedioPagoId,
                m.CuentaCodigo))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<MapeoRolAporteDto>>.Exitoso(dtos);
    }
}
