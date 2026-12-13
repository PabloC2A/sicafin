using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Socios;

namespace SICAFIN.Aplicacion.Socios;

public sealed partial class ServicioLiquidarHaberes
{
    private const string OperacionCompensar = "D3.CompensarCargosLiquidacion";

    private sealed record PlanCompensacion(
        Guid TipoId, Guid ComponenteId, Guid? ProductoId,
        Guid? SolicitudPendienteId = null, Guid? SolicitudAprobadaId = null);

    private async Task<Resultado<PlanCompensacion>> PrepararCompensacion(
        ITransaccionUnidadDeTrabajo tx, LiquidarHaberesComando comando, CuentaAhorro cuenta,
        ContextoLiquidacionSocio contexto, LiquidacionHaberes liquidacion, DateOnly fecha, Guid actorId, CancellationToken ct)
    {
        var tipo = await _liquidaciones.ObtenerTipoTransaccionIdPorCodigo(tx, TipoTransaccion.CompensacionCargos, ct)
            .ConfigureAwait(false);
        if (tipo is null)
        {
            return Error.Funcional("E-TES-TIPO-NO-CONFIGURADO", "Configure la compensación de cargos sin efectivo y su matriz contable antes de liquidar.");
        }

        var producto = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        var componente = ResolverComponenteCuenta(cuenta, producto?.Componente.ComponenteId ?? Guid.Empty);
        var plan = new PlanCompensacion(tipo.Value, componente, cuenta.ProductoId ?? producto?.Producto.ProductoId);
        var regla = await _cuentas.ObtenerReglaDobleFirmaTipoTransaccion(tx, plan.TipoId, ct).ConfigureAwait(false);
        if (regla is null || componente == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Tes013, "No se pudo determinar el componente o la regla de firma para compensar.");
        }

        var monto = liquidacion.DeudasCompensadas.Centavos;
        if (!comando.SolicitudCompensacionId.HasValue
            && (!regla.Value.RequiereDobleFirma || monto < regla.Value.MontoDobleFirma.Centavos))
        {
            return plan;
        }

        if (!comando.AdmiteFirmaCompensacion && !comando.SolicitudCompensacionId.HasValue)
        {
            return Error.Funcional(CodigosError.Tes013, "La compensación requiere la aprobación de un supervisor.");
        }

        var matriz = await _contabilizar.ResolverImputacion(tx, new ContextoMatrizContable(
            plan.TipoId, fecha, "CAPITAL", plan.ProductoId), ct).ConfigureAwait(false);
        if (matriz.EsFallo)
        {
            return matriz.Error;
        }

        var payload = JsonSerializer.Serialize(new
        {
            version = 1,
            tipoOperacion = OperacionCompensar,
            cuenta.CuentaAhorroId,
            cuenta.SocioId,
            plan.TipoId,
            plan.ComponenteId,
            plan.ProductoId,
            montoCentavos = monto,
            fechaOperativa = fecha,
            solicitanteId = actorId,
            liquidacion.FechaPerdidaCalidad,
            liquidacion.FechaLimite,
            saldo = liquidacion.SaldoAhorro.Centavos,
            intereses = liquidacion.InteresPendiente.Centavos,
            retencion = liquidacion.RetencionGarantia.Centavos,
            deudaCreditos = contexto.DeudaCreditos.Centavos,
            contexto.CargosPendientes,
            devengos = contexto.DevengosPendientesIds.Order(),
            matriz = matriz.Valor,
        }, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        var referencia = cuenta.SocioId.ToString("D");
        if (comando.SolicitudCompensacionId is { } solicitudId)
        {
            var firma = await _cuentas.ObtenerSolicitudAprobacionRetiro(tx, solicitudId, ct).ConfigureAwait(false);
            if (firma is not { Estado: "APROBADA", Consumida: false, AprobadorId: { } aprobador }
                || aprobador == actorId || firma.SolicitanteId != actorId)
            {
                return Error.Funcional(CodigosError.Tes013, "Se requiere una solicitud aprobada por otra persona y aún sin utilizar.");
            }

            if (firma.Operacion != OperacionCompensar || firma.Tabla != TablaTransaccion || firma.RegistroId != referencia
                || firma.IntencionFinancieraId is null || firma.TipoOperacionIntencion != OperacionCompensar
                || firma.SolicitanteIdIntencion != actorId || firma.CuentaIdIntencion != cuenta.CuentaAhorroId
                || firma.ComponenteIdIntencion != componente || firma.TurnoIdIntencion.HasValue
                || firma.FechaOperativaIntencion != fecha || firma.MontoCentavosIntencion != monto || firma.HuellaIntencion != huella)
            {
                return Error.Funcional(CodigoErrorIntencionDistinta, "La compensación ha cambiado. Solicite una nueva firma.");
            }

            return plan with { SolicitudAprobadaId = solicitudId };
        }

        var intencionId = Guid.CreateVersion7();
        var pendiente = Guid.CreateVersion7();
        var ahora = _reloj.GetUtcNow();
        await _cuentas.RegistrarIntencionYSolicitudAprobacion(tx,
            new IntencionFinancieraRetiroEntrada(intencionId, 1, OperacionCompensar, cuenta.CuentaAhorroId,
                componente, monto, null, fecha, actorId, payload, huella, ahora),
            new SolicitudAprobacionRetiroEntrada(pendiente, OperacionCompensar, TablaTransaccion,
                referencia, actorId, ahora, intencionId), ct).ConfigureAwait(false);
        return plan with { SolicitudPendienteId = pendiente };
    }

    private async Task<Resultado> CompensarCargosAsync(
        ITransaccionUnidadDeTrabajo tx, CuentaAhorro cuenta, ContextoLiquidacionSocio contexto,
        LiquidacionHaberes liquidacion, PlanCompensacion plan, DateOnly fecha, CancellationToken ct)
    {
        var monto = liquidacion.DeudasCompensadas;
        var solicitud = new SolicitudContabilizacion(
            plan.TipoId, monto, $"Compensación de cargos por liquidación de haberes {cuenta.NumeroCuenta}",
            SocioId: cuenta.SocioId, DocumentoSoporte: liquidacion.LiquidacionId.ToString("D"), FechaContable: fecha,
            SolicitudAprobacionId: plan.SolicitudAprobadaId,
            Partidas: [new PartidaAContabilizar(monto, Componente: "CAPITAL", ProductoId: plan.ProductoId,
                SocioId: cuenta.SocioId, Referencia: cuenta.NumeroCuenta)]);
        var contable = await _contabilizar.EjecutarEnTransaccion(tx, solicitud, ct).ConfigureAwait(false);
        if (contable.EsFallo)
        {
            return contable.Error;
        }

        var debito = cuenta.AplicarCompensacionLiquidacion(
            Guid.CreateVersion7(), contable.Valor.TransaccionId, plan.ComponenteId, monto, fecha);
        if (debito.EsFallo)
        {
            return debito.Error;
        }

        return await _liquidaciones.AplicarCompensacionCargosSocio(
            tx, cuenta, debito.Valor, contexto.CargosPendientes, ct).ConfigureAwait(false);
    }
}
