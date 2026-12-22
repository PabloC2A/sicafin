using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Aprobaciones;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FormularioResolverDobleFirma(PantallaSupervisionCajaViewModel Pantalla, bool Aprobar)
{
    public string Titulo => Aprobar ? "Aprobar solicitud" : "Rechazar solicitud";
    public System.Windows.Input.ICommand Confirmar => Aprobar ? Pantalla.AprobarSolicitudCommand : Pantalla.RechazarSolicitudCommand;
}

/// <summary>Supervisión de caja: doble firma, arqueo sorpresivo, reversos y anulación de desembolso.</summary>
public sealed partial class PantallaSupervisionCajaViewModel : PantallaEscrituraViewModel, IPantalla
{
    public PantallaSupervisionCajaViewModel(CanalServicio canal)
        : base(canal)
    {
        BuscadorCreditoAnulacion = new BuscadorCreditoPredictivoViewModel(canal,
            SeleccionarCreditoAnulacionAsync, alInvalidarSeleccion: LimpiarCreditoAnulacion);
    }

    public BuscadorCreditoPredictivoViewModel BuscadorCreditoAnulacion { get; }

    private OpcionBusquedaCredito? _creditoSeleccionado;

    private Task SeleccionarCreditoAnulacionAsync(OpcionBusquedaCredito credito)
    {
        if (PuedeEditar && PuedeAnularDesembolso)
        {
            _creditoSeleccionado = credito;
            CreditoAnularId = credito.CreditoId;
            OnPropertyChanged(nameof(ResumenCreditoAnular));
        }

        return Task.CompletedTask;
    }

    private void LimpiarCreditoAnulacion()
    {
        _creditoSeleccionado = null;
        CreditoAnularId = string.Empty;
        OnPropertyChanged(nameof(ResumenCreditoAnular));
    }
    private const long LimiteActaBytes = 10 * 1024 * 1024;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarActa;
    private ArchivoDigitalCargado? _actaSorpresiva;

