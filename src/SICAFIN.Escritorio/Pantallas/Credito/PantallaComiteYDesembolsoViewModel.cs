using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Voto individual de un vocal agregado para resolver en comité de crédito.</summary>
public sealed record FilaVotoComiteEntrada(
    string DignatarioId,
    DecisionVotoComiteContrato Decision,
    string DecisionEtiqueta,
    bool ConflictoInteres,
    string EtiquetaVisible = "")
{
    public string NombreMostrar => string.IsNullOrWhiteSpace(EtiquetaVisible) ? DignatarioId : EtiquetaVisible;
}

/// <summary>Garante solidario propuesto antes de conceder el crédito.</summary>
public sealed record FilaGarantePropuesto(
    string SocioGaranteId,
    long PctBloqueoMillonesimas,
    string PorcentajeTexto,
    string EtiquetaVisible = "")
{
    public string NombreMostrar => string.IsNullOrWhiteSpace(EtiquetaVisible) ? SocioGaranteId : EtiquetaVisible;
}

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
public sealed partial class PantallaComiteYDesembolsoViewModel
    : PantallaConConfirmacionViewModel, IPantalla
{
    private readonly List<FilaCuotaAmortizacionTabla> _cuotas = [];
    private string? _textoGaranteConfirmado;

    /// <summary>Inicializa la pantalla con su buscador predictivo de garantes.</summary>
    public PantallaComiteYDesembolsoViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorGarante = new BuscadorSocioPredictivoViewModel(canal, SeleccionarGaranteAsync, BuscarTextoGaranteAsync);
        BuscadorGarante.PropertyChanged += AlCambiarTextoGarante;
    }

    /// <summary>Buscador predictivo del socio garante propuesto.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorGarante { get; }

    /// <inheritdoc />
    public string Titulo => "Comité, concesión y desembolso";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.ResolverSolicitudEnComite,
        CatalogoPermisos.ConcederCredito,
        CatalogoPermisos.DesembolsarCredito,
    ];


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

    public ObservableCollection<OpcionSesionOrganoCatalogo> SesionesOrganoDisponibles { get; } =
        [new OpcionSesionOrganoCatalogo(string.Empty, "Seleccione una sesión de comité")];

    public ObservableCollection<OpcionParroquiaCatalogo> ParroquiasDisponibles { get; } =
        [new OpcionParroquiaCatalogo(string.Empty, "Seleccione una parroquia de destino")];

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin selección")];

    public ObservableCollection<OpcionAutorizacionExterna> AutorizacionesExternasDisponibles { get; } =
        [new OpcionAutorizacionExterna(string.Empty, "Seleccione una autorización externa")];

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
    [ObservableProperty] public partial OpcionSesionOrganoCatalogo? SesionComiteSeleccionada { get; set; }
    [ObservableProperty] public partial string SesionComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroResolucionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string TextoResolucionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string AbstencionesComiteTexto { get; set; } = "0";
    [ObservableProperty] public partial bool VotoSecretoComite { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoActaComite))]
    public partial string ArchivoActaComiteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoNegacionComite { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExcepcionJustificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExcepcionPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? DignatarioVotoSeleccionado { get; set; }
    [ObservableProperty] public partial string DignatarioVotoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionDecisionVoto? DecisionVotoActual { get; set; }
    [ObservableProperty] public partial bool ConflictoInteresVoto { get; set; }
    [ObservableProperty] public partial FilaVotoComiteEntrada? VotoSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenResolucionComite { get; private set; } = string.Empty;
    [ObservableProperty] public partial OpcionAutorizacionExterna? AutorizacionExternaSeleccionada { get; set; }
    [ObservableProperty] public partial string AutorizacionExternaId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool AprobadaAutorizacionExterna { get; set; } = true;
    [ObservableProperty] public partial string ObservacionesAutorizacionExterna { get; set; } = string.Empty;

    // --- Tab 1: Concesión ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudConcesion))]
    public partial string SolicitudConcesionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionMetodoAmortizacion? MetodoAmortizacion { get; set; }
    [ObservableProperty] public partial string NumeroPagare { get; set; } = string.Empty;
    [ObservableProperty] public partial string CustodioPagare { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionParroquiaCatalogo? ParroquiaDestinoSeleccionada { get; set; }
    [ObservableProperty] public partial string ParroquiaDestinoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroOperacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTitulo { get; set; } = "PAGARE";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoPagare))]
    public partial string ArchivoPagareId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaPrimerVencimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string CargosInicialesTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string DestinoFinanciero { get; set; } = string.Empty;
    [ObservableProperty] public partial string ActividadDestino { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoOrigen { get; set; } = "NUEVA";
    [ObservableProperty] public partial string ClaseGarantia { get; set; } = "GQ";
    [ObservableProperty] public partial string CondicionMef { get; set; } = "NA";
    [ObservableProperty] public partial string IdentificacionGaranteBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenGaranteBuscado))]
    public partial SocioRapidoEncontrado? GaranteEncontrado { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenGaranteBuscado))]
    public partial string SocioGarantePropuestoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PctBloqueoGaranteTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaGarantePropuesto? GaranteSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenCreditoConcedido { get; private set; } = string.Empty;

    // --- Tab 2: Desembolso y anulación ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoDesembolso))]
    public partial string CreditoDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCanalDesembolso? CanalDesembolso { get; set; }
    [ObservableProperty] public partial string NumeroCuentaDesembolso { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuentaDesembolso { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaDesembolso))]
    public partial string CuentaAhorroDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoDesembolso))]
    public partial string TurnoDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaInstitucionalDesembolso))]
    public partial string CuentaInstitucionalDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciaOrdenPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string OtrosDescuentosTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string MontoAdicionalNovacionTexto { get; set; } = "0.00";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionDesembolso))]
    public partial string SolicitudAprobacionDesembolsoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorDesembolsoSeleccionado { get; set; }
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
            sesion.TieneCapacidad(CatalogoPermisos.ResolverSolicitudEnComite),
            sesion.TieneCapacidad(CatalogoPermisos.ConcederCredito),
            sesion.TieneCapacidad(CatalogoPermisos.DesembolsarCredito));
    }

    internal void EstablecerAutorizacion(bool puedeComite, bool puedeConceder, bool puedeDesembolsar)
    {
        PuedeComite = puedeComite;
        PuedeConceder = puedeConceder;
        PuedeDesembolsar = puedeDesembolsar;
        IndicePestana = puedeComite ? 0 : puedeConceder ? 1 : 2;
    }

    public string ResumenSolicitudConcesion => !string.IsNullOrWhiteSpace(SolicitudConcesionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudCreditoId)
        ? "Solicitud aprobada vinculada para concesión."
        : "Resuelva en Comité o presione Precargar desde sesión.";

    public string ResumenCreditoDesembolso => !string.IsNullOrWhiteSpace(CreditoDesembolsoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
        ? "Crédito concedido listo para desembolso."
        : "Conceda el crédito en la pestaña anterior o presione Precargar desde sesión.";

    public string ResumenTurnoDesembolso => !string.IsNullOrWhiteSpace(TurnoDesembolsoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si desembolsa en efectivo, se utilizará el turno abierto de su usuario.";

    public string ResumenCuentaInstitucionalDesembolso => !string.IsNullOrWhiteSpace(CuentaInstitucionalDesembolsoId)
        ? "Cuenta institucional seleccionada."
        : "Para orden de pago sin cuenta previa, la oficina usará la cuenta institucional configurada.";

    public string ResumenAprobacionDesembolso => string.IsNullOrWhiteSpace(SolicitudAprobacionDesembolsoId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public string ResumenArchivoActaComite => string.IsNullOrWhiteSpace(ArchivoActaComiteId)
        ? "Sin acta digital adjunta (opcional)."
        : "Acta digital vinculada desde el repositorio documental.";

    public string ResumenArchivoPagare => string.IsNullOrWhiteSpace(ArchivoPagareId)
        ? "Sin archivo digital de pagaré (opcional)."
        : "Archivo de pagaré vinculado desde el repositorio documental.";

    public string ResumenGaranteBuscado => GaranteEncontrado is { EsSocio: true } g
        ? $"Garante listo: {g.NombreCompleto} ({g.Identificacion})"
        : !string.IsNullOrWhiteSpace(SocioGarantePropuestoId)
            ? "Socio garante listo para agregar."
            : string.Empty;

    partial void OnSesionComiteSeleccionadaChanged(OpcionSesionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.SesionId) || string.IsNullOrWhiteSpace(SesionComiteId)))
        {
            SesionComiteId = value.SesionId;
        }
    }

    partial void OnParroquiaDestinoSeleccionadaChanged(OpcionParroquiaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ParroquiaId) || string.IsNullOrWhiteSpace(ParroquiaDestinoId)))
        {
            ParroquiaDestinoId = value.ParroquiaId;
        }
    }

    partial void OnDignatarioVotoSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        DignatarioVotoId = value?.UsuarioId ?? string.Empty;

    partial void OnSupervisorDesembolsoSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorDesembolso = value?.UsuarioId ?? string.Empty;

    partial void OnAutorizacionExternaSeleccionadaChanged(OpcionAutorizacionExterna? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.AutorizacionId) || string.IsNullOrWhiteSpace(AutorizacionExternaId)))
        {
            AutorizacionExternaId = value.AutorizacionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var (sesiones, _, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        SesionesOrganoDisponibles.Clear();
        SesionesOrganoDisponibles.Add(new OpcionSesionOrganoCatalogo(string.Empty, "Seleccione una sesión de comité"));
        foreach (var sesion in sesiones)
        {
            SesionesOrganoDisponibles.Add(sesion);
        }

        if (string.IsNullOrWhiteSpace(SesionComiteId))
        {
            SesionComiteSeleccionada = SesionesOrganoDisponibles[0];
        }

        var (parroquias, _) = await ConsultasRapidasCanal.ListarParroquiasAsync(Canal, Plazo(), ct);
        ParroquiasDisponibles.Clear();
        ParroquiasDisponibles.Add(new OpcionParroquiaCatalogo(string.Empty, "Seleccione una parroquia de destino"));
        foreach (var parroquia in parroquias)
        {
            ParroquiasDisponibles.Add(parroquia);
        }

        if (string.IsNullOrWhiteSpace(ParroquiaDestinoId))
        {
            ParroquiaDestinoSeleccionada = ParroquiasDisponibles[0];
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin selección"));
        foreach (var usuario in usuarios)
        {
            SupervisoresDisponibles.Add(usuario);
        }

        if (string.IsNullOrWhiteSpace(DignatarioVotoId))
        {
            DignatarioVotoSeleccionado = SupervisoresDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(AprobadoPorDesembolso))
        {
            SupervisorDesembolsoSeleccionado = SupervisoresDisponibles[0];
        }

        await CargarAutorizacionesExternasAsync(ct);
    }

    [RelayCommand]
    private async Task CargarAutorizacionesExternasAsync(CancellationToken ct)
    {
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarAutorizacionesExternasAsync(
                    new ListarAutorizacionesExternasSolicitud { Limite = 100 },
                    deadline: Plazo(),
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (!respuesta.Exito)
            {
                return;
            }

            AutorizacionesExternasDisponibles.Clear();
            AutorizacionesExternasDisponibles.Add(new OpcionAutorizacionExterna(string.Empty, "Seleccione una autorización externa"));
            foreach (var aut in respuesta.Autorizaciones)
            {
                var etiqueta = string.IsNullOrWhiteSpace(aut.FechaAutorizacion)
                    ? aut.Referencia
                    : $"{aut.Referencia} ({aut.FechaAutorizacion})";
                AutorizacionesExternasDisponibles.Add(new OpcionAutorizacionExterna(aut.AutorizacionId, etiqueta));
            }

            if (string.IsNullOrWhiteSpace(AutorizacionExternaId))
            {
                AutorizacionExternaSeleccionada = AutorizacionesExternasDisponibles[0];
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Catálogo auxiliar: no bloquea la apertura de la pantalla si el perfil no tiene acceso o el canal no está listo.
        }
    }

    private void AlCambiarTextoGarante(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorGarante.Texto, _textoGaranteConfirmado, StringComparison.Ordinal))
        {
            _textoGaranteConfirmado = null;
            IdentificacionGaranteBusqueda = BuscadorGarante.Texto;
            GaranteEncontrado = null;
            SocioGarantePropuestoId = string.Empty;
        }
    }

    private Task SeleccionarGaranteAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        BuscarGaranteCommand.Cancel();
        if (string.IsNullOrWhiteSpace(opcion.SocioId))
        {
            _textoGaranteConfirmado = null;
            BuscadorGarante.Texto = string.Empty;
            IdentificacionGaranteBusqueda = string.Empty;
            GaranteEncontrado = null;
            SocioGarantePropuestoId = string.Empty;
            PublicarAviso(TipoNotificacion.Advertencia, "La persona encontrada aún no está admitida como socio.");
            return Task.CompletedTask;
        }

        _textoGaranteConfirmado = opcion.Identificacion;
        BuscadorGarante.Texto = opcion.Identificacion;
        IdentificacionGaranteBusqueda = opcion.Identificacion;
        GaranteEncontrado = new SocioRapidoEncontrado(
            opcion.PersonaId,
            opcion.NombreCompleto,
            opcion.Identificacion,
            string.Empty,
            opcion.SocioId,
            opcion.NumeroSocio,
            opcion.Estado);
        SocioGarantePropuestoId = opcion.SocioId;
        return Task.CompletedTask;
    }

    private Task BuscarTextoGaranteAsync(string texto)
    {
        IdentificacionGaranteBusqueda = texto;
        if (string.IsNullOrWhiteSpace(texto) || !PuedeEditar)
        {
            GaranteEncontrado = null;
            SocioGarantePropuestoId = string.Empty;
            return Task.CompletedTask;
        }

        return BuscarGaranteCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task BuscarGaranteAsync(CancellationToken ct)
    {
        var entrada = IdentificacionGaranteBusqueda.Trim();
        if (entrada.Length == 0)
        {
            return;
        }

        var version = VersionSesion;
        var tipo = entrada.Length == 13 ? "RUC" : "Cédula";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(Canal, tipo, entrada, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version)
            || !string.Equals(entrada, IdentificacionGaranteBusqueda.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        GaranteEncontrado = socio;
        if (socio is null)
        {
            SocioGarantePropuestoId = string.Empty;
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró el socio garante.");
            return;
        }

        if (!socio.EsSocio)
        {
            SocioGarantePropuestoId = string.Empty;
            PublicarAviso(TipoNotificacion.Advertencia, "La persona encontrada aún no está admitida como socio.");
            return;
        }

        SocioGarantePropuestoId = socio.SocioId!;
    }

    [RelayCommand]
    private async Task BuscarCuentaDesembolsoAsync(CancellationToken ct)
    {
        var (cuentaId, resumen, aviso) = await ConsultasRapidasCanal.ResolverCuentaAhorroAsync(Canal, NumeroCuentaDesembolso, Plazo(), ct);
        if (string.IsNullOrWhiteSpace(cuentaId))
        {
            ResumenCuentaDesembolso = string.Empty;
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró la cuenta de ahorro.");
            return;
        }

        CuentaAhorroDesembolsoId = cuentaId;
        Canal.Operativo.UltimaCuentaAhorroId = cuentaId;
        ResumenCuentaDesembolso = resumen;
    }

    private string? _solicitudPresentada;

    partial void OnSolicitudComiteIdChanged(string value)
    {
        _solicitudPresentada = null;
        ResumenPresentacionComite = ResumenResolucionComite = string.Empty;
        CancelarConfirmacion();
    }

    public void AplicarSolicitud(string solicitudId)
    {
        if (!FormatosOperativos.TryParseUuid(solicitudId, out var id))
        {
            return;
        }
        SolicitudComiteId = SolicitudConcesionId = id.ToString("D");
        if (PuedeComite)
        {
            IndicePestana = 0;
        }
        else if (PuedeConceder)
        {
            IndicePestana = 1;
        }
    }

    public void AplicarCredito(string creditoId)
    {
        if (!FormatosOperativos.TryParseUuid(creditoId, out var id))
        {
            return;
        }
        CreditoDesembolsoId = id.ToString("D");
        IndicePestana = 2;
    }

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
                if (!string.Equals(SolicitudComiteId, solTexto, StringComparison.Ordinal))
                {
                    return;
                }
                _solicitudPresentada = solTexto;
                Canal.Operativo.UltimaSolicitudCreditoId = p.SolicitudId;
                ResumenPresentacionComite = $"{(p.TipoOrgano == "COMITE_CREDITO" ? "Comité de crédito" : "Órgano resolutor")} · Firmas requeridas: {p.FirmasRequeridas} · "
                    + $"Monto {FormatosOperativos.FormatearDolares(p.MontoCentavos)} · Riesgo {p.RiesgoEvaluado.Replace('_', ' ').ToLowerInvariant()} · "
                    + $"Recomendación {EstadoListadoCredito.EtiquetaRecomendacion(p.RecomendacionAnalisis)} · Expediente completo: {(p.ExpedienteCompleto ? "Sí" : "No")} · "
                    + $"Sobreendeudado: {(p.Sobreendeudado ? "Sí" : "No")} · Vinculado: {(p.SocioVinculado ? "Sí" : "No")}";
            },
            () => { _solicitudPresentada = null; ResumenPresentacionComite = string.Empty; },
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
            ConflictoInteresVoto,
            DignatarioVotoSeleccionado?.Etiqueta ?? string.Empty));
        DignatarioVotoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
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

        if (_solicitudPresentada != solicitudId.ToString("D"))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Presente la solicitud actual al comité antes de resolverla.");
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

        Task Enviar(CancellationToken tokenConfirmacion) => EjecutarEscrituraAsync(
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
                ResumenResolucionComite = $"Resolución {res.NumeroResolucion} ({EstadoListadoCredito.DesdeCodigo(res.EstadoSolicitud).Etiqueta}) · A favor {res.VotosFavor} · "
                    + $"En contra {res.VotosContra} · Abstenciones {res.Abstenciones}";
                PublicarAviso(TipoNotificacion.Exito, $"Resolución de comité registrada: {EstadoListadoCredito.DesdeCodigo(res.EstadoSolicitud).Etiqueta}.");
            },
            tokenConfirmacion);

        PrepararConfirmacion(
            "Confirmar resolución de comité",
            "Revise la solicitud y los votos antes de registrar la resolución.",
            $"Solicitud: {FormatosOperativos.ReferenciaCortaUuid(solicitud.SolicitudId)}\nSesión: {FormatosOperativos.ReferenciaCortaUuid(solicitud.SesionId)}\nResolución: {solicitud.NumeroResolucion}\nVotos: {solicitud.Votos.Count}",
            "Confirmar resolución",
            Enviar,
            () => PuedeComite && _solicitudPresentada == solicitud.SolicitudId && SolicitudComiteId == solicitud.SolicitudId);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task ResolverConAutorizacionExternaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeComite)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudComiteId) ? Canal.Operativo.UltimaSolicitudCreditoId : SolicitudComiteId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseUuid(AutorizacionExternaId, out var autorizacionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese una solicitud de crédito y seleccione una autorización externa válida.");
            return Task.CompletedTask;
        }

        var solicitud = new ResolverSolicitudAutorizacionExternaSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            AutorizacionExternaId = autorizacionId.ToString("D"),
            Aprobada = AprobadaAutorizacionExterna,
            Observaciones = ObservacionesAutorizacionExterna.Trim(),
        };

        return EjecutarEscrituraAsync(
            "D5.ResolverSolicitudConAutorizacionExterna",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .ResolverSolicitudConAutorizacionExternaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo resolver la solicitud mediante autorización externa." },
            r =>
            {
                Canal.Operativo.UltimaSolicitudCreditoId = r.SolicitudId;
                SolicitudConcesionId = r.SolicitudId;
                ResumenResolucionComite = $"Resolución por autorización externa ({EstadoListadoCredito.DesdeCodigo(r.EstadoSolicitud).Etiqueta}) · Autorización {FormatosOperativos.ReferenciaCortaUuid(r.AutorizacionExternaId)}"
                    + (string.IsNullOrWhiteSpace(r.Observacion) ? "." : $" · {r.Observacion}.");
                PublicarAviso(TipoNotificacion.Exito, $"Resolución por autorización externa registrada: {EstadoListadoCredito.DesdeCodigo(r.EstadoSolicitud).Etiqueta}.");
            },
            ct);
    }

    public sealed record OpcionAutorizacionExterna(string AutorizacionId, string Etiqueta);

    protected override void AlCambiarUsuario()
    {
        _textoGaranteConfirmado = null;
        BuscadorGarante.Texto = string.Empty;
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        BuscadorGarante.PropertyChanged -= AlCambiarTextoGarante;
        base.AlLiberar();
    }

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
            IdentificacionGaranteBusqueda = SocioGarantePropuestoId = PctBloqueoGaranteTexto = ResumenCreditoConcedido = string.Empty;
        _textoGaranteConfirmado = null;
        BuscadorGarante.Texto = string.Empty;
        GaranteEncontrado = null;
        SesionComiteSeleccionada = SesionesOrganoDisponibles.FirstOrDefault();
        ParroquiaDestinoSeleccionada = ParroquiasDisponibles.FirstOrDefault();
        DignatarioVotoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
        SupervisorDesembolsoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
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

        CreditoDesembolsoId = NumeroCuentaDesembolso = ResumenCuentaDesembolso = CuentaAhorroDesembolsoId = TurnoDesembolsoId = CuentaInstitucionalDesembolsoId =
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
