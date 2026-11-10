using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class GuardarMapeosContablesProductoHandler(
    IMapeoRolProductoRepositorio ahorro, IMapeoRolCreditoRepositorio credito,
    IMapeoRolAporteRepositorio aporte, ICuentaContableRepositorio cuentas,
    IProductoAhorroRepositorio productosAhorro, IProductoCreditoRepositorio productosCredito,
    IProductoAporteRepositorio productosAporte, IUnitOfWork unitOfWork)
    : IManejadorComando<GuardarMapeosContablesProducto, Guid>
{
    public async Task<Resultado<Guid>> Handle(GuardarMapeosContablesProducto comando, CancellationToken ct)
    {
        if (comando.ProductoId == Guid.Empty || string.IsNullOrWhiteSpace(comando.UsuarioId)
            || comando.Cuentas is null || comando.Cuentas.Count == 0)
            return DomainError.Invalid("El producto, el usuario y al menos una cuenta son obligatorios.");

        switch (comando.Tipo)
        {
            case "Ahorro":
                if (await productosAhorro.ObtenerPorIdAsync(comando.ProductoId, ct) is null)
                    return DomainError.NotFound(nameof(ProductoAhorro), comando.ProductoId);
                return await Guardar<RolContableAhorro, MapeoRolProducto>(comando,
                    r => r.TiposPermitidos(), (r, token) => ahorro.ObtenerAsync(comando.ProductoId, r, MapeoRolProducto.CanalPorDefecto, token),
                    (r, c) => MapeoRolProducto.Crear(comando.ProductoId, r, c), ahorro.AgregarAsync, ahorro.Actualizar,
                    (m, c) => m.CambiarCuenta(c), ct);
            case "Credito":
                if (await productosCredito.ObtenerPorIdAsync(comando.ProductoId, ct) is null)
                    return DomainError.NotFound(nameof(ProductoCredito), comando.ProductoId);
                return await Guardar<RolContableCredito, MapeoRolCredito>(comando,
                    r => r.TiposPermitidos(), (r, token) => credito.ObtenerAsync(comando.ProductoId, r, MapeoRolCredito.CanalPorDefecto, token),
                    (r, c) => MapeoRolCredito.Crear(comando.ProductoId, r, c), credito.AgregarAsync, credito.Actualizar,
                    (m, c) => m.CambiarCuenta(c), ct);
            case "Aporte":
                if (await productosAporte.ObtenerPorIdAsync(comando.ProductoId, ct) is null)
                    return DomainError.NotFound(nameof(ProductoAporte), comando.ProductoId);
                return await Guardar<RolContableAporte, MapeoRolAporte>(comando,
                    r => r.TiposPermitidos(), (r, token) => aporte.ObtenerAsync(comando.ProductoId, r, MapeoRolAporte.CanalPorDefecto, token),
                    (r, c) => MapeoRolAporte.Crear(comando.ProductoId, r, c), aporte.AgregarAsync, aporte.Actualizar,
                    (m, c) => m.CambiarCuenta(c), ct);
            default:
                return DomainError.Invalid("El tipo de producto contable no es válido.");
        }
    }

    private async Task<Resultado<Guid>> Guardar<TRol, TMapeo>(GuardarMapeosContablesProducto comando,
        Func<TRol, IReadOnlySet<TipoCuenta>> tipos, Func<TRol, CancellationToken, Task<TMapeo?>> obtener,
        Func<TRol, string, TMapeo> crear, Func<TMapeo, CancellationToken, Task> agregar,
        Action<TMapeo> actualizar, Action<TMapeo, string> cambiar, CancellationToken ct)
        where TRol : struct, Enum where TMapeo : EntidadBase
    {
        var roles = new HashSet<TRol>();
        var cambios = new List<(TRol Rol, string Codigo, TMapeo? Existente)>();
        foreach (var cuenta in comando.Cuentas)
        {
            if (cuenta is null || !Enum.TryParse<TRol>(cuenta.Rol, out var rol)
                || !Enum.IsDefined(rol) || rol.ToString() != cuenta.Rol || !roles.Add(rol))
                return DomainError.Invalid("Hay un rol contable inválido o repetido.");
            if (string.IsNullOrWhiteSpace(cuenta.CuentaCodigo))
                return DomainError.Invalid("El código de cuenta es obligatorio.");
            if (await ValidacionCuentaMapeo.ValidarAsync(cuentas, cuenta.CuentaCodigo, tipos(rol), ct) is { } error)
                return error;
            cambios.Add((rol, cuenta.CuentaCodigo, await obtener(rol, ct)));
        }

        try
        {
            foreach (var cambio in cambios)
            {
                if (cambio.Existente is null)
                {
                    var mapeo = crear(cambio.Rol, cambio.Codigo);
                    mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());
                    await agregar(mapeo, ct);
                }
                else
                {
                    cambiar(cambio.Existente, cambio.Codigo);
                    cambio.Existente.EstablecerModificadoPor(comando.UsuarioId.Trim());
                    actualizar(cambio.Existente);
                }
            }
            await unitOfWork.GuardarCambiosAsync(ct);
            return comando.ProductoId;
        }
        catch (DomainException ex)
        {
            unitOfWork.DescartarCambios();
            return DomainError.Invalid(ex.Message);
        }
    }
}
