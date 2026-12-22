using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar una gestión de cobranza sin cargo al socio.</summary>
public sealed record FormularioRegistrarGestionCobranza(PantallaCobranzaYPrecancelacionViewModel Pantalla);

/// <summary>Formulario lateral de diferimiento vinculado al crédito de la fila seleccionada.</summary>
public sealed record FormularioDiferimientoExtraordinario(PantallaCobranzaYPrecancelacionViewModel Pantalla);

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
    string FechaVencimientoMasAntigua)
{
    public string EstadoCarteraVisible => EstadoCartera switch
    {
        "VIGENTE" or "AL_DIA" or "POR_VENCER" => "Al día",
        "VENCIDO" or "VENCIDA" => "Vencido",
        "EN_MORA" => "En mora",
        "NO_DEVENGA" => "No devenga intereses",
        "CASTIGADO" or "CASTIGADA" => "Castigado",
        "CANCELADO" => "Cancelado",
        _ => "Estado no disponible",
    };

    public string EtapaSugeridaVisible => EtapaSugerida switch
    {
        "PREVENTIVA" => "Preventiva",
        "EXTRAJUDICIAL" => "Extrajudicial",
        "JUDICIAL" => "Judicial",
        _ => "Sin etapa asignada",
    };

    public string TipoInsigniaEstado => EstadoCartera switch
    {
        "VIGENTE" or "AL_DIA" or "POR_VENCER" => "activa",
        "VENCIDO" or "VENCIDA" or "EN_MORA" or "NO_DEVENGA" => "pendiente",
        "CASTIGADO" or "CASTIGADA" or "CANCELADO" => "inactiva",
        _ => "pendiente",
    };
}

public sealed record OpcionCobranza(string Codigo, string Etiqueta);

/// <summary>Consulta de cartera en mora, gestión de cobranza, diferimiento extraordinario y precancelación.</summary>
public sealed partial class PantallaCobranzaYPrecancelacionViewModel : PantallaConConfirmacionViewModel, IPantalla
{
    public PantallaCobranzaYPrecancelacionViewModel(CanalServicio canal)
        : base(canal)
    {
        BuscadorCreditoPrecancelacion = new BuscadorCreditoPredictivoViewModel(canal, SeleccionarCreditoParaPrecancelacionAsync,
            estado: "VIGENTE", alInvalidarSeleccion: LimpiarCreditoPrecancelacion);
    }

    public BuscadorCreditoPredictivoViewModel BuscadorCreditoPrecancelacion { get; }

    private Task SeleccionarCreditoParaPrecancelacionAsync(OpcionBusquedaCredito credito)
    {
        if (PuedeVerPrecancelacion)
        {
            NumeroOperacionPrecancelacion = credito.NumeroOperacion;
            CreditoPrecancelacion = credito.CreditoId;
        }

        return Task.CompletedTask;
    }

    private void LimpiarCreditoPrecancelacion()
    {
        CreditoPrecancelacion = string.Empty;
        if (NumeroOperacionPrecancelacion.Length > 0)
        {
            // Preserve the just-edited search text while invalidating all operational parameters.
            _editandoBusquedaPrecancelacion = true;
            try
            {
                NumeroOperacionPrecancelacion = string.Empty;
            }
            finally
            {
                _editandoBusquedaPrecancelacion = false;
            }
        }
    }

    private bool _editandoBusquedaPrecancelacion;
    internal void AlDesmontarVista()
    {
        CancelarConsultaActiva(ConsultarMoraCommand, SimularPrecancelacionCommand);
        CancelarConfirmacion();
    }

    private readonly List<FilaCreditoMoraTabla> _creditosMora = [];
    private SimulacionVigente? _simulacionVigente;

