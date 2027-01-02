using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaComiteYDesembolsoViewModel
{
    [RelayCommand]
    private void AgregarGarantePropuesto()
    {
        if (!FormatosOperativos.TryParseUuid(SocioGarantePropuestoId, out var socioId)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(PctBloqueoGaranteTexto, out var millonesimas, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el identificador del socio garante y un porcentaje de bloqueo válido.");
            return;
        }

        var etiqueta = GaranteEncontrado is { EsSocio: true } encontrado
            ? $"{encontrado.NombreCompleto} ({encontrado.Identificacion})"
            : string.Empty;
        GarantesPropuestos.Add(new FilaGarantePropuesto(
            socioId.ToString("D"),
            millonesimas,
            FormatosOperativos.FormatearPorcentaje(millonesimas),
            etiqueta));
        GaranteEncontrado = null;
        _textoGaranteConfirmado = null;
        BuscadorGarante.Texto = string.Empty;
        IdentificacionGaranteBusqueda = string.Empty;
        SocioGarantePropuestoId = PctBloqueoGaranteTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarGarantePropuesto()
    {
        if (GaranteSeleccionado is { } g)
        {
            GarantesPropuestos.Remove(g);
            GaranteSeleccionado = null;
        }
    }

    [RelayCommand]
    private Task ConcederCreditoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeConceder)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudConcesionId) ? Canal.Operativo.UltimaSolicitudCreditoId : SolicitudConcesionId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || MetodoAmortizacion is not { } metodo
            || string.IsNullOrWhiteSpace(NumeroPagare)
            || string.IsNullOrWhiteSpace(CustodioPagare)
            || string.IsNullOrWhiteSpace(ParroquiaDestinoId)
            || ParroquiaDestinoId.Trim().Length > 30
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoPagareId, out var archivoPagareId)
            || !FormatosOperativos.TryParseCentavos(CargosInicialesTexto, out var cargosCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique solicitud, método de amortización, pagaré, custodio y identificador de parroquia.");
            return Task.CompletedTask;
        }

        var primerVenc = string.Empty;
        if (!string.IsNullOrWhiteSpace(FechaPrimerVencimiento))
        {
            if (!DateOnly.TryParseExact(FechaPrimerVencimiento.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f))
            {
                PublicarAviso(TipoNotificacion.Error, "La fecha del primer vencimiento debe usar formato DD/MM/AAAA.");
                return Task.CompletedTask;
            }

            primerVenc = f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var solicitud = new ConcederCreditoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            MetodoAmortizacion = metodo.Valor,
            NumeroPagare = NumeroPagare.Trim(),
            CustodioPagare = CustodioPagare.Trim(),
            ParroquiaDestinoId = ParroquiaDestinoId.Trim(),
            NumeroOperacion = NumeroOperacion.Trim(),
            TipoTitulo = TipoTitulo,
            ArchivoPagareId = archivoPagareId,
            FechaPrimerVencimiento = primerVenc,
            CargosInicialesCentavos = cargosCentavos,
            DestinoFinanciero = DestinoFinanciero.Trim(),
            ActividadDestino = ActividadDestino.Trim(),
            PeriodicidadPago = "MENSUAL",
            TipoOrigen = TipoOrigen,
            OrigenOperacion = "PROPIO",
            TipoOperacion = "CREDITO",
            CondicionMujerEmprendedora = CondicionMef,
            ClaseGarantia = ClaseGarantia,
        };
        solicitud.Garantes.AddRange(GarantesPropuestos.Select(static g => new GaranteCreditoEntradaContrato
        {
            SocioGaranteId = g.SocioGaranteId,
            PctBloqueoMillonesimas = g.PctBloqueoMillonesimas,
        }));

        return EjecutarEscrituraAsync(
            "D5.ConcederCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .ConcederCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Credito is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo conceder el crédito." },
            r =>
            {
                var c = r.Credito!;
                Canal.Operativo.UltimoCreditoId = c.CreditoId;
                Canal.Operativo.UltimoNumeroOperacionCredito = c.NumeroOperacion;
                CreditoDesembolsoId = c.CreditoId;
                ResumenCreditoConcedido = $"Operación {c.NumeroOperacion} ({EstadoListadoCredito.DesdeCodigo(c.Estado).Etiqueta}) · Bruto {FormatosOperativos.FormatearDolares(c.MontoCentavos)} · "
                    + $"Encaje {FormatosOperativos.FormatearDolares(c.RetencionEncajeCentavos)} · Neto {FormatosOperativos.FormatearDolares(c.FlujoNetoEntregadoCentavos)} · "
                    + $"Tasa nominal {FormatosOperativos.FormatearPorcentaje(c.TasaNominalAnualMillonesimas)} · {c.NumeroCuotas} cuotas";
                _cuotas.Clear();
                _cuotas.AddRange(c.TablaAmortizacion.Select(static q => new FilaCuotaAmortizacionTabla(
                    q.Numero,
                    q.Vencimiento,
                    q.DiasPeriodo,
                    FormatosOperativos.FormatearDolares(q.CapitalCentavos),
                    FormatosOperativos.FormatearDolares(q.InteresCentavos),
                    FormatosOperativos.FormatearDolares(q.TotalCuotaCentavos),
                    FormatosOperativos.FormatearDolares(q.SaldoCapitalDespuesCentavos),
                    q.Estado)));
                PaginadorTablaAmortizacion.RefrescarFuente(_cuotas);
                PublicarAviso(TipoNotificacion.Exito, $"Crédito concedido: {c.NumeroOperacion}.");
            },
            ct);
    }

    [RelayCommand]
    private void DesembolsarCredito()
    {
        if (!PuedeEditar || !PuedeDesembolsar)
        {
            return;
        }

        var credTexto = string.IsNullOrWhiteSpace(CreditoDesembolsoId) ? Canal.Operativo.UltimoCreditoId : CreditoDesembolsoId;
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoDesembolsoId) ? Canal.Operativo.TurnoActivoId : TurnoDesembolsoId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId)
            || CanalDesembolso is not { } canal
            || !FormatosOperativos.TryParseUuidOpcional(CuentaAhorroDesembolsoId, out var cuentaAhorroId)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaInstitucionalDesembolsoId, out var cuentaInstId)
            || !FormatosOperativos.TryParseCentavos(OtrosDescuentosTexto, out var otrosDescuentos, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(MontoAdicionalNovacionTexto, out var adicionalNovacion, permitirCero: true)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionDesembolsoId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorDesembolso, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de crédito, canal de desembolso, montos no negativos y identificadores opcionales.");
            return;
        }

        var solicitud = new DesembolsarCreditoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            CanalDesembolso = canal.Valor,
            CuentaAhorroId = cuentaAhorroId,
            TurnoId = turnoId,
            CuentaInstitucionalId = cuentaInstId,
            EvidenciaOrdenPago = EvidenciaOrdenPago.Trim(),
            OtrosDescuentosCentavos = otrosDescuentos,
            MontoAdicionalNovacionCentavos = adicionalNovacion,
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
            DocumentoSoporte = DocumentoSoporteDesembolso.Trim(),
        };

        if (!string.IsNullOrWhiteSpace(BeneficiarioFinalLicitud) || !string.IsNullOrWhiteSpace(OrigenFondosLicitud))
        {
            if (!FormatosOperativos.TryParseUuidOpcional(ArchivoLicitudId, out var archivoLicId))
            {
                PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de licitud no es válido.");
                return;
            }

            solicitud.FormularioLicitud = new FormularioLicitudDesembolsoEntradaContrato
            {
                BeneficiarioFinal = BeneficiarioFinalLicitud.Trim(),
                OrigenFondos = OrigenFondosLicitud.Trim(),
                DestinoFondos = DestinoFondosLicitud.Trim(),
                Forma = FormaLicitud,
                ArchivoId = archivoLicId,
            };
        }

        var resumen = $"Operación: Desembolso de crédito\nReferencia del crédito: {FormatosOperativos.ReferenciaCortaUuid(solicitud.CreditoId)}\nCanal: {canal.Etiqueta}\n"
            + $"Otros descuentos: {FormatosOperativos.FormatearDolares(otrosDescuentos)}";

        PrepararConfirmacion(
            "Confirmar desembolso de crédito",
            "Verifique el crédito, canal y descuentos antes de enviar la operación financiera.",
            resumen,
            "Confirmar desembolso",
            token => EnviarDesembolsoAsync(solicitud, token),
            () => PuedeDesembolsar);
    }

    private Task EnviarDesembolsoAsync(DesembolsarCreditoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D5.DesembolsarCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .DesembolsarCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Desembolso is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo desembolsar el crédito." },
            r =>
            {
                var d = r.Desembolso!;
                if (d.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = d.SolicitudAprobacionId;
                    SolicitudAprobacionDesembolsoId = d.SolicitudAprobacionId;
                    ResumenDesembolso = $"Pendiente doble firma · Solicitud {FormatosOperativos.ReferenciaCortaUuid(d.SolicitudAprobacionId)}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Desembolso pendiente de doble firma ({FormatosOperativos.ReferenciaCortaUuid(d.SolicitudAprobacionId)}).");
                    return;
                }

                ResumenDesembolso = $"Comp. {d.Comprobante} · Asiento {d.NumeroAsiento} · Neto {FormatosOperativos.FormatearDolares(d.ValorNetoCentavos)} · "
                    + $"Canal {EstadoListadoCredito.EtiquetaCanal(d.CanalDesembolso)} · Estado {EstadoListadoCredito.DesdeCodigo(d.EstadoCredito).Etiqueta}";
                PublicarAviso(TipoNotificacion.Exito, $"Crédito desembolsado · Comprobante {d.Comprobante}.");
            },
            ct);

    [RelayCommand]
    private void AnularCreditoConcedido()
    {
        if (!PuedeEditar || !PuedeDesembolsar)
        {
            return;
        }

        var credTexto = string.IsNullOrWhiteSpace(CreditoDesembolsoId) ? Canal.Operativo.UltimoCreditoId : CreditoDesembolsoId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId) || string.IsNullOrWhiteSpace(MotivoAnulacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador del crédito concedido y el motivo de anulación.");
            return;
        }

        var solicitud = new AnularCreditoConcedidoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            Motivo = MotivoAnulacion.Trim(),
        };

        PrepararConfirmacion(
            "Confirmar anulación de crédito concedido",
            "Esta acción anulará el crédito antes del desembolso y liberará los bloqueos de garantes.",
            $"Referencia del crédito: {FormatosOperativos.ReferenciaCortaUuid(solicitud.CreditoId)}\nMotivo: {solicitud.Motivo}",
            "Anular crédito",
            token => EnviarAnulacionAsync(solicitud, token),
            () => PuedeDesembolsar);
    }

    private Task EnviarAnulacionAsync(AnularCreditoConcedidoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D5.AnularCreditoConcedido",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .AnularCreditoConcedidoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Credito is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo anular el crédito concedido." },
            r =>
            {
                var c = r.Credito!;
                ResumenAnulacion = $"Operación {c.NumeroOperacion} ({EstadoListadoCredito.DesdeCodigo(c.EstadoCredito).Etiqueta}) · Bloqueos liberados: {c.BloqueosLiberados} ({FormatosOperativos.FormatearDolares(c.MontoBloqueosLiberadosCentavos)})";
                PublicarAviso(TipoNotificacion.Exito, $"Crédito concedido anulado ({c.NumeroOperacion}).");
            },
            ct);

}
