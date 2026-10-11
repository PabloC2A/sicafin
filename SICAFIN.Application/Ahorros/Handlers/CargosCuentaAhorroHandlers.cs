using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class AsignarCargoACuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoRepositorio catalogo,
    ICargoCuentaAhorroRepositorio cargos,
    IUnitOfWork uow,
    IFechaOperativa fecha,
    IUsuarioActual usuario)
    : IManejadorComando<AsignarCargoACuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AsignarCargoACuentaAhorro c, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada; no admite cargos.");

        var definicion = await catalogo.ObtenerPorIdAsync(c.CargoId, ct);
        if (definicion is null)
            return DomainError.NotFound("Cargo", c.CargoId);

        // Pactar un valor distinto del catálogo es un descuento (o un recargo) igual que exonerar, que exige
        // ContabilidadRegistrar: el cajero no lo logra por esta vía asignando 0,01 en vez del monto del catálogo.
        if (c.Valor is { } valor && valor != definicion.Monto && !usuario.Tiene(Permisos.ContabilidadRegistrar))
            return DomainError.BusinessRule(
                "Asignar el cargo con un valor distinto del catálogo exige el permiso de registro contable.");

        try
        {
            // Fineract: el cargo de activación solo se asigna antes de activar la cuenta y se cobra al activarla.
            if (definicion.Momento == MomentoCargo.ActivacionCuenta)
                return DomainError.BusinessRule(
                    "El cargo de activación se cobra al abrir la cuenta; no se asigna a una cuenta ya abierta.");

            var vigentes = await cargos.ListarActivosAsync(cuenta.Id, null, ct);

            // Un mismo cargo dos veces cobraría doble (salvo los de fecha específica, que se asignan por fecha).
            if (definicion.Momento != MomentoCargo.FechaEspecifica && vigentes.Any(v => v.CargoId == definicion.Id))
                return DomainError.Conflict($"La cuenta ya tiene el cargo '{definicion.Nombre}'.");

            // Fineract (multiple.annual.fee.per.account.not.supported): un solo cargo anual por cuenta.
            if (definicion.Momento == MomentoCargo.Anual && vigentes.Any(v => v.Momento == MomentoCargo.Anual))
                return DomainError.Conflict("La cuenta ya tiene un cargo anual; solo se admite uno por cuenta.");

            var cargo = CargoCuentaAhorro.Asignar(
                cuenta.Id, definicion, cuenta.FechaApertura, fecha.Hoy,
                c.FechaVencimiento, c.Valor, c.MesCobro, c.DiaCobro, c.Intervalo);
            cargo.EstablecerCreadoPor(c.UsuarioId.Trim());

            await cargos.AgregarAsync(cargo, ct);
            await uow.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class PagarCargoCuentaAhorroHandler(
    ICargoCuentaAhorroRepositorio cargos,
    ICuentaAhorroRepositorio cuentas,
    ICargoRepositorio catalogo,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<PagarCargoCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(PagarCargoCuentaAhorro c, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(c.CargoCuentaId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo de la cuenta", c.CargoCuentaId);

        var cuenta = await cuentas.ObtenerPorIdAsync(cargo.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorros", cargo.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada; no admite cobros.");

        // Fineract (transaction.not.valid.cannot.pay.activation.time.charge.is.automated).
        if (cargo.Momento == MomentoCargo.ActivacionCuenta)
            return DomainError.BusinessRule("El cargo de activación se cobra automáticamente al abrir la cuenta.");

        if (cargo.Momento.EsPorEvento())
            return DomainError.BusinessRule(
                $"El cargo '{cargo.Nombre}' se cobra solo cuando ocurre el evento ({cargo.Momento}).");

        try
        {
            var contexto = new ContextoCobroCargo(cuentas, cargos, catalogo, asientos, plan, periodos, mapeos, cierres);
            var monto = c.Monto ?? cargo.MontoPendiente;
            var cobro = await CobroCargoAhorro.CobrarAsync(contexto, cuenta, cargo, monto, c.UsuarioId.Trim(), fecha.Hoy, ct);
            if (!cobro.EsExitoso)
                return Resultado<Guid>.Fallido(cobro.Errores);

            await uow.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class ExonerarCargoCuentaAhorroHandler(
    ICargoCuentaAhorroRepositorio cargos,
    ICuentaAhorroRepositorio cuentas,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<ExonerarCargoCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(ExonerarCargoCuentaAhorro c, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(c.CargoCuentaId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo de la cuenta", c.CargoCuentaId);

        var cuenta = await cuentas.ObtenerPorIdAsync(cargo.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorros", cargo.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada; no admite cambios en sus cargos.");

        try
        {
            cargo.Exonerar(c.Motivo, fecha.Hoy, c.UsuarioId.Trim());
            cargo.EstablecerModificadoPor(c.UsuarioId.Trim());
            cargos.Actualizar(cargo);
            await uow.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class InactivarCargoCuentaAhorroHandler(
    ICargoCuentaAhorroRepositorio cargos,
    ICuentaAhorroRepositorio cuentas,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<InactivarCargoCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(InactivarCargoCuentaAhorro c, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(c.CargoCuentaId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo de la cuenta", c.CargoCuentaId);

        var cuenta = await cuentas.ObtenerPorIdAsync(cargo.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorros", cargo.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada; no admite cambios en sus cargos.");

        try
        {
            cargo.Inactivar(fecha.Hoy);
            cargo.EstablecerModificadoPor(c.UsuarioId.Trim());
            cargos.Actualizar(cargo);
            await uow.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class PagarCargosVencidosAhorroHandler(
    ICargoCuentaAhorroRepositorio cargos,
    ICuentaAhorroRepositorio cuentas,
    ICargoRepositorio catalogo,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<PagarCargosVencidosAhorro, ResumenCargosVencidos>
{
    public async Task<Resultado<ResumenCargosVencidos>> Handle(PagarCargosVencidosAhorro c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var usuarioId = c.UsuarioId.Trim();
        var hoy = fecha.Hoy;
        var contexto = new ContextoCobroCargo(cuentas, cargos, catalogo, asientos, plan, periodos, mapeos, cierres);

        var vencidos = await cargos.ListarVencidosAsync(hoy, ct);
        var cuentasDelLote = new Dictionary<Guid, CuentaAhorro?>();
        int cobros = 0, sinSaldo = 0, rechazados = 0;
        decimal cobrado = 0m;

        foreach (var cargo in vencidos)
        {
            ct.ThrowIfCancellationRequested();

            if (!cuentasDelLote.TryGetValue(cargo.CuentaId, out var cuenta))
            {
                cuenta = await cuentas.ObtenerPorIdAsync(cargo.CuentaId, ct);
                cuentasDelLote[cargo.CuentaId] = cuenta;
            }

            if (cuenta is null || !cuenta.EstaActiva)
                continue;

            // Fineract (applyChargeDue): mientras el cargo siga vencido se cobra el pendiente; uno recurrente que
            // quedó atrasado se pone al día período por período.
            while (cargo.EstaVencido(hoy))
            {
                var monto = cargo.MontoPendiente;

                // Sin fondos: se omite este cargo (y queda vencido para la próxima corrida) sin tocar nada.
                if (monto > cuenta.Saldo)
                {
                    sinSaldo++;
                    break;
                }

                // Un asiento que se rechazaría (agencia con el día cerrado, cuenta de ingreso inactiva, sin mapeo) omite
                // este cargo sin mover nada, igual que la falta de saldo: no frena a los demás ni al cierre diario.
                var asentable = await CobroCargoAhorro.ValidarAsientoAsync(contexto, cuenta, cargo, monto, usuarioId, hoy, ct);
                if (!asentable.EsExitoso)
                {
                    rechazados++;
                    break;
                }

                try
                {
                    var cobro = await CobroCargoAhorro.CobrarAsync(contexto, cuenta, cargo, monto, usuarioId, hoy, ct);
                    if (!cobro.EsExitoso)
                        return Resultado<ResumenCargosVencidos>.Fallido(cobro.Errores);
                }
                catch (DomainException ex)
                {
                    // Un fallo que no es de saldo deja el cobro a medias en memoria: el lote no se guarda.
                    return DomainError.BusinessRule(
                        $"No se pudo cobrar '{cargo.Nombre}' de la cuenta {cuenta.NumeroCuenta}: {ex.Message}");
                }

                cobros++;
                cobrado += monto;
            }
        }

        await uow.GuardarCambiosAsync(ct);
        return new ResumenCargosVencidos(cobros, sinSaldo, cobrado, rechazados);
    }
}

internal sealed class ListarCargosCuentaAhorroHandler(ICargoCuentaAhorroRepositorio cargos)
    : IManejadorConsulta<ListarCargosCuentaAhorro, IReadOnlyList<Dtos.CargoCuentaAhorroDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CargoCuentaAhorroDto>>> Handle(
        ListarCargosCuentaAhorro consulta, CancellationToken ct)
    {
        var items = await cargos.ListarPorCuentaAsync(consulta.CuentaId, ct);
        return items.Select(AhorrosMapper.ADto).ToList().AsReadOnly();
    }
}
