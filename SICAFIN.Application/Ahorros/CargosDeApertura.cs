using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Cargos del producto en la apertura de una cuenta: se asignan a la cuenta y los de activación se cobran al abrirla.
/// La cuenta toma una foto de cada cargo del producto, salvo los de fecha específica (que
/// piden fecha propia y se asignan después), y los de activación se cobran en el acto contra el saldo depositado.
/// Todo en la unidad de trabajo de la apertura: si el depósito no alcanza para la activación, la cuenta no se abre.
/// </summary>
internal static class CargosDeApertura
{
    public static async Task<Resultado<int?>> AplicarAsync(
        ContextoCobroCargo contexto,
        ProductoAhorro producto,
        CuentaAhorro cuenta,
        string usuarioId,
        DateOnly hoy,
        CancellationToken ct)
    {
        if (producto.Cargos.Count == 0)
            return (int?)null;

        var asignados = new List<(CargoCuentaAhorro Cargo, Cargo Definicion)>();
        foreach (var asociado in producto.Cargos)
        {
            var definicion = await contexto.Catalogo.ObtenerPorIdAsync(asociado.CargoId, ct);
            if (definicion is null)
                return DomainError.BusinessRule(
                    $"El producto '{producto.Nombre}' tiene un cargo que ya no existe en el catálogo.");

            if (definicion.Momento == MomentoCargo.FechaEspecifica)
                continue;

            var cargo = CargoCuentaAhorro.Asignar(cuenta.Id, definicion, cuenta.FechaApertura, hoy);
            cargo.EstablecerCreadoPor(usuarioId);
            asignados.Add((cargo, definicion));
        }

        // Antes de tocar nada: el depósito debe cubrir todos los cargos de activación sin pasar del piso de la cuenta.
        var activacion = asignados.Where(a => a.Cargo.Momento == MomentoCargo.ActivacionCuenta).ToList();
        var totalActivacion = activacion.Sum(a => a.Cargo.MontoPendiente);
        if (totalActivacion > cuenta.SaldoDisponible)
            return DomainError.BusinessRule(
                $"El depósito inicial (${Math.Max(cuenta.SaldoDisponible, 0m):N2} disponible) no cubre los cargos de " +
                $"activación del producto " +
                $"(${totalActivacion:N2}): {string.Join(", ", activacion.Select(a => a.Cargo.Nombre))}.");

        foreach (var (cargo, _) in asignados)
            await contexto.CargosCuenta.AgregarAsync(cargo, ct);

        foreach (var (cargo, definicion) in activacion)
        {
            // La definición ya está leída: no se consulta el catálogo otra vez por cada cargo de activación.
            var cobro = await CobroCargoAhorro.CobrarAsync(
                contexto, cuenta, cargo, cargo.MontoPendiente, usuarioId, hoy, ct, definicion);
            if (!cobro.EsExitoso)
                return cobro;
        }

        return asignados.Count;
    }
}