    /// <inheritdoc />
    public string Titulo => "Cobranza, diferimiento y precancelación";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.GestionarCobranza,
        CatalogoPermisos.PrecancelarCredito,
    ];


    public IReadOnlyList<OpcionCobranza> EtapasCobranza { get; } =
    [new("PREVENTIVA", "Preventiva"), new("EXTRAJUDICIAL", "Extrajudicial"), new("JUDICIAL", "Judicial")];

    public IReadOnlyList<OpcionCobranza> MediosCobranza { get; } =
    [
        new("RECORDATORIO_PREVIO", "Recordatorio previo"),
        new("LLAMADA", "Llamada telefónica"),
        new("VISITA", "Visita"),
        new("NOTIFICACION_GARANTE", "Notificación al garante"),
        new("DEMANDA", "Demanda judicial"),
    ];

    public IReadOnlyList<OpcionCobranza> ResultadosCobranza { get; } =
    [
        new("CONTACTADO", "Contactado"),
        new("COMPROMISO_PAGO", "Compromiso de pago"),
        new("PAGO", "Pago realizado"),
        new("SIN_CONTACTO", "Sin contacto"),
        new("NEGATIVA", "Negativa"),
    ];

    public IReadOnlyList<OpcionCobranza> OpcionesRecalculo { get; } =
    [new("REDUCE_PLAZO", "Reducir plazo"), new("REDUCE_CUOTA", "Reducir cuota")];
    public IReadOnlyList<OpcionCobranza> FormasLicitud { get; } =
    [new("EFECTIVO", "Efectivo"), new("TRANSFERENCIA", "Transferencia")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución vigente")];

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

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
    [ObservableProperty] public partial int TotalCreditosEnMora { get; private set; }
    [ObservableProperty] public partial int TotalEtapaJudicial { get; private set; }
    [ObservableProperty] public partial int MaximoDiasMora { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoGestion), nameof(ResumenCreditoDiferimiento))]
    public partial FilaCreditoMoraTabla? CreditoMoraSeleccionado { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoGestion))]
    public partial string CreditoGestionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EtapaCobranza { get; set; } = "PREVENTIVA";
    [ObservableProperty] public partial string MedioCobranza { get; set; } = "RECORDATORIO_PREVIO";
    [ObservableProperty] public partial string ResultadoCobranza { get; set; } = "CONTACTADO";
    [ObservableProperty] public partial string CompromisoPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroJuicio { get; set; } = string.Empty;
    [ObservableProperty] public partial string AbogadoPatrocinador { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsProrrogaOJustificacion { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoRespaldoGestion))]
    public partial string ArchivoRespaldoGestionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenGestion { get; private set; } = string.Empty;

    // --- Tab 1: Diferimiento extraordinario ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoDiferimiento))]
    public partial string CreditoDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenMedidaDiferimiento))]
    public partial string MedidaDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DiasDiferimientoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionDiferimientoSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionDiferimientoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoEvidenciaDiferimiento))]
    public partial string ArchivoEvidenciaDiferimientoId { get; set; } = string.Empty;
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
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CorteSimulacion), nameof(CapitalAbonadoVisible), nameof(SaldoSimuladoVisible), nameof(TotalSimuladoVisible))]
    public partial string ResumenSimulacion { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoPrecancelacion))]
    public partial string TurnoPrecancelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoportePrecancelacion { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionPrecancelacion))]
    public partial string SolicitudAprobacionPrecancelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorPrecancelacionSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPorPrecancelacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinalLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string FormaLicitud { get; set; } = "EFECTIVO";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoLicitud))]
    public partial string ArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPrecancelacion { get; private set; } = string.Empty;

    public string ResumenCreditoGestion => CreditoMoraSeleccionado is { } cred
        ? $"Operación {cred.NumeroOperacion} · {cred.NombreSocio} ({cred.EstadoCarteraVisible})"
        : !string.IsNullOrWhiteSpace(CreditoGestionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
            ? "Crédito seleccionado desde la sesión."
            : "Seleccione un crédito en la tabla de mora.";

    private static string EtiquetaOpcion(IReadOnlyList<OpcionCobranza> opciones, string? codigo) =>
        opciones.FirstOrDefault(opcion => string.Equals(opcion.Codigo, codigo, StringComparison.Ordinal))?.Etiqueta
        ?? "No especificado";

    private static string EtiquetaEstado(string? codigo) => codigo switch
    {
        "VIGENTE" or "AL_DIA" or "POR_VENCER" => "Al día",
        "VENCIDO" or "VENCIDA" => "Vencido",
        "EN_MORA" => "En mora",
        "NO_DEVENGA" => "No devenga intereses",
        "CASTIGADO" or "CASTIGADA" => "Castigado",
        "CANCELADO" => "Cancelado",
        _ => "Estado no disponible",
    };

    public string ResumenArchivoRespaldoGestion => string.IsNullOrWhiteSpace(ArchivoRespaldoGestionId)
        ? "Sin archivo de respaldo vinculado (opcional)."
        : "Archivo de respaldo vinculado desde el repositorio documental.";

    public string ResumenCreditoDiferimiento => CreditoMoraSeleccionado is { } cred
        ? $"Operación {cred.NumeroOperacion} · {cred.NombreSocio}"
        : !string.IsNullOrWhiteSpace(CreditoDiferimientoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
            ? "Crédito vinculado desde la sesión."
            : "Seleccione un crédito de la cartera en mora.";

    public string ResumenMedidaDiferimiento => string.IsNullOrWhiteSpace(MedidaDiferimientoId)
        ? "Esta sesión no tiene una medida de alivio vinculada. No se puede aplicar el diferimiento sin ella."
        : "Medida de alivio institucional vinculada.";

    public string ResumenArchivoEvidenciaDiferimiento => string.IsNullOrWhiteSpace(ArchivoEvidenciaDiferimientoId)
        ? "Sin archivo de evidencia adjunto (opcional)."
        : "Archivo de evidencia vinculado desde el repositorio documental.";

    public string ResumenTurnoPrecancelacion => !string.IsNullOrWhiteSpace(TurnoPrecancelacionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenAprobacionPrecancelacion => !string.IsNullOrWhiteSpace(SolicitudAprobacionPrecancelacionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId)
        ? "Solicitud de doble firma vinculada desde la sesión."
        : "Sin solicitud de doble firma vinculada.";

    public string ResumenArchivoLicitud => string.IsNullOrWhiteSpace(ArchivoLicitudId)
        ? "Sin archivo de licitud vinculado."
        : "Archivo de licitud vinculado desde el repositorio documental.";

    partial void OnResolucionDiferimientoSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionDiferimientoId)))
        {
            ResolucionDiferimientoId = value.ResolucionId;
        }
    }

    partial void OnSupervisorPrecancelacionSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorPrecancelacion = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var versionSesion = VersionSesion;
        if (PuedeConsultarMora)
        {
            FiltroCreditoMoraId = string.Empty;
            await ConsultarMoraCommand.ExecuteAsync(null);
            if (!EsSesionVigente(versionSesion) || !PuedeConsultarMora || UsuarioActualId is null)
            {
                return;
            }
        }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(versionSesion) || UsuarioActualId is null)
        {
            return;
        }
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución vigente"));
        foreach (var res in resoluciones)
        {
            ResolucionesDisponibles.Add(res);
        }

        if (string.IsNullOrWhiteSpace(ResolucionDiferimientoId))
        {
            ResolucionDiferimientoSeleccionada = ResolucionesDisponibles[0];
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(versionSesion) || UsuarioActualId is null)
        {
            return;
        }
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        foreach (var usuario in usuarios)
        {
            SupervisoresDisponibles.Add(usuario);
        }

        if (string.IsNullOrWhiteSpace(AprobadoPorPrecancelacion))
        {
            SupervisorPrecancelacionSeleccionado = SupervisoresDisponibles[0];
        }

    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var puedeGestionarCobranza = sesion.TieneCapacidad(CatalogoPermisos.GestionarCobranza);
        var puedePrecancelar = sesion.TieneCapacidad(CatalogoPermisos.PrecancelarCredito);
        var soloLectura = sesion.TieneCapacidad(CatalogoPermisos.CobranzaLectura);
        EstablecerAutorizacion(
            soloLectura || puedeGestionarCobranza,
            puedeGestionarCobranza,
            soloLectura || puedePrecancelar,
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
            IndicePestana = 1;
        }
        else if (IndicePestana == 1 && !PuedeVerPrecancelacion && PuedeVerCobranza)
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

        NumeroOperacionPrecancelacion = value.NumeroOperacion;
        CreditoGestionId = value.CreditoId;
        CreditoDiferimientoId = value.CreditoId;
        CreditoPrecancelacion = value.CreditoId;
        Canal.Operativo.UltimoCreditoId = value.CreditoId;
        Canal.Operativo.UltimoNumeroOperacionCredito = value.NumeroOperacion;
        if (EtapasCobranza.Any(etapa => string.Equals(etapa.Codigo, value.EtapaSugerida, StringComparison.Ordinal)))
        {
            EtapaCobranza = value.EtapaSugerida;
        }
    }

    partial void OnCreditoPrecancelacionChanged(string value) => InvalidarSimulacionEnEdicion();
    partial void OnNumeroOperacionPrecancelacionChanged(string value)
    {
        if (!_editandoBusquedaPrecancelacion && !string.Equals(BuscadorCreditoPrecancelacion.Texto, value, StringComparison.Ordinal))
        {
            BuscadorCreditoPrecancelacion.EstablecerTexto(value);
        }

        if (!string.IsNullOrWhiteSpace(CreditoPrecancelacion))
        {
            CreditoPrecancelacion = string.Empty;
        }

        InvalidarSimulacionEnEdicion();
    }
    partial void OnPrecancelacionTotalChanged(bool value) => InvalidarSimulacionEnEdicion();
    partial void OnMontoAbonoCapitalTextoChanged(string value) => InvalidarSimulacionEnEdicion();
    partial void OnRecalculoActualChanged(string value) => InvalidarSimulacionEnEdicion();

    private void InvalidarSimulacionEnEdicion()
    {
        SimularPrecancelacionCommand.Cancel();
        InvalidarSimulacion();
        CancelarConfirmacion();
    }

    [RelayCommand]
    private void AbrirRegistrarGestion()
    {
        if (PuedeEditar && PuedeGestionarCobranza)
        {
            AbrirDrawerFlotante(new FormularioRegistrarGestionCobranza(this));
        }
    }

    [RelayCommand]
    private void AbrirGestionDeFila(FilaCreditoMoraTabla? fila)
    {
        if (fila is null || Ocupado || !PuedeEditar || !PuedeGestionarCobranza || !FilaPerteneceACarteraVigente(fila))
        {
            return;
        }

        CreditoMoraSeleccionado = fila;
        AbrirDrawerFlotante(new FormularioRegistrarGestionCobranza(this));
    }

    [RelayCommand]
    private void AbrirDiferimientoExtraordinario(FilaCreditoMoraTabla? fila)
    {
        if (fila is null || Ocupado || !PuedeEditar || !PuedeGestionarCobranza || !FilaPerteneceACarteraVigente(fila))
        {
            return;
        }

        CreditoMoraSeleccionado = fila;
        AbrirDrawerFlotante(new FormularioDiferimientoExtraordinario(this));
    }

    private bool FilaPerteneceACarteraVigente(FilaCreditoMoraTabla fila) =>
        _creditosMora.Any(actual => ReferenceEquals(actual, fila)
            && string.Equals(actual.CreditoId, fila.CreditoId, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoId)
        {
            FiltroCreditoMoraId = creditoId;
            CreditoGestionId = creditoId;
            CreditoDiferimientoId = creditoId;
        }

        if (Canal.Operativo.UltimoNumeroOperacionCredito is { Length: > 0 } numeroOperacion)
        {
            NumeroOperacionPrecancelacion = numeroOperacion;
        }

        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoPrecancelacionId)
        {
            CreditoPrecancelacion = creditoPrecancelacionId;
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

    [ObservableProperty] public partial string? ErrorCargaMora { get; private set; }

    [RelayCommand]
    private async Task ConsultarMoraAsync(CancellationToken ct)
    {
        ErrorCargaMora = null;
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
                TotalCreditosEnMora = _creditosMora.Count;
                TotalEtapaJudicial = _creditosMora.Count(item => item.EtapaSugerida == "JUDICIAL");
                MaximoDiasMora = _creditosMora.Count == 0 ? 0 : _creditosMora.Max(item => item.DiasMora);
                ResumenCorteMora = $"Fecha de corte: {FechaVisible.Formatear(r.FechaCorte)} · Umbral etapa judicial: {r.DiasMoraJudicialVigente} días · Créditos en mora: {_creditosMora.Count}";
                PublicarAviso(TipoNotificacion.Informacion,
                    _creditosMora.Count == 0
                        ? "No se encontraron créditos en mora para el filtro indicado."
                        : $"Se cargaron {_creditosMora.Count} créditos en mora.");
            },
            LimpiarResultadosMora,
            () => _creditosMora.Count > 0,
            "No se pudo consultar la cartera en mora.",
            ct, mostrarErrorEnVista: aviso => ErrorCargaMora = aviso);
    }

    [RelayCommand]
    private void LimpiarMora()
    {
        FiltroCreditoMoraId = string.Empty;
        LimpiarResultadosMora();
    }

    [RelayCommand]
    private async Task ConsultarTodaLaMoraAsync()
    {
        FiltroCreditoMoraId = string.Empty;
        await ConsultarMoraCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task ConsultarCreditoDeSesionAsync()
    {
        if (string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId))
        {
            PublicarAviso(TipoNotificacion.Informacion, "No hay un crédito seleccionado en esta sesión; consulte toda la cartera en mora o seleccione un crédito en la lista.");
            return;
        }

        FiltroCreditoMoraId = Canal.Operativo.UltimoCreditoId;
        await ConsultarMoraCommand.ExecuteAsync(null);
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

        var etapa = string.IsNullOrWhiteSpace(EtapaCobranza) ? EtapasCobranza[0].Codigo : EtapaCobranza;
        var medio = string.IsNullOrWhiteSpace(MedioCobranza) ? MediosCobranza[0].Codigo : MedioCobranza;
        var resultado = string.IsNullOrWhiteSpace(ResultadoCobranza) ? ResultadosCobranza[0].Codigo : ResultadoCobranza;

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
                ResumenGestion = $"Gestión registrada · Etapa {EtiquetaOpcion(EtapasCobranza, g.Etapa)} · Medio {EtiquetaOpcion(MediosCobranza, g.Medio)} · Resultado {EtiquetaOpcion(ResultadosCobranza, g.Resultado)} · Fecha {FechaVisible.Formatear(g.Fecha)} · Cargo al socio {FormatosOperativos.FormatearDolares(g.CargoCobrado?.Centavos ?? 0)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, "Gestión de cobranza registrada sin cargo al socio.");
            },
            ct);
    }

    private void LimpiarResultadosMora()
    {
        ErrorCargaMora = null;
        _creditosMora.Clear();
        TotalCreditosEnMora = 0;
        TotalEtapaJudicial = 0;
        MaximoDiasMora = 0;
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
        BuscadorCreditoPrecancelacion.Dispose();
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

        BuscadorCreditoPrecancelacion.Limpiar();
        CreditoPrecancelacion = NumeroOperacionPrecancelacion = MontoAbonoCapitalTexto =
            TurnoPrecancelacionId = DocumentoSoportePrecancelacion = SolicitudAprobacionPrecancelacionId =
            AprobadoPorPrecancelacion = BeneficiarioFinalLicitud = OrigenFondosLicitud =
            DestinoFondosLicitud = ArchivoLicitudId = ResumenPrecancelacion = string.Empty;
        PrecancelacionTotal = true;
        RecalculoActual = "REDUCE_PLAZO";
        FormaLicitud = "EFECTIVO";
        ResolucionDiferimientoSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        SupervisorPrecancelacionSeleccionado = SupervisoresDisponibles.FirstOrDefault();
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
