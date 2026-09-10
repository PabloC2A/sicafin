using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class AbrirCuentaAporteHandler
    : IManejadorComando<AbrirCuentaAporte, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IProductoAporteRepositorio _productos;
    private readonly ISucursalRepositorio _sucursales;
    private readonly ISecuenciaCuenta _secuencias;
    private readonly ICuentaAporteRepositorio _cuentas;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public AbrirCuentaAporteHandler(
        IClienteRepositorio clientes,
        IProductoAporteRepositorio productos,
        ISucursalRepositorio sucursales,
        ISecuenciaCuenta secuencias,
        ICuentaAporteRepositorio cuentas,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _clientes = clientes;
        _productos = productos;
        _sucursales = sucursales;
        _secuencias = secuencias;
        _cuentas = cuentas;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(AbrirCuentaAporte comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que apertura es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se abren cuentas a clientes activos.");

        var producto = await _productos.ObtenerPorIdAsync(comando.ProductoAporteId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de aporte", comando.ProductoAporteId);
        if (!producto.Activo)
            return DomainError.BusinessRule("El producto de aporte no está activo.");

        var sucursal = await _sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        try
        {
            var secuencial = await _secuencias.SiguienteAsync("APO", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("APO", sucursal.Codigo, secuencial);

            if (await _cuentas.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe la cuenta '{numero}'.");

            var cuenta = CuentaAporte.Abrir(numero, cliente.Id, producto.Id,
                sucursal.Id, producto.ValorNominal, _fecha.Hoy);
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
