using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class SolicitarCreditoHandler(
    IClienteRepositorio clientes,
    IProductoCreditoRepositorio productos,
    ISucursalRepositorio sucursales,
    ISecuenciaCuenta secuencias,
    ICreditoRepositorio creditos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<SolicitarCredito, Guid>
{

    public async Task<Resultado<Guid>> Handle(SolicitarCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se otorgan créditos a clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoCreditoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de crédito", comando.ProductoCreditoId);
        if (!producto.Activo)
            return DomainError.BusinessRule("El producto de crédito no está activo.");

        var sucursal = await sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        try
        {
            var secuencial = await secuencias.SiguienteAsync("CRE", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("CRE", sucursal.Codigo, secuencial);

            if (await creditos.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe el crédito '{numero}'.");

            var credito = Credito.Solicitar(numero, cliente.Id, producto.Id, sucursal.Id,
                cliente.OficialId, producto.TasaInteresAnual, producto.TasaMoraAnual,
                producto.MontoMinimo, producto.MontoMaximo, producto.PlazoMaximoMeses,
                producto.RequiereGarante, comando.Monto, comando.PlazoMeses, fecha.Hoy,
                producto.BaseMoraAnualDias);
            credito.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await creditos.AgregarAsync(credito, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
