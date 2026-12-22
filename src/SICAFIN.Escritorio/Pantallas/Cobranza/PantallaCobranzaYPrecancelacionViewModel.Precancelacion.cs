using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCobranzaYPrecancelacionViewModel
{
    public string CorteSimulacion => _simulacionVigente is { Respuesta: var simulacion }
        ? $"Operación {simulacion.NumeroOperacion} · Corte {FechaVisible.Formatear(simulacion.FechaCorte)}"
        : string.Empty;

    public string CapitalAbonadoVisible => FormatosOperativos.FormatearDolares(_simulacionVigente?.Respuesta.CapitalAbonado?.Centavos ?? 0);
    public string SaldoSimuladoVisible => FormatosOperativos.FormatearDolares(_simulacionVigente?.Respuesta.CapitalPendienteResultante?.Centavos ?? 0);
    public string TotalSimuladoVisible => FormatosOperativos.FormatearDolares(_simulacionVigente?.Respuesta.TotalAPagar?.Centavos ?? 0);

    [RelayCommand]
    private async Task SimularPrecancelacionAsync(CancellationToken ct)
    {
        if (!IntentarLeerParametrosPrecancelacion(out var creditoId, out var numeroOperacion, out var abonoCentavos, out var recalculo))
        {
            return;
        }

        var esTotal = PrecancelacionTotal;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeVerPrecancelacion,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .SimularPrecancelacionAsync(
                        new SimularPrecancelacionSolicitud
                        {
                            CreditoId = creditoId,
                            NumeroOperacion = numeroOperacion,
                            Total = esTotal,
                            MontoAbonoCapital = new Dinero { Centavos = abonoCentavos },
                            Recalculo = recalculo,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Simulacion is not null,
            static r => r.Error,
            r =>
            {
                var s = r.Simulacion!;
                _simulacionVigente = new SimulacionVigente(s, creditoId, numeroOperacion, esTotal, abonoCentavos, recalculo);
                TieneSimulacionVigente = true;
                Canal.Operativo.UltimoCreditoId = s.CreditoId;
                Canal.Operativo.UltimoNumeroOperacionCredito = s.NumeroOperacion;
                ResumenSimulacion =
                    $"Operación {s.NumeroOperacion} · Corte {FechaVisible.Formatear(s.FechaCorte)} · Modalidad {(s.Total ? "Total" : $"Parcial ({EtiquetaOpcion(OpcionesRecalculo, s.Recalculo)})")} · " +
                    $"Capital anterior: {FormatosOperativos.FormatearDolares(s.CapitalPendienteAnterior?.Centavos ?? 0)} · Capital abonado: {FormatosOperativos.FormatearDolares(s.CapitalAbonado?.Centavos ?? 0)} · Saldo resultante: {FormatosOperativos.FormatearDolares(s.CapitalPendienteResultante?.Centavos ?? 0)} · " +
                    $"Interés devengado: {FormatosOperativos.FormatearDolares(s.InteresDevengadoAlCorte?.Centavos ?? 0)} · Mora: {FormatosOperativos.FormatearDolares(s.MoraPendiente?.Centavos ?? 0)} · Penalidad: {FormatosOperativos.FormatearDolares(s.Penalidad?.Centavos ?? 0)} · " +
                    $"Total a pagar: {FormatosOperativos.FormatearDolares(s.TotalAPagar?.Centavos ?? 0)} · Cuotas: {s.CuotasPendientesAnteriores} → {s.CuotasPendientesResultantes} · Vencimiento: {FechaVisible.Formatear(s.NuevaFechaVencimiento)}";
                PublicarAviso(TipoNotificacion.Informacion,
                    $"Simulación lista ({s.NumeroOperacion}): total a pagar {FormatosOperativos.FormatearDolares(s.TotalAPagar?.Centavos ?? 0)}.");
            },
            InvalidarSimulacion,
            () => TieneSimulacionVigente,
            "No se pudo simular la precancelación del crédito.",
            ct);
    }

    [RelayCommand]
    private void PrecancelarCredito()
    {
        if (!PuedePrecancelar)
        {
            PublicarAviso(TipoNotificacion.Error, "Su perfil no tiene permiso para ejecutar precancelaciones.");
            return;
        }

        if (!IntentarLeerParametrosPrecancelacion(out var creditoId, out var numeroOperacion, out var abonoCentavos, out var recalculo))
        {
            return;
        }

        var simulacion = _simulacionVigente;
        if (simulacion is null
            || !string.Equals(simulacion.CreditoIdInput, creditoId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(simulacion.NumeroOperacionInput, numeroOperacion, StringComparison.Ordinal)
            || simulacion.Total != PrecancelacionTotal
            || simulacion.AbonoCentavos != abonoCentavos
            || !string.Equals(simulacion.Recalculo, recalculo, StringComparison.Ordinal))
        {
            InvalidarSimulacion();
            PublicarAviso(TipoNotificacion.Error, "Simule primero la precancelación con los parámetros actuales antes de confirmar.");
            return;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoPrecancelacionId) ? Canal.Operativo.TurnoActivoId : TurnoPrecancelacionId;
        var solAprobTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionPrecancelacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionPrecancelacionId;
        if (!FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(solAprobTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorPrecancelacion, out var aprobadoPor)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoLicitudId, out var archivoLicitudId))
        {
            PublicarAviso(TipoNotificacion.Error, "Uno de los identificadores opcionales (turno, doble firma, aprobador o archivo de licitud) es inválido.");
            return;
        }

        var solicitud = new PrecancelarCreditoSolicitud
        {
            CreditoId = simulacion.Respuesta.CreditoId,
            NumeroOperacion = simulacion.Respuesta.NumeroOperacion,
            Total = simulacion.Total,
            MontoAbonoCapital = new Dinero { Centavos = simulacion.AbonoCentavos },
            Recalculo = simulacion.Recalculo,
            TurnoId = turnoId,
            CanalCodigo = "VENTANILLA",
            DocumentoSoporte = DocumentoSoportePrecancelacion.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
            CodigoTipoTransaccion = "PAGO_CRE",
        };

        if (!string.IsNullOrWhiteSpace(BeneficiarioFinalLicitud)
            || !string.IsNullOrWhiteSpace(OrigenFondosLicitud)
            || !string.IsNullOrWhiteSpace(DestinoFondosLicitud)
            || archivoLicitudId.Length > 0)
        {
            solicitud.FormularioLicitud = new FormularioLicitudPrecancelacionContrato
            {
                BeneficiarioFinal = BeneficiarioFinalLicitud.Trim(),
                OrigenFondos = OrigenFondosLicitud.Trim(),
                DestinoFondos = DestinoFondosLicitud.Trim(),
                Forma = string.IsNullOrWhiteSpace(FormaLicitud) ? "EFECTIVO" : FormaLicitud,
                ArchivoId = archivoLicitudId,
            };
        }

        var totalPagar = FormatosOperativos.FormatearDolares(simulacion.Respuesta.TotalAPagar?.Centavos ?? 0);
        var capitalAbonado = FormatosOperativos.FormatearDolares(simulacion.Respuesta.CapitalAbonado?.Centavos ?? 0);
        var resumenModal =
            $"Operación: {simulacion.Respuesta.NumeroOperacion}\n" +
            $"Modalidad: {(simulacion.Total ? "Precancelación total" : $"Abono extraordinario ({EtiquetaOpcion(OpcionesRecalculo, simulacion.Recalculo)})")}\n" +
            $"Capital abonado: {capitalAbonado}\n" +
            $"Total a pagar: {totalPagar}";

        PrepararConfirmacion(
            "Confirmar precancelación de crédito",
            "Verifique el crédito, la modalidad y el total a pagar antes de registrar la precancelación.",
            resumenModal,
            "Precancelar crédito",
            token => EnviarPrecancelacionAsync(solicitud, token),
            () => PuedePrecancelar && ReferenceEquals(_simulacionVigente, simulacion));
    }

    private Task EnviarPrecancelacionAsync(PrecancelarCreditoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D6.PrecancelarCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .PrecancelarCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Precancelacion is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo ejecutar la precancelación." },
            r =>
            {
                var p = r.Precancelacion!;
                Canal.Operativo.UltimoCreditoId = p.CreditoId;
                Canal.Operativo.UltimoNumeroOperacionCredito = p.NumeroOperacion;
                if (p.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = p.SolicitudAprobacionId;
                    SolicitudAprobacionPrecancelacionId = p.SolicitudAprobacionId;
                    ResumenPrecancelacion = $"Precancelación pendiente de doble firma · Operación {p.NumeroOperacion}";
                    PublicarAviso(TipoNotificacion.Advertencia, "La precancelación requiere doble firma antes de aplicarse.");
                    return;
                }

                InvalidarSimulacion();
                ResumenPrecancelacion =
                    $"Comprobante {p.Comprobante} · Asiento {p.NumeroAsiento} · Total pagado {FormatosOperativos.FormatearDolares(p.TotalPagado?.Centavos ?? 0)} · Estado {EtiquetaEstado(p.EstadoCreditoResultante)} · " +
                    $"Garantías liberadas: {p.GarantiasRealesLiberadas} · Bloqueos liberados: {p.BloqueosAhorroLiberados} ({FormatosOperativos.FormatearDolares(p.MontoBloqueosLiberados?.Centavos ?? 0)})";
                PublicarAviso(TipoNotificacion.Exito, $"Precancelación registrada ({p.Comprobante}).");
            },
            ct);

    private bool IntentarLeerParametrosPrecancelacion(
        out string creditoId,
        out string numeroOperacion,
        out long abonoCentavos,
        out string recalculo)
    {
        creditoId = string.Empty;
        numeroOperacion = NumeroOperacionPrecancelacion.Trim();
        abonoCentavos = 0;
        recalculo = string.IsNullOrWhiteSpace(RecalculoActual) ? "REDUCE_PLAZO" : RecalculoActual;

        if (!FormatosOperativos.TryParseUuidOpcional(CreditoPrecancelacion, out creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del crédito para precancelar es inválido.");
            return false;
        }

        if (creditoId.Length == 0 && numeroOperacion.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un crédito vigente para simular la precancelación.");
            return false;
        }

        if (!PrecancelacionTotal && !FormatosOperativos.TryParseCentavos(MontoAbonoCapitalTexto, out abonoCentavos))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un monto positivo en USD para el abono parcial a capital.");
            return false;
        }

        return true;
    }

    private void InvalidarSimulacion()
    {
        _simulacionVigente = null;
        TieneSimulacionVigente = false;
        ResumenSimulacion = string.Empty;
    }
}
