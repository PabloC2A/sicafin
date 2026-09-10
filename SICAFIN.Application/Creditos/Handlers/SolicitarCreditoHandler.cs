using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class SolicitarCreditoHandler
    : IManejadorComando<SolicitarCredito, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IProductoCreditoRepositorio _productos;
    private readonly ISucursalRepositorio _sucursales;
    private readonly ISecuenciaCuenta _secuencias;
    private readonly ICreditoRepositorio _creditos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public SolicitarCreditoHandler(
        IClienteRepositorio clientes,
        IProductoCreditoRepositorio productos,
        ISucursalRepositorio sucursales,
        ISecuenciaCuenta secuencias,
        ICreditoRepositorio creditos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _clientes = clientes;
        _productos = productos;
        _sucursales = sucursales;
        _secuencias = secuencias;
        _creditos = creditos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(SolicitarCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se otorgan créditos a clientes activos.");

        var producto = await _productos.ObtenerPorIdAsync(comando.ProductoCreditoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de crédito", comando.ProductoCreditoId);
        if (!producto.Activo)
            return DomainError.BusinessRule("El producto de crédito no está activo.");

        var sucursal = await _sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        try
        {
            var secuencial = await _secuencias.SiguienteAsync("CRE", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("CRE", sucursal.Codigo, secuencial);

            if (await _creditos.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe el crédito '{numero}'.");

            var credito = Credito.Solicitar(numero, cliente.Id, producto.Id, sucursal.Id,
                cliente.OficialId, producto.TasaInteresAnual, producto.TasaMoraAnual,
                producto.MontoMinimo, producto.MontoMaximo, producto.PlazoMaximoMeses,
                producto.RequiereGarante, comando.Monto, comando.PlazoMeses, _fecha.Hoy,
                producto.BaseMoraAnualDias);
            credito.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _creditos.AgregarAsync(credito, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
