using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Aprobaciones;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Supervisión de caja: doble firma, arqueo sorpresivo, reversos y anulación de desembolso.</summary>
public sealed partial class PantallaSupervisionCajaViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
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
        "d2.aprobar_operacion_con_doble_firma",
        "d2.hacer_arqueo_sorpresivo",
        "d2.revertir_transaccion",
        "d2.anular_desembolso",
    ];

    internal override string? RolRequerido => null;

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
    [ObservableProperty] public partial string ResumenSolicitud { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MotivoRechazo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenResolucion { get; private set; } = string.Empty;

    // --- Arqueo sorpresivo ---
    [ObservableProperty] public partial string CajaSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TestigoSorpresivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionSorpresivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ClasificacionActa { get; set; } = "CONFIDENCIAL";
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreActaSorpresiva { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenArqueoSorpresivo { get; private set; } = string.Empty;

    // --- Reversos y anulación ---
    [ObservableProperty] public partial string TransaccionOriginalId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoReverso { get; set; } = string.Empty;
    [ObservableProperty] public partial string TurnoReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CargoSocioReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenReverso { get; private set; } = string.Empty;

    [ObservableProperty] public partial string CreditoAnularId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoAnulacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAnulacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAnulacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.PuedeOperar(sesion.EsSupervisor, "d2.aprobar_operacion_con_doble_firma"),
            sesion.PuedeOperar(sesion.EsSupervisor, "d2.hacer_arqueo_sorpresivo"),
            !sesion.EsAuditor && sesion.TienePermiso("d2.revertir_transaccion"),
            !sesion.EsAuditor && sesion.TienePermiso("d2.anular_desembolso"));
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

        SolicitudId = solId.ToString("D");
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeDobleFirma,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient>()
                    .ConsultarSolicitudAsync(
                        new ConsultarSolicitudAprobacionSolicitud { SolicitudId = SolicitudId },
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
                ResumenSolicitud = $"{s.Operacion} · Estado {s.Estado} · Monto {FormatosOperativos.FormatearDolares(s.MontoCentavos)} · "
                    + $"Solicitante {s.Solicitante} ({FechaVisible.Formatear(s.FechaSolicitudUtc)})";
            },
            () => ResumenSolicitud = string.Empty,
            static () => false,
            "No se pudo consultar la solicitud de doble firma.",
            ct);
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
                ResumenResolucion = $"Solicitud {r.SolicitudId} · Estado {r.Estado} · Resuelta {FechaVisible.Formatear(r.FechaResolucionUtc)}";
                PublicarAviso(TipoNotificacion.Exito, $"Solicitud resuelta: {r.Estado}.");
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
                    + $"Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)} ({r.Resultado})"
                    + (r.RequiereJustificacion ? " · Requiere justificación" : string.Empty);
                PublicarAviso(TipoNotificacion.Informacion, $"Previsualización sorpresiva: {r.Resultado}.");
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
            || !FormatosOperativos.TryParseUuidOpcional(TestigoSorpresivoId, out var testigoId)
            || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId)
            || (cajaId.Length == 0 && turnoId.Length == 0))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique los identificadores de caja/turno, política de retención y testigo.");
            return Task.CompletedTask;
        }

        if (_actaSorpresiva is not { } acta)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el acta firmada del arqueo sorpresivo.");
            return Task.CompletedTask;
        }

        var solicitud = new CerrarArqueoSorpresivoSolicitud
        {
            CajaId = cajaId,
            TurnoId = turnoId,
            TestigoId = testigoId,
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
                ResumenArqueoSorpresivo = $"Arqueo {r.ArqueoId} ({r.Resultado}) · Turno continúa {r.EstadoTurno} · Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Arqueo sorpresivo cerrado ({r.Resultado}). El turno sigue {r.EstadoTurno}.");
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
                    + $"Debitado {FormatosOperativos.FormatearDolares(r.ValorNetoDebitado?.Centavos ?? 0)} · Crédito {r.EstadoCreditoResultante}";
                PublicarAviso(TipoNotificacion.Exito, $"Desembolso anulado · Comprobante {r.ComprobanteAnulacion}.");
            },
            ct);
    }

    private IEnumerable<DetalleConteoSorpresivoContrato> ConstruirDetallesSorpresivo() =>
        Denominaciones
            .Where(static d => d.Cantidad > 0)
            .Select(static d => new DetalleConteoSorpresivoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarSolicitudCommand, PrevisualizarSorpresivoCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarSolicitudCommand, PrevisualizarSorpresivoCommand);
        _seleccionarActa = null;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        SolicitudId = ResumenSolicitud = MotivoRechazo = ResumenResolucion = string.Empty;
        CajaSorpresivoId = TurnoSorpresivoId = TestigoSorpresivoId = JustificacionSorpresivo =
            PoliticaRetencionId = NombreActaSorpresiva = ResumenArqueoSorpresivo = string.Empty;
        ClasificacionActa = "CONFIDENCIAL";
        _actaSorpresiva = null;
        foreach (var fila in Denominaciones)
        {
            fila.CantidadTexto = "0";
        }

        TransaccionOriginalId = MotivoReverso = TurnoReversoId = SolicitudReversoId = CargoSocioReversoId = ResumenReverso = string.Empty;
        CreditoAnularId = MotivoAnulacion = SolicitudAnulacionId = ResumenAnulacion = string.Empty;
    }
}
