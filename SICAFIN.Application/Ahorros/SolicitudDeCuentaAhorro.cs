using SICAFIN.Application.Productos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros;

/// <summary>Lo que se pide al solicitar una cuenta; los ajustes nulos significan «lo que dice el producto».</summary>
internal sealed record DatosSolicitudCuenta(
    Guid ClienteId,
    Guid ProductoAhorroId,
    TerminosAhorroDto? Ajustes = null,
    decimal? SaldoMinimoApertura = null,
    decimal? TasaInteresAnual = null,
    bool? RetieneImpuesto = null);

/// <summary>
/// Una solicitud ya validada y con sus términos resueltos, lista para registrarse. Separa «comprobar» de «registrar»
/// para que quien abre la cuenta con depósito pueda resolver la ventanilla antes de consumir el número de cuenta: una
/// apertura que falla no debe dejar números huérfanos.
/// </summary>
internal sealed record SolicitudPreparada(
    Cliente Cliente,
    ProductoAhorro Producto,
    Sucursal Sucursal,
    TerminosAhorro Terminos,
    decimal Tasa,
    bool RetieneImpuesto,
    Guid? GrupoImpuestoId);

/// <summary>
/// Solicitud de una cuenta de ahorro (<c>SavingsAccountAssembler.assembleFrom</c>): cada término sale del ajuste que
/// llegue y, si falta, del producto; el producto es el techo de lo que una cuenta puede pactar. Solo registra la
/// solicitud: no mueve dinero, y la aprobación y la activación son pasos propios.
/// </summary>
internal sealed class SolicitudDeCuentaAhorro(
    IClienteRepositorio clientes,
    IProductoAhorroRepositorio productos,
    ISucursalRepositorio sucursales,
    ISecuenciaCuenta secuencias,
    ICuentaAhorroRepositorio cuentas)
{
    public async Task<Resultado<SolicitudPreparada>> PrepararAsync(DatosSolicitudCuenta datos, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(datos.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", datos.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se abren cuentas a clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(datos.ProductoAhorroId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", datos.ProductoAhorroId);
        if (!producto.Activo)
            return DomainError.BusinessRule(
                "El producto de ahorro no está activo. Configure sus roles contables y habilítelo antes de abrir cuentas.");

        // Un plazo fijo se constituye con su plazo (ConstituirDpf, que exige el tipo): abierto como libreta, una cuenta
        // a la vista ganaría la tasa de un depósito.
        if (producto.Tipo == TipoProductoAhorro.PlazoFijo)
            return DomainError.BusinessRule("El producto es un depósito a plazo fijo: se constituye como DPF.");

        var sucursal = await sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        try
        {
            var terminos = TerminosAhorroMapper.Aplicar(
                producto.Terminos, datos.Ajustes, datos.SaldoMinimoApertura);
            terminos.ExigirDentroDeLoPermitidoPor(producto.Terminos);
            if (producto.Tipo != TipoProductoAhorro.Vista)
                terminos.ExigirAptoParaDeposito(producto.Tipo);

            var retiene = datos.RetieneImpuesto ?? producto.RetieneImpuesto;
            if (retiene && producto.GrupoImpuestoId is null)
                return DomainError.BusinessRule(
                    "El producto no retiene impuesto, así que la cuenta no puede retenerlo.");

            return new SolicitudPreparada(
                cliente, producto, sucursal, terminos, datos.TasaInteresAnual ?? producto.TasaInteresAnual,
                retiene, retiene ? producto.GrupoImpuestoId : null);
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }

    /// <summary>
    /// Toma el número de cuenta y registra la solicitud pendiente. Lanza <see cref="DomainException"/> si el dominio la
    /// rechaza; el llamador la convierte en resultado y no guarda.
    /// </summary>
    public async Task<Resultado<CuentaAhorro>> RegistrarAsync(
        SolicitudPreparada solicitud, string usuarioId, DateOnly hoy, CancellationToken ct)
    {
        var secuencial = await secuencias.SiguienteAsync("AHO", solicitud.Sucursal.Id, ct);
        var numero = GeneradorNumeroCuenta.Generar("AHO", solicitud.Sucursal.Codigo, secuencial);

        if (await cuentas.ObtenerPorNumeroAsync(numero, ct) is not null)
            return DomainError.Conflict($"Ya existe la cuenta '{numero}'.");

        var cuenta = CuentaAhorro.Solicitar(
            numero, solicitud.Cliente.Id, solicitud.Producto.Id, solicitud.Sucursal.Id, solicitud.Tasa, hoy,
            retieneImpuesto: solicitud.RetieneImpuesto, grupoImpuestoId: solicitud.GrupoImpuestoId,
            terminos: solicitud.Terminos);
        cuenta.EstablecerCreadoPor(usuarioId);
        await cuentas.AgregarAsync(cuenta, ct);
        return cuenta;
    }
}
