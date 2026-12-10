using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar una gestión de cobranza sin cargo al socio.</summary>
public sealed record FormularioRegistrarGestionCobranza(PantallaCobranzaYPrecancelacionViewModel Pantalla);

/// <summary>Fila de cartera vencida retornada por ConsultarMora.</summary>
public sealed record FilaCreditoMoraTabla(
    string CreditoId,
    string NumeroOperacion,
    string SocioId,
    string NumeroSocio,
    string NombreSocio,
    string SaldoCapital,
    string CapitalVencido,
    int DiasMora,
    int CuotasVencidas,
    string EstadoCartera,
    string EtapaSugerida,
    string ElegibleEtapaJudicial,
    string FechaVencimientoMasAntigua);

/// <summary>Consulta de cartera en mora, gestión de cobranza, diferimiento extraordinario y precancelación.</summary>
public sealed partial class PantallaCobranzaYPrecancelacionViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaCreditoMoraTabla> _creditosMora = [];
    private SimulacionVigente? _simulacionVigente;

    /// <inheritdoc />
    public string Titulo => "Cobranza, diferimiento y precancelación";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        "d6.gestionar_cobranza",
        "d6.precancelar_credito",
    ];

    internal override string? RolRequerido => null;

    public IReadOnlyList<string> EtapasCobranza { get; } = ["PREVENTIVA", "EXTRAJUDICIAL", "JUDICIAL"];

    public IReadOnlyList<string> MediosCobranza { get; } =
    [
        "RECORDATORIO_PREVIO",
        "LLAMADA",
        "VISITA",
        "NOTIFICACION_GARANTE",
        "DEMANDA",
    ];

    public IReadOnlyList<string> ResultadosCobranza { get; } =
    [
        "CONTACTADO",
        "COMPROMISO_PAGO",
        "PAGO",
        "SIN_CONTACTO",
        "NEGATIVA",
    ];

    public IReadOnlyList<string> OpcionesRecalculo { get; } = ["REDUCE_PLAZO", "REDUCE_CUOTA"];
    public IReadOnlyList<string> FormasLicitud { get; } = ["EFECTIVO", "TRANSFERENCIA"];

    public PaginadorLista<FilaCreditoMoraTabla> PaginadorMora { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeConsultarMora { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeGestionarCobranza { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeSimularPrecancelacion { get; private set; } = true;
    [ObservableProperty] public partial bool PuedePrecancelar { get; private set; } = true;

    public bool PuedeVerCobranza => PuedeConsultarMora || PuedeGestionarCobranza;
    public bool PuedeVerPrecancelacion => PuedeSimularPrecancelacion || PuedePrecancelar;

    // --- Tab 0: Cartera en mora y cobranza ---
    [ObservableProperty] public partial string FiltroCreditoMoraId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCorteMora { get; private set; } = string.Empty;
    [ObservableProperty] public partial FilaCreditoMoraTabla? CreditoMoraSeleccionado { get; set; }

    [ObservableProperty] public partial string CreditoGestionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EtapaCobranza { get; set; } = "PREVENTIVA";
    [ObservableProperty] public partial string MedioCobranza { get; set; } = "RECORDATORIO_PREVIO";
    [ObservableProperty] public partial string ResultadoCobranza { get; set; } = "CONTACTADO";
    [ObservableProperty] public partial string CompromisoPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroJuicio { get; set; } = string.Empty;
    [ObservableProperty] public partial string AbogadoPatrocinador { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsProrrogaOJustificacion { get; set; }
    [ObservableProperty] public partial string ArchivoRespaldoGestionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenGestion { get; private set; } = string.Empty;

    // --- Tab 1: Diferimiento extraordinario ---
    [ObservableProperty] public partial string CreditoDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MedidaDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DiasDiferimientoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoEvidenciaDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EvaluacionAfectacionRealizada { get; set; }
    [ObservableProperty] public partial bool TablaInformadaAlDeudor { get; set; }
    [ObservableProperty] public partial bool AceptacionEscritaDeudor { get; set; }
    [ObservableProperty] public partial string ResumenDiferimiento { get; private set; } = string.Empty;

    // --- Tab 2: Precancelación ---
    [ObservableProperty] public partial string CreditoPrecancelacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroOperacionPrecancelacion { get; set; } = string.Empty;
    [ObservableProperty] public partial bool PrecancelacionTotal { get; set; } = true;
    [ObservableProperty] public partial string MontoAbonoCapitalTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string RecalculoActual { get; set; } = "REDUCE_PLAZO";
    [ObservableProperty] public partial bool TieneSimulacionVigente { get; private set; }
    [ObservableProperty] public partial string ResumenSimulacion { get; private set; } = string.Empty;

    [ObservableProperty] public partial string TurnoPrecancelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoportePrecancelacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionPrecancelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorPrecancelacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinalLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string FormaLicitud { get; set; } = "EFECTIVO";
    [ObservableProperty] public partial string ArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPrecancelacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var puedeGestionarCobranza = sesion.PuedeOperar(sesion.EsOficialCredito, "d6.gestionar_cobranza");
        var puedePrecancelar = sesion.PuedeOperar(sesion.EsOficialCredito || sesion.EsCajero, "d6.precancelar_credito");
        EstablecerAutorizacion(
            sesion.EsAuditor || puedeGestionarCobranza,
            puedeGestionarCobranza,
            sesion.EsAuditor || puedePrecancelar,
            puedePrecancelar);
    }

    internal void EstablecerAutorizacion(
        bool puedeConsultarMora,
        bool puedeGestionarCobranza,
        bool puedeSimularPrecancelacion,
        bool puedePrecancelar)
    {
        PuedeConsultarMora = puedeConsultarMora;
        PuedeGestionarCobranza = puedeGestionarCobranza;
        PuedeSimularPrecancelacion = puedeSimularPrecancelacion;
        PuedePrecancelar = puedePrecancelar;
        OnPropertyChanged(nameof(PuedeVerCobranza));
        OnPropertyChanged(nameof(PuedeVerPrecancelacion));

        if (!PuedeVerCobranza && PuedeVerPrecancelacion)
        {
            IndicePestana = 2;
        }
        else if (IndicePestana == 1 && !PuedeGestionarCobranza)
        {
            IndicePestana = PuedeVerCobranza ? 0 : 2;
        }
        else if (IndicePestana == 2 && !PuedeVerPrecancelacion && PuedeVerCobranza)
        {
            IndicePestana = 0;
        }

        if (!PuedeVerPrecancelacion)
        {
            InvalidarSimulacion();
            CancelarConfirmacion();
        }
    }

    partial void OnCreditoMoraSeleccionadoChanged(FilaCreditoMoraTabla? value)
    {
        if (value is null)
        {
            return;
        }

        CreditoGestionId = value.CreditoId;
        CreditoDiferimientoId = value.CreditoId;
        CreditoPrecancelacion = value.CreditoId;
        NumeroOperacionPrecancelacion = value.NumeroOperacion;
        Canal.Operativo.UltimoCreditoId = value.CreditoId;
        Canal.Operativo.UltimoNumeroOperacionCredito = value.NumeroOperacion;
        if (EtapasCobranza.Contains(value.EtapaSugerida, StringComparer.Ordinal))
        {
            EtapaCobranza = value.EtapaSugerida;
        }
    }

    partial void OnCreditoPrecancelacionChanged(string value) => InvalidarSimulacion();
    partial void OnNumeroOperacionPrecancelacionChanged(string value) => InvalidarSimulacion();
    partial void OnPrecancelacionTotalChanged(bool value) => InvalidarSimulacion();
    partial void OnMontoAbonoCapitalTextoChanged(string value) => InvalidarSimulacion();
    partial void OnRecalculoActualChanged(string value) => InvalidarSimulacion();

    [RelayCommand]
    private void AbrirRegistrarGestion()
    {
        if (PuedeEditar && PuedeGestionarCobranza)
        {
            AbrirDrawerFlotante(new FormularioRegistrarGestionCobranza(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoId)
        {
            FiltroCreditoMoraId = creditoId;
            CreditoGestionId = creditoId;
            CreditoDiferimientoId = creditoId;
            CreditoPrecancelacion = creditoId;
        }

        if (Canal.Operativo.UltimoNumeroOperacionCredito is { Length: > 0 } numeroOperacion)
        {
            NumeroOperacionPrecancelacion = numeroOperacion;
        }

        if (Canal.Operativo.TurnoActivoId is { Length: > 0 } turnoId)
        {
            TurnoPrecancelacionId = turnoId;
        }

        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solicitudAprobacionId)
        {
            SolicitudAprobacionPrecancelacionId = solicitudAprobacionId;
        }
    }

    [RelayCommand]
    private async Task ConsultarMoraAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroCreditoMoraId, out var creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del crédito a filtrar es inválido.");
            return;
        }

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeVerCobranza,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .ConsultarMoraAsync(
                        new ConsultarMoraSolicitud { CreditoId = creditoId },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _creditosMora.Clear();
                foreach (var item in r.Creditos)
                {
                    _creditosMora.Add(new FilaCreditoMoraTabla(
                        item.CreditoId,
                        item.NumeroOperacion,
                        item.SocioId,
                        item.NumeroSocio,
                        item.NombreSocio,
                        FormatosOperativos.FormatearDolares(item.SaldoCapital?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(item.CapitalVencido?.Centavos ?? 0),
                        item.DiasMora,
                        item.CuotasVencidas,
                        item.EstadoCartera,
                        item.EtapaSugerida,
                        item.ElegibleEtapaJudicial ? "Sí" : "No",
                        item.FechaVencimientoMasAntigua));
                }

                PaginadorMora.RefrescarFuente(_creditosMora);
                ResumenCorteMora = $"Fecha de corte: {FechaVisible.Formatear(r.FechaCorte)} · Umbral etapa judicial: {r.DiasMoraJudicialVigente} días · Créditos en mora: {_creditosMora.Count}";
                PublicarAviso(TipoNotificacion.Informacion,
                    _creditosMora.Count == 0
                        ? "No se encontraron créditos en mora para el filtro indicado."
                        : $"Se cargaron {_creditosMora.Count} créditos en mora.");
            },
            LimpiarResultadosMora,
            () => _creditosMora.Count > 0,
            "No se pudo consultar la cartera en mora.",
            ct);
    }

    [RelayCommand]
    private void LimpiarMora()
    {
        FiltroCreditoMoraId = string.Empty;
        LimpiarResultadosMora();
    }

    [RelayCommand]
    private async Task RegistrarGestionCobranzaAsync(CancellationToken ct)
    {
        if (!PuedeGestionarCobranza)
        {
            PublicarAviso(TipoNotificacion.Error, "Su perfil no tiene permiso para registrar gestiones de cobranza.");
            return;
        }

        var credTexto = string.IsNullOrWhiteSpace(CreditoGestionId) ? Canal.Operativo.UltimoCreditoId : CreditoGestionId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione o ingrese un identificador válido del crédito en mora.");
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(ArchivoRespaldoGestionId, out var archivoId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de respaldo es inválido.");
            return;
        }

        var compromisoPago = string.Empty;
        if (!string.IsNullOrWhiteSpace(CompromisoPago))
        {
            if (!DateOnly.TryParseExact(CompromisoPago.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaCompromiso))
            {
                PublicarAviso(TipoNotificacion.Error, "La fecha de compromiso de pago debe usar formato DD/MM/AAAA.");
                return;
            }

            compromisoPago = fechaCompromiso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var etapa = string.IsNullOrWhiteSpace(EtapaCobranza) ? EtapasCobranza[0] : EtapaCobranza;
        var medio = string.IsNullOrWhiteSpace(MedioCobranza) ? MediosCobranza[0] : MedioCobranza;
        var resultado = string.IsNullOrWhiteSpace(ResultadoCobranza) ? ResultadosCobranza[0] : ResultadoCobranza;

        var solicitud = new RegistrarGestionCobranzaSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            Etapa = etapa,
            Medio = medio,
            Resultado = resultado,
            CompromisoPago = compromisoPago,
            NumeroJuicio = NumeroJuicio.Trim(),
            AbogadoPatrocinador = AbogadoPatrocinador.Trim(),
            EsProrrogaOJustificacion = EsProrrogaOJustificacion,
            ArchivoRespaldoId = archivoId,
            CargoNotificacion = new Dinero { Centavos = 0 },
        };

        await EjecutarEscrituraAsync(
            "D6.RegistrarGestionCobranza",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .RegistrarGestionCobranzaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Gestion is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo registrar la gestión de cobranza." },
            r =>
            {
                var g = r.Gestion!;
                Canal.Operativo.UltimoCreditoId = g.CreditoId;
                ResumenGestion = $"Gestión {g.GestionId} · Etapa {g.Etapa} · Medio {g.Medio} · Resultado {g.Resultado} · Fecha {FechaVisible.Formatear(g.Fecha)} · Cargo al socio {FormatosOperativos.FormatearDolares(g.CargoCobrado?.Centavos ?? 0)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, "Gestión de cobranza registrada sin cargo al socio.");
            },
            ct);
    }

    [RelayCommand]
    private async Task DiferirCreditoAsync(CancellationToken ct)
    {
        if (!PuedeGestionarCobranza)
        {
            PublicarAviso(TipoNotificacion.Error, "Su perfil no tiene permiso para diferir créditos.");
            return;
        }

        var credTexto = string.IsNullOrWhiteSpace(CreditoDiferimientoId) ? Canal.Operativo.UltimoCreditoId : CreditoDiferimientoId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId)
            || !FormatosOperativos.TryParseUuid(MedidaDiferimientoId, out var medidaId)
            || !FormatosOperativos.TryParseUuid(ResolucionDiferimientoId, out var resolucionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificadores válidos para crédito, medida de alivio y resolución del órgano.");
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(ArchivoEvidenciaDiferimientoId, out var archivoEvidenciaId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de evidencia es inválido.");
            return;
        }

        if (!FormatosOperativos.TryParseEntero(DiasDiferimientoTexto, 1, 90, out var dias))
        {
            PublicarAviso(TipoNotificacion.Error, "Los días de diferimiento deben estar entre 1 y 90.");
            return;
        }

        if (!EvaluacionAfectacionRealizada || !TablaInformadaAlDeudor || !AceptacionEscritaDeudor)
        {
            PublicarAviso(TipoNotificacion.Error, "Debe confirmar evaluación de afectación, tabla informada y aceptación escrita del deudor.");
            return;
        }

        var solicitud = new DiferirCreditoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            MedidaId = medidaId.ToString("D"),
            DiasDiferimiento = dias,
            ResolucionId = resolucionId.ToString("D"),
            ArchivoEvidenciaId = archivoEvidenciaId,
            EvaluacionAfectacionRealizada = true,
            TablaInformadaAlDeudor = true,
            AceptacionEscritaDeudor = true,
        };

        await EjecutarEscrituraAsync(
            "D6.DiferirCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .DiferirCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Diferimiento is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo aplicar el diferimiento extraordinario." },
            r =>
            {
                var d = r.Diferimiento!;
                Canal.Operativo.UltimoCreditoId = d.CreditoId;
                ResumenDiferimiento = $"Diferimiento aplicado ({d.PeriodoGracia}) · Períodos: {d.NumeroPeriodosGracia} · Días: {d.DiasDiferimiento} · Cuotas diferidas: {d.CuotasDiferidas} · Nuevo vencimiento: {d.NuevaFechaVencimiento}";
                PublicarAviso(TipoNotificacion.Exito, "Diferimiento extraordinario aplicado correctamente.");
            },
            ct);
    }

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
                    $"Operación {s.NumeroOperacion} · Corte {FechaVisible.Formatear(s.FechaCorte)} · Modalidad {(s.Total ? "Total" : $"Parcial ({s.Recalculo})")}\n" +
                    $"Capital anterior: {FormatosOperativos.FormatearDolares(s.CapitalPendienteAnterior?.Centavos ?? 0)} · Capital abonado: {FormatosOperativos.FormatearDolares(s.CapitalAbonado?.Centavos ?? 0)} · Saldo resultante: {FormatosOperativos.FormatearDolares(s.CapitalPendienteResultante?.Centavos ?? 0)}\n" +
                    $"Interés devengado: {FormatosOperativos.FormatearDolares(s.InteresDevengadoAlCorte?.Centavos ?? 0)} · Mora: {FormatosOperativos.FormatearDolares(s.MoraPendiente?.Centavos ?? 0)} · Penalidad: {FormatosOperativos.FormatearDolares(s.Penalidad?.Centavos ?? 0)}\n" +
                    $"Total a pagar: {FormatosOperativos.FormatearDolares(s.TotalAPagar?.Centavos ?? 0)} · Cuotas: {s.CuotasPendientesAnteriores} → {s.CuotasPendientesResultantes} · Vencimiento: {s.NuevaFechaVencimiento}";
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
            $"Crédito / Operación: {simulacion.Respuesta.NumeroOperacion} ({simulacion.Respuesta.CreditoId})\n" +
            $"Modalidad: {(simulacion.Total ? "Precancelación total" : $"Abono extraordinario ({simulacion.Recalculo})")}\n" +
            $"Capital abonado: {capitalAbonado}\n" +
            $"Total a pagar: {totalPagar}";

        PrepararConfirmacion(
            "Confirmar precancelación de crédito",
            "Verifique el crédito, la modalidad y el total a pagar antes de registrar la precancelación.",
            resumenModal,
            "Precancelar crédito",
            token => EnviarPrecancelacionAsync(solicitud, token),
            () => PuedePrecancelar);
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
                    ResumenPrecancelacion = $"Pendiente de doble firma · Solicitud {p.SolicitudAprobacionId} · Operación {p.NumeroOperacion}";
                    PublicarAviso(TipoNotificacion.Advertencia, "La precancelación requiere doble firma antes de aplicarse.");
                    return;
                }

                InvalidarSimulacion();
                ResumenPrecancelacion =
                    $"Comprobante {p.Comprobante} · Asiento {p.NumeroAsiento} · Total pagado {FormatosOperativos.FormatearDolares(p.TotalPagado?.Centavos ?? 0)} · Estado {p.EstadoCreditoResultante} · " +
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
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador del crédito o el número de operación.");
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

    private void LimpiarResultadosMora()
    {
        _creditosMora.Clear();
        CreditoMoraSeleccionado = null;
        ResumenCorteMora = string.Empty;
        PaginadorMora.RefrescarFuente(_creditosMora);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarMoraCommand, SimularPrecancelacionCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarMoraCommand, SimularPrecancelacionCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        FiltroCreditoMoraId = string.Empty;
        LimpiarResultadosMora();

        CreditoGestionId = CompromisoPago = NumeroJuicio = AbogadoPatrocinador =
            ArchivoRespaldoGestionId = ResumenGestion = string.Empty;
        EtapaCobranza = "PREVENTIVA";
        MedioCobranza = "RECORDATORIO_PREVIO";
        ResultadoCobranza = "CONTACTADO";
        EsProrrogaOJustificacion = false;

        CreditoDiferimientoId = MedidaDiferimientoId = DiasDiferimientoTexto =
            ResolucionDiferimientoId = ArchivoEvidenciaDiferimientoId = ResumenDiferimiento = string.Empty;
        EvaluacionAfectacionRealizada = TablaInformadaAlDeudor = AceptacionEscritaDeudor = false;

        CreditoPrecancelacion = NumeroOperacionPrecancelacion = MontoAbonoCapitalTexto =
            TurnoPrecancelacionId = DocumentoSoportePrecancelacion = SolicitudAprobacionPrecancelacionId =
            AprobadoPorPrecancelacion = BeneficiarioFinalLicitud = OrigenFondosLicitud =
            DestinoFondosLicitud = ArchivoLicitudId = ResumenPrecancelacion = string.Empty;
        PrecancelacionTotal = true;
        RecalculoActual = "REDUCE_PLAZO";
        FormaLicitud = "EFECTIVO";
        InvalidarSimulacion();
    }

    private sealed record SimulacionVigente(
        SimulacionPrecancelacionContrato Respuesta,
        string CreditoIdInput,
        string NumeroOperacionInput,
        bool Total,
        long AbonoCentavos,
        string Recalculo);
}
