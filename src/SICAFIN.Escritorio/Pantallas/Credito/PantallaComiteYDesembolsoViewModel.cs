using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Voto individual de un vocal agregado para resolver en comité de crédito.</summary>
public sealed record FilaVotoComiteEntrada(
    string DignatarioId,
    DecisionVotoComiteContrato Decision,
    string DecisionEtiqueta,
    bool ConflictoInteres);

/// <summary>Garante solidario propuesto antes de conceder el crédito.</summary>
public sealed record FilaGarantePropuesto(
    string SocioGaranteId,
    long PctBloqueoMillonesimas,
    string PorcentajeTexto);

/// <summary>Cuota de la tabla de amortización generada al conceder un crédito.</summary>
public sealed record FilaCuotaAmortizacionTabla(
    int Numero,
    string Vencimiento,
    int DiasPeriodo,
    string Capital,
    string Interes,
    string TotalCuota,
    string SaldoCapitalDespues,
    string Estado);

/// <summary>Comité de crédito, concesión con tabla de amortización, desembolso y anulación.</summary>
public sealed partial class PantallaComiteYDesembolsoViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaCuotaAmortizacionTabla> _cuotas = [];

    /// <inheritdoc />
    public string Titulo => "Comité, concesión y desembolso";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        "d5.resolver_solicitud_en_comite",
        "d5.conceder_credito",
        "d5.desembolsar_credito",
    ];

    internal override string RolRequerido => "OFICIAL_CREDITO";

    public IReadOnlyList<OpcionDecisionVoto> DecisionesVoto { get; } =
    [
        new(DecisionVotoComiteContrato.DecisionVotoComiteAprueba, "Aprueba"),
        new(DecisionVotoComiteContrato.DecisionVotoComiteNiega, "Niega"),
        new(DecisionVotoComiteContrato.DecisionVotoComiteCondiciona, "Condiciona"),
    ];

    public IReadOnlyList<OpcionMetodoAmortizacion> MetodosAmortizacion { get; } =
    [
        new(MetodoAmortizacionContrato.MetodoAmortizacionFrances, "Francés (cuota constante)"),
        new(MetodoAmortizacionContrato.MetodoAmortizacionAleman, "Alemán (capital constante)"),
    ];

    public IReadOnlyList<string> TiposTitulo { get; } = ["PAGARE", "LETRA"];
    public IReadOnlyList<string> TiposOrigenOperacion { get; } = ["NUEVA", "NOVACION", "REFINANCIAMIENTO", "REESTRUCTURACION"];
    public IReadOnlyList<string> ClasesGarantia { get; } = ["GQ", "GR"];
    public IReadOnlyList<string> CondicionesMujerEmprendedora { get; } = ["NA", "MEF", "MEN"];

    public IReadOnlyList<OpcionCanalDesembolso> CanalesDesembolso { get; } =
    [
        new(CanalDesembolsoContrato.CanalDesembolsoCuentaAhorro, "Cuenta de ahorro del socio"),
        new(CanalDesembolsoContrato.CanalDesembolsoOrdenPago, "Orden de pago / cuenta institucional"),
        new(CanalDesembolsoContrato.CanalDesembolsoEfectivo, "Efectivo en ventanilla"),
    ];

    public IReadOnlyList<string> FormasLicitud { get; } = ["EFECTIVO", "TRANSFERENCIA"];

    public ObservableCollection<FilaVotoComiteEntrada> VotosComite { get; } = [];
    public ObservableCollection<FilaGarantePropuesto> GarantesPropuestos { get; } = [];
    public PaginadorLista<FilaCuotaAmortizacionTabla> PaginadorTablaAmortizacion { get; } = new(10);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeComite { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeConceder { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeDesembolsar { get; private set; } = true;

    // --- Tab 0: Comité ---
    [ObservableProperty] public partial string SolicitudComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPresentacionComite { get; private set; } = string.Empty;
    [ObservableProperty] public partial string SesionComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroResolucionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string TextoResolucionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string AbstencionesComiteTexto { get; set; } = "0";
    [ObservableProperty] public partial bool VotoSecretoComite { get; set; }
    [ObservableProperty] public partial string ArchivoActaComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoNegacionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExcepcionJustificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExcepcionPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string DignatarioVotoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionDecisionVoto? DecisionVotoActual { get; set; }
    [ObservableProperty] public partial bool ConflictoInteresVoto { get; set; }
    [ObservableProperty] public partial FilaVotoComiteEntrada? VotoSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenResolucionComite { get; private set; } = string.Empty;

    // --- Tab 1: Concesión ---
    [ObservableProperty] public partial string SolicitudConcesionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionMetodoAmortizacion? MetodoAmortizacion { get; set; }
    [ObservableProperty] public partial string NumeroPagare { get; set; } = string.Empty;
    [ObservableProperty] public partial string CustodioPagare { get; set; } = string.Empty;
    [ObservableProperty] public partial string ParroquiaDestinoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroOperacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTitulo { get; set; } = "PAGARE";
    [ObservableProperty] public partial string ArchivoPagareId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaPrimerVencimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string CargosInicialesTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string DestinoFinanciero { get; set; } = string.Empty;
    [ObservableProperty] public partial string ActividadDestino { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoOrigen { get; set; } = "NUEVA";
    [ObservableProperty] public partial string ClaseGarantia { get; set; } = "GQ";
    [ObservableProperty] public partial string CondicionMef { get; set; } = "NA";
    [ObservableProperty] public partial string SocioGarantePropuestoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PctBloqueoGaranteTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaGarantePropuesto? GaranteSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenCreditoConcedido { get; private set; } = string.Empty;

    // --- Tab 2: Desembolso y anulación ---
    [ObservableProperty] public partial string CreditoDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCanalDesembolso? CanalDesembolso { get; set; }
    [ObservableProperty] public partial string CuentaAhorroDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaInstitucionalDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciaOrdenPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string OtrosDescuentosTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string MontoAdicionalNovacionTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string SolicitudAprobacionDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorDesembolso { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporteDesembolso { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinalLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string FormaLicitud { get; set; } = "EFECTIVO";
    [ObservableProperty] public partial string ArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenDesembolso { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MotivoAnulacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAnulacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.resolver_solicitud_en_comite"),
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.conceder_credito"),
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.desembolsar_credito"));
    }

    internal void EstablecerAutorizacion(bool puedeComite, bool puedeConceder, bool puedeDesembolsar)
    {
        PuedeComite = puedeComite;
        PuedeConceder = puedeConceder;
        PuedeDesembolsar = puedeDesembolsar;
        IndicePestana = puedeComite ? 0 : puedeConceder ? 1 : 2;
    }

    partial void OnSolicitudComiteIdChanged(string value) => ResumenPresentacionComite = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudCreditoId))
        {
            SolicitudComiteId = Canal.Operativo.UltimaSolicitudCreditoId;
            SolicitudConcesionId = Canal.Operativo.UltimaSolicitudCreditoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId))
        {
            CreditoDesembolsoId = Canal.Operativo.UltimoCreditoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaCuentaAhorroId))
        {
            CuentaAhorroDesembolsoId = Canal.Operativo.UltimaCuentaAhorroId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoDesembolsoId = Canal.Operativo.TurnoActivoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId))
        {
            SolicitudAprobacionDesembolsoId = Canal.Operativo.UltimaSolicitudAprobacionId;
        }
    }

    [RelayCommand]
    private Task PresentarAComiteAsync(CancellationToken ct)
    {
        var texto = string.IsNullOrWhiteSpace(SolicitudComiteId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudComiteId;
        if (!FormatosOperativos.TryParseUuid(texto, out var solicitudId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de solicitud para presentar al comité.");
            return Task.CompletedTask;
        }

        var solTexto = solicitudId.ToString("D");
        SolicitudComiteId = solTexto;
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeComite,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .PresentarSolicitudAComiteAsync(
                        new PresentarSolicitudAComiteSolicitud { SolicitudId = solTexto },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Presentacion is not null,
            static r => r.Error,
            r =>
            {
                var p = r.Presentacion!;
                Canal.Operativo.UltimaSolicitudCreditoId = p.SolicitudId;
                ResumenPresentacionComite = $"{p.TipoOrgano} · Firmas requeridas: {p.FirmasRequeridas} · "
                    + $"Monto {FormatosOperativos.FormatearDolares(p.MontoCentavos)} · Riesgo {p.RiesgoEvaluado} · "
                    + $"Recomendación {p.RecomendacionAnalisis} · Expediente completo: {(p.ExpedienteCompleto ? "Sí" : "No")} · "
                    + $"Sobreendeudado: {(p.Sobreendeudado ? "Sí" : "No")} · Vinculado: {(p.SocioVinculado ? "Sí" : "No")}";
            },
            () => ResumenPresentacionComite = string.Empty,
            static () => false,
            "No se pudo presentar la solicitud al comité.",
            ct);
    }

    [RelayCommand]
    private void AgregarVotoComite()
    {
        if (!FormatosOperativos.TryParseUuid(DignatarioVotoId, out var dignatario) || DecisionVotoActual is not { } decision)
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el identificador del dignatario y su decisión.");
            return;
        }

        VotosComite.Add(new FilaVotoComiteEntrada(
            dignatario.ToString("D"),
            decision.Valor,
            decision.Etiqueta,
            ConflictoInteresVoto));
        DignatarioVotoId = string.Empty;
        ConflictoInteresVoto = false;
    }

    [RelayCommand]
    private void QuitarVotoComite()
    {
        if (VotoSeleccionado is { } voto)
        {
            VotosComite.Remove(voto);
            VotoSeleccionado = null;
        }
    }

    [RelayCommand]
    private Task ResolverEnComiteAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeComite)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudComiteId) ? Canal.Operativo.UltimaSolicitudCreditoId : SolicitudComiteId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseUuid(SesionComiteId, out var sesionId)
            || string.IsNullOrWhiteSpace(NumeroResolucionComite)
            || string.IsNullOrWhiteSpace(TextoResolucionComite)
            || !FormatosOperativos.TryParseEntero(AbstencionesComiteTexto, 0, 100, out var abstenciones)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoActaComiteId, out var archivoActaId)
            || VotosComite.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese solicitud, sesión, número/texto de resolución y al menos un voto.");
            return Task.CompletedTask;
        }

        var solicitud = new ResolverSolicitudEnComiteSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            SesionId = sesionId.ToString("D"),
            NumeroResolucion = NumeroResolucionComite.Trim(),
            TextoResolucion = TextoResolucionComite.Trim(),
            Abstenciones = abstenciones,
            VotoSecreto = VotoSecretoComite,
            ArchivoActaId = archivoActaId,
            MotivoNegacion = MotivoNegacionComite.Trim(),
        };
        solicitud.Votos.AddRange(VotosComite.Select(static v => new VotoComiteEntradaContrato
        {
            DignatarioId = v.DignatarioId,
            Decision = v.Decision,
            ConflictoInteres = v.ConflictoInteres,
        }));
        if (!string.IsNullOrWhiteSpace(ExcepcionJustificacion) || !string.IsNullOrWhiteSpace(ExcepcionPolitica))
        {
            solicitud.ExcepcionSobreendeudamiento = new ExcepcionSobreendeudamientoEntradaContrato
            {
                Justificacion = ExcepcionJustificacion.Trim(),
                PoliticaExceptuada = ExcepcionPolitica.Trim(),
            };
        }

        return EjecutarEscrituraAsync(
            "D5.ResolverSolicitudEnComite",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .ResolverSolicitudEnComiteAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resolucion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo resolver la solicitud en comité." },
            r =>
            {
                var res = r.Resolucion!;
                Canal.Operativo.UltimaSolicitudCreditoId = res.SolicitudId;
                SolicitudConcesionId = res.SolicitudId;
                ResumenResolucionComite = $"Resolución {res.NumeroResolucion} ({res.EstadoSolicitud}) · A favor {res.VotosFavor} · "
                    + $"En contra {res.VotosContra} · Abstenciones {res.Abstenciones}";
                PublicarAviso(TipoNotificacion.Exito, $"Resolución de comité registrada: {res.EstadoSolicitud}.");
            },
            ct);
    }

    [RelayCommand]
    private void AgregarGarantePropuesto()
    {
        if (!FormatosOperativos.TryParseUuid(SocioGarantePropuestoId, out var socioId)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(PctBloqueoGaranteTexto, out var millonesimas, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el identificador del socio garante y un porcentaje de bloqueo válido.");
            return;
        }

        GarantesPropuestos.Add(new FilaGarantePropuesto(
            socioId.ToString("D"),
            millonesimas,
            FormatosOperativos.FormatearPorcentaje(millonesimas)));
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
            || !FormatosOperativos.TryParseUuid(ParroquiaDestinoId, out var parroquiaId)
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
            ParroquiaDestinoId = parroquiaId.ToString("D"),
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
                ResumenCreditoConcedido = $"Operación {c.NumeroOperacion} ({c.Estado}) · Bruto {FormatosOperativos.FormatearDolares(c.MontoCentavos)} · "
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

        var resumen = $"Operación: Desembolso de crédito\nCrédito ID: {solicitud.CreditoId}\nCanal: {canal.Etiqueta}\n"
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
                    ResumenDesembolso = $"Pendiente doble firma · Solicitud {d.SolicitudAprobacionId}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Desembolso pendiente de doble firma ({d.SolicitudAprobacionId}).");
                    return;
                }

                ResumenDesembolso = $"Comp. {d.Comprobante} · Asiento {d.NumeroAsiento} · Neto {FormatosOperativos.FormatearDolares(d.ValorNetoCentavos)} · "
                    + $"Canal {d.CanalDesembolso} · Estado {d.EstadoCredito}";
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
            $"Crédito ID: {solicitud.CreditoId}\nMotivo: {solicitud.Motivo}",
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
                ResumenAnulacion = $"Operación {c.NumeroOperacion} ({c.EstadoCredito}) · Bloqueos liberados: {c.BloqueosLiberados} ({FormatosOperativos.FormatearDolares(c.MontoBloqueosLiberadosCentavos)})";
                PublicarAviso(TipoNotificacion.Exito, $"Crédito concedido anulado ({c.NumeroOperacion}).");
            },
            ct);

    protected override void AlCambiarUsuario() => base.AlCambiarUsuario();

    protected override void AlLiberar() => base.AlLiberar();

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        SolicitudComiteId = ResumenPresentacionComite = SesionComiteId = NumeroResolucionComite = TextoResolucionComite =
            ArchivoActaComiteId = MotivoNegacionComite = ExcepcionJustificacion = ExcepcionPolitica = DignatarioVotoId =
            ResumenResolucionComite = string.Empty;
        AbstencionesComiteTexto = "0";
        VotoSecretoComite = ConflictoInteresVoto = false;
        DecisionVotoActual = null;
        VotoSeleccionado = null;
        VotosComite.Clear();

        SolicitudConcesionId = NumeroPagare = CustodioPagare = ParroquiaDestinoId = NumeroOperacion =
            ArchivoPagareId = FechaPrimerVencimiento = DestinoFinanciero = ActividadDestino =
            SocioGarantePropuestoId = PctBloqueoGaranteTexto = ResumenCreditoConcedido = string.Empty;
        MetodoAmortizacion = null;
        TipoTitulo = "PAGARE";
        CargosInicialesTexto = "0.00";
        TipoOrigen = "NUEVA";
        ClaseGarantia = "GQ";
        CondicionMef = "NA";
        GaranteSeleccionado = null;
        GarantesPropuestos.Clear();
        _cuotas.Clear();
        PaginadorTablaAmortizacion.RefrescarFuente(_cuotas);

        CreditoDesembolsoId = CuentaAhorroDesembolsoId = TurnoDesembolsoId = CuentaInstitucionalDesembolsoId =
            EvidenciaOrdenPago = SolicitudAprobacionDesembolsoId = AprobadoPorDesembolso = DocumentoSoporteDesembolso =
            BeneficiarioFinalLicitud = OrigenFondosLicitud = DestinoFondosLicitud = ArchivoLicitudId =
            ResumenDesembolso = MotivoAnulacion = ResumenAnulacion = string.Empty;
        CanalDesembolso = null;
        OtrosDescuentosTexto = "0.00";
        MontoAdicionalNovacionTexto = "0.00";
        FormaLicitud = "EFECTIVO";
    }

    public sealed record OpcionDecisionVoto(DecisionVotoComiteContrato Valor, string Etiqueta);
    public sealed record OpcionMetodoAmortizacion(MetodoAmortizacionContrato Valor, string Etiqueta);
    public sealed record OpcionCanalDesembolso(CanalDesembolsoContrato Valor, string Etiqueta);
}