    /// <inheritdoc />
    public string Titulo => "Supervisión de caja";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.AprobarOperacionConDobleFirma,
        CatalogoPermisos.HacerArqueoSorpresivo,
        CatalogoPermisos.RevertirTransaccion,
        CatalogoPermisos.AnularDesembolso,
    ];


    public ObservableCollection<OpcionCajaCatalogo> CajasDisponibles { get; } =
        [new OpcionCajaCatalogo(string.Empty, "Seleccione una caja", false)];

    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin testigo")];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;

    public IReadOnlyList<FilaDenominacionArqueo> Denominaciones { get; } = FilaDenominacionArqueo.CrearTablaEcuador();

    public IReadOnlyList<string> ClasificacionesActa { get; } = ["CONFIDENCIAL", "INTERNA", "PUBLICA"];

    [ObservableProperty] public partial int IndicePestana { get; set; }

    [ObservableProperty] public partial bool PuedeDobleFirma { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeArqueoSorpresivo { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVerReversosOAnulacion))]
    public partial bool PuedeRevertir { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVerReversosOAnulacion))]
    public partial bool PuedeAnularDesembolso { get; private set; } = true;

    public bool PuedeVerReversosOAnulacion => PuedeRevertir || PuedeAnularDesembolso;

    // --- Doble firma ---
    [ObservableProperty] public partial string SolicitudId { get; set; } = string.Empty;
    private bool _normalizandoSolicitud;

    partial void OnSolicitudIdChanged(string value)
    {
        ResumenSolicitud = MotivoRechazo = string.Empty;
        if (!_normalizandoSolicitud)
        {
            CancelarConsultaActiva(ConsultarSolicitudCommand);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaySolicitudConsultada))]
    public partial string ResumenSolicitud { get; private set; } = string.Empty;

    public bool HaySolicitudConsultada => !string.IsNullOrWhiteSpace(ResumenSolicitud);
    [ObservableProperty] public partial string MotivoRechazo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResolucion { get; private set; } = string.Empty;

    // --- Arqueo sorpresivo ---
    [ObservableProperty] public partial OpcionCajaCatalogo? CajaSorpresivoSeleccionada { get; set; }
    [ObservableProperty] public partial string CajaSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoSorpresivo))]
    public partial string TurnoSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? TestigoSorpresivoSeleccionado { get; set; }
    [ObservableProperty] public partial string TestigoSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionSorpresivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ClasificacionActa { get; set; } = "CONFIDENCIAL";
    [ObservableProperty] public partial OpcionPoliticaRetencion? PoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string NombreActaSorpresiva { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenArqueoSorpresivo { get; private set; } = string.Empty;

    // --- Reversos y anulación ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTransaccionOriginal))]
    public partial string TransaccionOriginalId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoReverso { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoReverso))]
    public partial string TurnoReversoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudReverso))]
    public partial string SolicitudReversoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCargoSocioReverso))]
    public partial string CargoSocioReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenReverso { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoAnular))]
    public partial string CreditoAnularId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoAnulacion { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAnulacion))]
    public partial string SolicitudAnulacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAnulacion { get; private set; } = string.Empty;

    public string ResumenTurnoSorpresivo => !string.IsNullOrWhiteSpace(TurnoSorpresivoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si selecciona caja, se usará su turno abierto vigente.";

    public string ResumenTransaccionOriginal => !string.IsNullOrWhiteSpace(TransaccionOriginalId)
        ? "Transacción seleccionada para reverso."
        : "Seleccione la transacción que desea revertir.";

    public string ResumenTurnoReverso => !string.IsNullOrWhiteSpace(TurnoReversoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si involucra efectivo, se utilizará el turno abierto vigente.";

    public string ResumenSolicitudReverso => string.IsNullOrWhiteSpace(SolicitudReversoId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public string ResumenCargoSocioReverso => string.IsNullOrWhiteSpace(CargoSocioReversoId)
        ? "Sin cargo de socio a restaurar (opcional)."
        : "Cargo de socio vinculado para restauración.";

    public string ResumenCreditoAnular => _creditoSeleccionado is { } credito
        && string.Equals(credito.CreditoId, CreditoAnularId, StringComparison.OrdinalIgnoreCase)
            ? credito.Etiqueta
            : string.IsNullOrWhiteSpace(CreditoAnularId)
                ? "Seleccione el crédito cuyo desembolso va a anular."
                : "Crédito vinculado para anulación de desembolso.";

    public string ResumenSolicitudAnulacion => string.IsNullOrWhiteSpace(SolicitudAnulacionId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    partial void OnCajaSorpresivoSeleccionadaChanged(OpcionCajaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CajaId) || string.IsNullOrWhiteSpace(CajaSorpresivoId)))
        {
            CajaSorpresivoId = value.CajaId;
        }
    }

    partial void OnTestigoSorpresivoSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        TestigoSorpresivoId = value?.UsuarioId ?? string.Empty;

    partial void OnPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (!PuedeArqueoSorpresivo)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(TurnoSorpresivoId) && Canal.Operativo.TurnoActivoId is { Length: > 0 } turno)
        {
            TurnoSorpresivoId = turno;
        }

        var (cajas, _) = await ConsultasRapidasCanal.ListarCajasDisponiblesAsync(Canal, Plazo(), ct);
        ct.ThrowIfCancellationRequested();
        CajasDisponibles.Clear();
        CajasDisponibles.Add(new OpcionCajaCatalogo(string.Empty, "Seleccione una caja", false));
        foreach (var caja in cajas)
        {
            CajasDisponibles.Add(caja);
        }

        if (string.IsNullOrWhiteSpace(CajaSorpresivoId))
        {
            CajaSorpresivoSeleccionada = CajasDisponibles.FirstOrDefault(caja => string.Equals(caja.CajaId, Canal.Operativo.CajaActivaId, StringComparison.Ordinal))
                ?? (CajasDisponibles.Count > 1 ? CajasDisponibles[1] : CajasDisponibles[0]);
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        ct.ThrowIfCancellationRequested();
        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin testigo"));
        foreach (var u in usuarios)
        {
            UsuariosDisponibles.Add(u);
        }

        if (string.IsNullOrWhiteSpace(TestigoSorpresivoId))
        {
            TestigoSorpresivoSeleccionado = UsuariosDisponibles[0];
        }
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.AprobarOperacionConDobleFirma),
            sesion.TieneCapacidad(CatalogoPermisos.HacerArqueoSorpresivo),
            sesion.TieneCapacidad(CatalogoPermisos.RevertirTransaccion),
            sesion.TieneCapacidad(CatalogoPermisos.AnularDesembolso));
    }

    internal void EstablecerAutorizacion(
        bool puedeDobleFirma,
        bool puedeArqueoSorpresivo,
        bool puedeRevertir,
        bool puedeAnularDesembolso)
    {
        PuedeDobleFirma = puedeDobleFirma;
        PuedeArqueoSorpresivo = puedeArqueoSorpresivo;
        PuedeRevertir = puedeRevertir;
        PuedeAnularDesembolso = puedeAnularDesembolso;
        IndicePestana = puedeDobleFirma ? 0 : puedeArqueoSorpresivo ? 1 : 2;
    }

    internal void ConectarSelectorActa(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionarActa = seleccionar;

    internal void DesconectarSelectorActa(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar)
    {
        if (ReferenceEquals(_seleccionarActa, seleccionar))
        {
            _seleccionarActa = null;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId))
        {
            SolicitudId = Canal.Operativo.UltimaSolicitudAprobacionId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoSorpresivoId = Canal.Operativo.TurnoActivoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.CajaActivaId))
        {
            CajaSorpresivoId = Canal.Operativo.CajaActivaId;
        }
    }

    [RelayCommand]
    private Task ConsultarSolicitudAsync(CancellationToken ct)
    {
        var entrada = string.IsNullOrWhiteSpace(SolicitudId) ? Canal.Operativo.UltimaSolicitudAprobacionId : SolicitudId;
        if (!FormatosOperativos.TryParseUuid(entrada, out var solId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la solicitud de doble firma a consultar.");
            return Task.CompletedTask;
        }

        _normalizandoSolicitud = true;
        try
        {
            SolicitudId = solId.ToString("D");
        }
        finally
        {
            _normalizandoSolicitud = false;
        }
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeDobleFirma,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .ConsultarSolicitudAsync(
                        new ConsultarSolicitudAprobacionSolicitud { SolicitudId = solId.ToString("D") },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Error is null && r.Solicitud is not null,
            static r => r.Error,
            r =>
            {
                var s = r.Solicitud!;
                Canal.Operativo.UltimaSolicitudAprobacionId = s.SolicitudId;
                ResumenSolicitud = $"{EtiquetaOperacion(s.Operacion)} · Estado {EtiquetaDobleFirma(s.Estado)} · Monto {FormatosOperativos.FormatearDolares(s.MontoCentavos)} · "
                    + $"Solicitante {s.Solicitante} ({FechaVisible.Formatear(s.FechaSolicitudUtc)})";
            },
            () => ResumenSolicitud = string.Empty,
            static () => false,
            "No se pudo consultar la solicitud de doble firma.",
            ct);
    }

    [RelayCommand]
    private void ConfirmarAprobacion() => AbrirResolucion(aprobar: true);

    [RelayCommand]
    private void ConfirmarRechazo() => AbrirResolucion(aprobar: false);

    private void AbrirResolucion(bool aprobar)
    {
        if (PuedeEditar && PuedeDobleFirma && !MostrarFormularioFlotante)
        {
            if (string.IsNullOrWhiteSpace(ResumenSolicitud))
            {
                PublicarAviso(TipoNotificacion.Advertencia, "Consulte la solicitud antes de resolverla.");
                return;
            }

            AbrirModalFlotante(new FormularioResolverDobleFirma(this, aprobar));
        }
    }

    [RelayCommand]
    private Task AprobarSolicitudAsync(CancellationToken ct) =>
        ResolverSolicitudInternoAsync(aprobar: true, ct);

    [RelayCommand]
    private Task RechazarSolicitudAsync(CancellationToken ct) =>
        ResolverSolicitudInternoAsync(aprobar: false, ct);

    private Task ResolverSolicitudInternoAsync(bool aprobar, CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeDobleFirma || !FormatosOperativos.TryParseUuid(SolicitudId, out var solId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de solicitud de aprobación.");
            return Task.CompletedTask;
        }

        if (!aprobar && string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el motivo para rechazar la solicitud.");
            return Task.CompletedTask;
        }

        var solicitud = new ResolverSolicitudAprobacionSolicitud
        {
            SolicitudId = solId.ToString("D"),
            Aprobar = aprobar,
            MotivoRechazo = aprobar ? string.Empty : MotivoRechazo.Trim(),
        };

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.ResolverSolicitudAprobacion,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .ResolverSolicitudAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Error is null && !string.IsNullOrWhiteSpace(r.SolicitudId)
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo resolver la solicitud." },
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                ResumenResolucion = $"Solicitud resuelta · Estado {EtiquetaDobleFirma(r.Estado)} · Fecha {FechaVisible.Formatear(r.FechaResolucionUtc)}";
                PublicarAviso(TipoNotificacion.Exito, $"Solicitud resuelta: {EtiquetaDobleFirma(r.Estado)}.");
            },
            ct);
    }

    [RelayCommand]
    private Task PrevisualizarSorpresivoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeArqueoSorpresivo)
        {
            return Task.CompletedTask;
        }

        if (FilaDenominacionArqueo.ObtenerErrorConteo(Denominaciones) is { } errorConteo)
        {
            PublicarAviso(TipoNotificacion.Error, errorConteo);
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(CajaSorpresivoId, out var cajaId)
            || !FormatosOperativos.TryParseUuidOpcional(TurnoSorpresivoId, out var turnoId)
            || (cajaId.Length == 0 && turnoId.Length == 0))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la caja o del turno abierto para ejecutar el arqueo sorpresivo.");
            return Task.CompletedTask;
        }

        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeArqueoSorpresivo,
            async token =>
            {
                var sol = new ArquearSorpresivoSolicitud { CajaId = cajaId, TurnoId = turnoId };
                sol.Detalles.AddRange(ConstruirDetallesSorpresivo());
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .ArquearSorpresivoAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                CajaSorpresivoId = r.CajaId;
                TurnoSorpresivoId = r.TurnoId;
                ResumenArqueoSorpresivo = $"Sistema {FormatosOperativos.FormatearDolares(r.TotalSistema?.Centavos ?? 0)} · "
                    + $"Físico {FormatosOperativos.FormatearDolares(r.TotalFisico?.Centavos ?? 0)} · "
                    + $"Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)} ({EtiquetaArqueo(r.Resultado)})"
                    + (r.RequiereJustificacion ? " · Requiere justificación" : string.Empty);
                PublicarAviso(TipoNotificacion.Informacion, $"Previsualización sorpresiva: {EtiquetaArqueo(r.Resultado)}.");
            },
            () => ResumenArqueoSorpresivo = string.Empty,
            static () => false,
            "No se pudo calcular el arqueo sorpresivo.",
            ct);
    }

    internal Task CargarActaSorpresivaAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteActaBytes,
            archivo =>
            {
                _actaSorpresiva = archivo;
                NombreActaSorpresiva = archivo.Nombre;
            },
            "No se pudo leer el acta seleccionada.",
            ct);

    [RelayCommand]
    private Task ElegirActaSorpresivaAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarActa,
            LimiteActaBytes,
            archivo =>
            {
                _actaSorpresiva = archivo;
                NombreActaSorpresiva = archivo.Nombre;
            },
            "No se pudo leer el acta seleccionada.",
            ct);

    [RelayCommand]
    private Task CerrarArqueoSorpresivoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeArqueoSorpresivo)
        {
            return Task.CompletedTask;
        }

        if (FilaDenominacionArqueo.ObtenerErrorConteo(Denominaciones) is { } errorConteo)
        {
            PublicarAviso(TipoNotificacion.Error, errorConteo);
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(CajaSorpresivoId, out var cajaId)
            || !FormatosOperativos.TryParseUuidOpcional(TurnoSorpresivoId, out var turnoId)
            || !FormatosOperativos.TryParseUuid(TestigoSorpresivoId, out var testigoId)
            || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId)
            || (cajaId.Length == 0 && turnoId.Length == 0))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique los identificadores de caja/turno, política de retención y seleccione el testigo obligatorio del arqueo.");
            return Task.CompletedTask;
        }

        var testigoIdStr = testigoId.ToString("D");

        if (_actaSorpresiva is not { } acta)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el acta firmada del arqueo sorpresivo.");
            return Task.CompletedTask;
        }

        var solicitud = new CerrarArqueoSorpresivoSolicitud
        {
            CajaId = cajaId,
            TurnoId = turnoId,
            TestigoId = testigoIdStr,
            Justificacion = JustificacionSorpresivo.Trim(),
            Acta = new ActaArqueoSorpresivoContrato
            {
                NombreArchivo = acta.Nombre,
                Clasificacion = ClasificacionActa,
                Contenido = acta.Contenido,
                PoliticaRetencionId = politicaId.ToString("D"),
                HuellaSha256Esperada = acta.HuellaSha256,
                TamanoBytesDeclarado = acta.TamanoBytes,
            },
        };
        solicitud.Detalles.AddRange(ConstruirDetallesSorpresivo());

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.HacerArqueoSorpresivo,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .CerrarArqueoSorpresivoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo cerrar el arqueo sorpresivo." },
            r =>
            {
                ResumenArqueoSorpresivo = $"Arqueo registrado ({EtiquetaArqueo(r.Resultado)}) · Turno {EtiquetaTurno(r.EstadoTurno)} · Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Arqueo sorpresivo cerrado ({EtiquetaArqueo(r.Resultado)}). El turno sigue {r.EstadoTurno}.");
            },
            ct);
    }

    [RelayCommand]
    private Task RevertirTransaccionAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeRevertir)
        {
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuid(TransaccionOriginalId, out var txId)
            || string.IsNullOrWhiteSpace(MotivoReverso)
            || !FormatosOperativos.TryParseUuidOpcional(TurnoReversoId, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudReversoId, out var solId)
            || !FormatosOperativos.TryParseUuidOpcional(CargoSocioReversoId, out var cargoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la transacción original, motivo del reverso y identificadores opcionales válidos.");
            return Task.CompletedTask;
        }

        var solicitud = new RevertirTransaccionSolicitud
        {
            TransaccionOriginalId = txId.ToString("D"),
            Motivo = MotivoReverso.Trim(),
            TurnoId = turnoId,
            SolicitudAprobacionId = solId,
            CargoSocioId = cargoId,
        };

        return EjecutarEscrituraAsync(
            "D2.RevertirTransaccion",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .RevertirTransaccionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo revertir la transacción." },
            r =>
            {
                ResumenReverso = $"Comp. reverso {r.ComprobanteReverso} · Asiento {r.NumeroAsientoReverso} · "
                    + $"Compensación {r.TipoCompensacion} · Valor {FormatosOperativos.FormatearDolares(r.Valor?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Transacción revertida · Comprobante {r.ComprobanteReverso}.");
            },
            ct);
    }

    [RelayCommand]
    private Task AnularDesembolsoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAnularDesembolso)
        {
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuid(CreditoAnularId, out var credId)
            || string.IsNullOrWhiteSpace(MotivoAnulacion)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAnulacionId, out var solId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador del crédito, motivo de anulación y identificador opcional de solicitud.");
            return Task.CompletedTask;
        }

        var solicitud = new AnularDesembolsoSolicitud
        {
            CreditoId = credId.ToString("D"),
            Motivo = MotivoAnulacion.Trim(),
            SolicitudAprobacionId = solId,
        };

        return EjecutarEscrituraAsync(
            "D2.AnularDesembolso",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .AnularDesembolsoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo anular el desembolso." },
            r =>
            {
                ResumenAnulacion = $"Comp. {r.ComprobanteAnulacion} · Asiento {r.NumeroAsiento} · "
                    + $"Debitado {FormatosOperativos.FormatearDolares(r.ValorNetoDebitado?.Centavos ?? 0)} · Crédito {EstadoListadoCredito.DesdeCodigo(r.EstadoCreditoResultante).Etiqueta}";
                PublicarAviso(TipoNotificacion.Exito, $"Desembolso anulado · Comprobante {r.ComprobanteAnulacion}.");
            },
            ct);
    }

    private static string EtiquetaDobleFirma(string estado) => estado switch
    {
        "PENDIENTE" => "Pendiente",
        "APROBADA" => "Aprobada",
        "RECHAZADA" => "Rechazada",
        "VENCIDA" => "Vencida",
        "CONSUMIDA" => "Utilizada",
        _ => "Sin estado disponible",
    };

    private static string EtiquetaArqueo(string resultado) => resultado switch
    {
        "CUADRADO" or "CUADRA" or "EXACTO" => "Sin diferencias",
        "SOBRANTE" => "Sobrante",
        "FALTANTE" => "Faltante",
        _ => "Resultado registrado",
    };

    private static string EtiquetaTurno(string estado) => estado switch
    {
        "ABIERTO" => "abierto",
        "CERRADO" => "cerrado",
        _ => "con estado no disponible",
    };

    private static string EtiquetaOperacion(string operacion) => operacion switch
    {
        "D1.RetirarAhorro" => "Retiro de ahorro",
        "D1.TransferirEntreCuentas" => "Transferencia de ahorro",
        "D1.MoverEfectivoConLaBoveda" => "Movimiento de bóveda",
        "D2.AnularDesembolso" => "Anulación de desembolso",
        "D2.RevertirTransaccion" => "Reverso de transacción",
        _ => "Operación con doble firma",
    };

    private IEnumerable<DetalleConteoSorpresivoContrato> ConstruirDetallesSorpresivo() =>
        FilaDenominacionArqueo.ConstruirDetalles(
            Denominaciones,
            static (dinero, cantidad) => new DetalleConteoSorpresivoContrato { Denominacion = dinero, Cantidad = cantidad });

    internal void AlDesmontarVista()
    {
        CancelarConsultaActiva(ConsultarSolicitudCommand, PrevisualizarSorpresivoCommand);
        BuscadorCreditoAnulacion.CancelarConsultas();
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarSolicitudCommand, PrevisualizarSorpresivoCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarSolicitudCommand, PrevisualizarSorpresivoCommand);
        _seleccionarActa = null;
        BuscadorCreditoAnulacion.Dispose();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        SolicitudId = ResumenSolicitud = MotivoRechazo = ResumenResolucion = string.Empty;
        CajaSorpresivoId = TurnoSorpresivoId = TestigoSorpresivoId = JustificacionSorpresivo =
            NombreActaSorpresiva = ResumenArqueoSorpresivo = string.Empty;
        CajaSorpresivoSeleccionada = CajasDisponibles.FirstOrDefault();
        TestigoSorpresivoSeleccionado = UsuariosDisponibles.FirstOrDefault();
        PoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        PoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        ClasificacionActa = "CONFIDENCIAL";
        _actaSorpresiva = null;
        FilaDenominacionArqueo.Reiniciar(Denominaciones);

        TransaccionOriginalId = MotivoReverso = TurnoReversoId = SolicitudReversoId = CargoSocioReversoId = ResumenReverso = string.Empty;
        BuscadorCreditoAnulacion.Limpiar();
        CreditoAnularId = MotivoAnulacion = SolicitudAnulacionId = ResumenAnulacion = string.Empty;
    }
}
