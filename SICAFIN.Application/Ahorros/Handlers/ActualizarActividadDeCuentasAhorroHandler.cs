using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Proceso de inactividad (ver <see cref="ActualizarActividadDeCuentasAhorro"/>). Los días se cuentan desde la última
/// actividad de la cuenta (depósito, retiro o transferencia); los tres pasos se evalúan en orden para cada cuenta, así que
/// una cuenta atrasada puede pasar a dormida o a abandonada en la misma corrida. Todo queda en una sola unidad de trabajo:
/// un asiento que no se puede hacer detiene el lote sin guardar nada.
/// </summary>
internal sealed class ActualizarActividadDeCuentasAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IProductoAhorroRepositorio productos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICargoRepositorio catalogo,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<ActualizarActividadDeCuentasAhorro, ResumenActividadDeCuentas>
{
    public async Task<Resultado<ResumenActividadDeCuentas>> Handle(
        ActualizarActividadDeCuentasAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var usuario = comando.UsuarioId.Trim();
        var hoy = fecha.Hoy;
        var contexto = new ContabilizadorDeAhorro.Contexto(asientos, plan, periodos, roles, cierres);
        var cobro = new ContextoCobroCargo(cuentas, cargosCuenta, catalogo, asientos, plan, periodos, roles, cierres);
        var retencion = new RetencionPorCuenta(impuestos);
        var inactividadPorProducto = new Dictionary<Guid, InactividadAhorro?>();
        int inactivadas = 0, dormidas = 0, abandonadas = 0, cobrados = 0, omitidos = 0, abandonosOmitidos = 0;

        foreach (var cuenta in await cuentas.ListarActivasAsync(ct))
        {
            ct.ThrowIfCancellationRequested();

            // Un depósito a plazo no sigue la inactividad, y una cuenta bloqueada la maneja su bloqueo.
            if (cuenta.EsPlazoFijo || cuenta.TieneBloqueo)
                continue;

            if (!inactividadPorProducto.TryGetValue(cuenta.ProductoAhorroId, out var inactividad))
            {
                var producto = await productos.ObtenerPorIdAsync(cuenta.ProductoAhorroId, ct);
                inactividad = producto is { Inactividad.SeguimientoActivo: true } ? producto.Inactividad : null;
                inactividadPorProducto[cuenta.ProductoAhorroId] = inactividad;
            }

            if (inactividad is null)
                continue;

            var dias = hoy.DayNumber - cuenta.FechaUltimaActividad.DayNumber;

            try
            {
                if (cuenta.Actividad == ActividadDeCuenta.Normal && dias >= inactividad.DiasAInactiva)
                {
                    cuenta.MarcarInactiva();
                    inactivadas++;
                    var (hechos, sinCobrar) = await CobrarSinActividadAsync(cobro, cuenta, usuario, hoy, ct);
                    cobrados += hechos;
                    omitidos += sinCobrar;
                }

                if (cuenta.Actividad == ActividadDeCuenta.Inactiva && dias >= inactividad.DiasADormida)
                {
                    cuenta.MarcarDormida();
                    dormidas++;
                }

                if (cuenta.Actividad == ActividadDeCuenta.Dormida && dias >= inactividad.DiasAAbandono)
                {
                    // Con fondos retenidos o en sobregiro la cuenta no se abandona: sigue dormida y se informa.
                    if (cuenta.FondosRetenidos > 0 || cuenta.Saldo < 0)
                    {
                        abandonosOmitidos++;
                    }
                    else
                    {
                        var abandono = await AbandonarAsync(contexto, retencion, cuenta, usuario, hoy, ct);
                        if (!abandono.EsExitoso)
                            return Resultado<ResumenActividadDeCuentas>.Fallido(abandono.Errores);
                        abandonadas++;
                    }
                }
            }
            catch (DomainException ex)
            {
                // Una cuenta que no cumple su transición deja memoria a medias: el lote no se guarda.
                return DomainError.BusinessRule(
                    $"No se pudo actualizar la actividad de la cuenta {cuenta.NumeroCuenta}: {ex.Message}");
            }

            cuenta.EstablecerModificadoPor(usuario);
            cuentas.Actualizar(cuenta);
        }

        await uow.GuardarCambiosAsync(ct);
        return new ResumenActividadDeCuentas(inactivadas, dormidas, abandonadas, cobrados, omitidos, abandonosOmitidos);
    }

    /// <summary>
    /// Cobra los cargos «sin actividad» de la cuenta que pasó a inactiva, sobre su saldo. Cada cargo es independiente: el
    /// que no tiene saldo o cuyo asiento se rechazaría se cuenta como omitido y no frena a los demás.
    /// </summary>
    private async Task<(int Cobrados, int Omitidos)> CobrarSinActividadAsync(
        ContextoCobroCargo contexto, CuentaAhorro cuenta, string usuario, DateOnly hoy, CancellationToken ct)
    {
        int cobrados = 0, omitidos = 0;
        foreach (var cargo in await cargosCuenta.ListarActivosAsync(cuenta.Id, MomentoCargo.SinActividad, ct))
        {
            var monto = cargo.CalcularComisionPorEvento(cuenta.Saldo);
            if (monto <= 0)
                continue;

            if (monto > cuenta.SaldoDisponible)
            {
                omitidos++;
                continue;
            }

            var asentable = await CobroCargoAhorro.ValidarAsientoAsync(contexto, cuenta, cargo, monto, usuario, hoy, ct);
            if (!asentable.EsExitoso)
            {
                omitidos++;
                continue;
            }

            var cobro = await CobroCargoAhorro.CobrarAsync(contexto, cuenta, cargo, monto, usuario, hoy, ct);
            if (!cobro.EsExitoso)
            {
                omitidos++;
                continue;
            }

            cobrados++;
        }

        return (cobrados, omitidos);
    }

    /// <summary>
    /// Abandona la cuenta dormida: abona el interés causado hasta hoy, pasa el saldo al pasivo por cuentas inactivas, cierra
    /// la cuenta y da de baja sus cargos vigentes. Es una sola secuencia dentro de la unidad de trabajo del lote.
    /// </summary>
    private async Task<Resultado<int>> AbandonarAsync(
        ContabilizadorDeAhorro.Contexto contexto,
        RetencionPorCuenta retencion,
        CuentaAhorro cuenta,
        string usuario,
        DateOnly hoy,
        CancellationToken ct)
    {
        var tramo = await retencion.TramoAsync(cuenta, hoy, ct);
        if (!tramo.EsExitoso)
            return Resultado<int>.Fallido(tramo.Errores);

        var vigentes = await cargosCuenta.ListarActivosAsync(cuenta.Id, null, ct);
        var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(contexto, cuenta, hoy, tramo.Valor, usuario, ct);
        if (!liquidado.EsExitoso)
            return Resultado<int>.Fallido(liquidado.Errores);

        var movimiento = cuenta.Abandonar(hoy, usuario);
        if (movimiento is not null)
        {
            var asentado = await ContabilizadorDeAhorro.AsentarAsync(
                contexto, cuenta, ContabilizadorDeAhorro.DeMovimiento(movimiento), MapeoRolProducto.CanalPorDefecto,
                usuario, $"Abandono {cuenta.NumeroCuenta}", ct: ct);
            if (!asentado.EsExitoso)
                return Resultado<int>.Fallido(asentado.Errores);
        }

        CargosAlCerrar.DarDeBaja(cargosCuenta, vigentes, hoy, usuario);
        return 1;
    }
}
