using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una solicitud de derechos LOPDP.</summary>
public sealed record FormularioDerechoTitular(PantallaDerechosTitularViewModel Pantalla);

/// <summary>Atención de derechos del titular LOPDP y exportación estructurada de portabilidad.</summary>
public sealed partial class PantallaDerechosTitularViewModel : PantallaOperativaViewModel, IPantalla
{
    private string _nombreExportado = "portabilidad.json";
    private byte[] _bytesExportados = [];

    public PantallaDerechosTitularViewModel(CanalServicio canal) : base(canal)
    {
        TablaSolicitudes.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                SolicitudDerechoId = RespSolicitudDerechoId = ExpSolicitudDerechoId = id;
                Canal.Operativo.UltimaSolicitudDerechoId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Derechos del titular y portabilidad";

    /// <inheritdoc />
    public string Modulo => "Privacidad y seguridad";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d13.atender_derechos_del_titular"];

    internal override string RolRequerido => "ADMINISTRADOR_SISTEMA";

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<OpcionContrato> Derechos { get; } =
    [
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularAcceso, "Acceso"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularRectificacion, "Rectificación"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularEliminacion, "Eliminación"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularOposicion, "Oposición"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularPortabilidad, "Portabilidad"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularSuspension, "Suspensión"),
        OpcionContrato.De(DerechoTitularContrato.DerechoTitularNoDecisionAutomatizada, "No decisión automatizada"),
    ];

    public IReadOnlyList<OpcionContrato> Resultados { get; } =
    [
        OpcionContrato.De(ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoAtendida, "Atendida"),
        OpcionContrato.De(ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoNegada, "Negada"),
    ];

    public IReadOnlyList<OpcionContrato> FormatosPortabilidad { get; } =
    [
        OpcionContrato.De(FormatoPortabilidadContrato.FormatoPortabilidadJson, "JSON"),
        OpcionContrato.De(FormatoPortabilidadContrato.FormatoPortabilidadCsv, "CSV"),
    ];

    public TablaTextoViewModel TablaSolicitudes { get; } = new("SOLICITUD", "SOCIO", "DERECHO", "LÍMITE", "RESULTADO");

    // Consulta
    [ObservableProperty] public partial string FiltroSocioId { get; set; } = string.Empty;

    // Registro
    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Derecho { get; set; }
    [ObservableProperty] public partial string RecibidaUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudDerechoId { get; set; } = string.Empty;

    // Respuesta motivada
    [ObservableProperty] public partial string RespSolicitudDerechoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Resultado { get; set; }
    [ObservableProperty] public partial string Motivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string SustentoConservacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string RespondidaUtc { get; set; } = string.Empty;

    // Portabilidad
    [ObservableProperty] public partial string ExpSolicitudDerechoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? FormatoExportacion { get; set; }
    [ObservableProperty] public partial bool TitularAcreditado { get; set; } = true;
    [ObservableProperty] public partial bool TratamientoAutomatizado { get; set; } = true;
    [ObservableProperty] public partial bool ExisteExcepcionLegal { get; set; }
    [ObservableProperty] public partial string DetalleExcepcionLegal { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneArchivoExportado))]
    public partial string ResumenExportacion { get; private set; } = string.Empty;

    /// <summary>Indica si hay un paquete de portabilidad listo para guardar en disco.</summary>
    public bool TieneArchivoExportado => _bytesExportados.Length > 0;

    [RelayCommand]
    private void AbrirRegistrarSolicitud()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioDerechoTitular(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        SocioId = FiltroSocioId = op.UltimoSocioId ?? string.Empty;
        SolicitudDerechoId = RespSolicitudDerechoId = ExpSolicitudDerechoId = op.UltimaSolicitudDerechoId ?? string.Empty;
    }

    [RelayCommand]
    private Task ListarSolicitudesAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroSocioId, out var socio))
        {
            AvisarError("El identificador de socio del filtro no es válido.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ListarSolicitudesDerechosAsync(
                new ListarSolicitudesDerechosSolicitud { SocioId = socio },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaSolicitudes.Cargar(r.Solicitudes.Select(s => new FilaTexto(
                    s.SolicitudDerechoId,
                    s.SocioId,
                    OpcionContrato.EtiquetaDe(Derechos, s.Derecho),
                    FechaVisible.Formatear(s.FechaLimite),
                    OpcionContrato.EtiquetaDe(Resultados, s.Resultado, "Pendiente"),
                    s.SolicitudDerechoId)));
                if (r.Solicitudes.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(SolicitudDerechoId))
                {
                    SolicitudDerechoId = RespSolicitudDerechoId = ExpSolicitudDerechoId = primera.SolicitudDerechoId;
                    Canal.Operativo.UltimaSolicitudDerechoId = primera.SolicitudDerechoId;
                }

                AvisarExito($"Se encontraron {r.Solicitudes.Count} solicitud(es) LOPDP.");
            },
            "No se pudieron listar las solicitudes de derechos del titular.",
            ct,
            TablaSolicitudes.Limpiar);
    }

    [RelayCommand]
    private async Task RegistrarSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Derecho is not { } derecho
            || !FormatosOperativos.TryParseUuid(SocioId, out var socio)
            || !FormatosOperativos.TryParseUtcIso(RecibidaUtc, opcional: true, out var recibida))
        {
            AvisarError("Verifique identificador del socio, derecho solicitado y fecha/hora UTC opcional.");
            return;
        }

        var solicitud = new RegistrarSolicitudDerechoSolicitud
        {
            SocioId = socio.ToString("D"),
            Derecho = derecho.Como<DerechoTitularContrato>(),
            RecibidaUtc = recibida,
        };

        await EscribirAsync(
            "D13.RegistrarSolicitudDerecho",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarSolicitudDerechoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Solicitud is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la solicitud."),
            r =>
            {
                var s = r.Solicitud;
                Canal.Operativo.UltimaSolicitudDerechoId = s.SolicitudDerechoId;
                SolicitudDerechoId = RespSolicitudDerechoId = ExpSolicitudDerechoId = s.SolicitudDerechoId;
                CerrarFormularioFlotanteAlExito();
                AvisarExito($"Solicitud {s.SolicitudDerechoId} registrada. Fecha límite LOPDP: {FechaVisible.Formatear(s.FechaLimite)}.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarRespuesta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Resultado is not { } resultado
            || !FormatosOperativos.TryParseUuid(RespSolicitudDerechoId, out var solId)
            || string.IsNullOrWhiteSpace(Motivo)
            || !FormatosOperativos.TryParseUtcIso(RespondidaUtc, opcional: true, out var respondida))
        {
            AvisarError("Verifique identificador de solicitud, resultado, motivo y fecha/hora UTC opcional.");
            return;
        }

        var solicitud = new ResponderSolicitudDerechoSolicitud
        {
            SolicitudDerechoId = solId.ToString("D"),
            Resultado = resultado.Como<ResultadoSolicitudDerechoContrato>(),
            Motivo = Motivo.Trim(),
            SustentoConservacion = SustentoConservacion.Trim(),
            RespondidaUtc = respondida,
        };

        Confirmar(
            "Responder solicitud de derechos LOPDP",
            $"Se registrará la respuesta definitiva ({resultado.Etiqueta}) para la solicitud {solicitud.SolicitudDerechoId}.",
            "Registrar respuesta",
            ct => EscribirAsync(
                "D13.ResponderSolicitudDerecho",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.ResponderSolicitudDerechoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Solicitud is not null ? null : ErrorPorDefecto(r.Error, "No se pudo responder la solicitud."),
                r =>
                {
                    Canal.Operativo.UltimaSolicitudDerechoId = r.Solicitud.SolicitudDerechoId;
                    AvisarExito($"Respuesta registrada ({r.Solicitud.Resultado}).");
                },
                ct));
    }

    [RelayCommand]
    private async Task ExportarPortabilidadAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (FormatoExportacion is not { } formato
            || !FormatosOperativos.TryParseUuid(ExpSolicitudDerechoId, out var solId))
        {
            AvisarError("Verifique identificador de solicitud de portabilidad y formato.");
            return;
        }

        var solicitud = new ExportarDatosPortabilidadSolicitud
        {
            SolicitudDerechoId = solId.ToString("D"),
            Formato = formato.Como<FormatoPortabilidadContrato>(),
            TitularAcreditado = TitularAcreditado,
            TratamientoAutomatizado = TratamientoAutomatizado,
            ExisteExcepcionLegal = ExisteExcepcionLegal,
            DetalleExcepcionLegal = DetalleExcepcionLegal.Trim(),
        };

        await EscribirAsync(
            "D13.ExportarDatosPortabilidad",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ExportarDatosPortabilidadAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo exportar los datos de portabilidad."),
            r =>
            {
                LimpiarBytesExportados();
                _nombreExportado = string.IsNullOrWhiteSpace(r.NombreArchivo) ? "portabilidad.dat" : r.NombreArchivo;
                _bytesExportados = r.Contenido.ToByteArray();
                ResumenExportacion = $"Exportado {_nombreExportado} ({r.TipoContenido}) · SHA-256 {r.HuellaSha256} · Acceso {r.AccesoDatoId}.";
                AvisarExito("Archivo de portabilidad generado y listo para guardar.");
            },
            ct);
    }

    [RelayCommand]
    private Task GuardarExportacionAsync(CancellationToken ct) =>
        _bytesExportados.Length == 0
            ? Task.CompletedTask
            : GuardarArchivoAsync(_nombreExportado, _bytesExportados, ct);

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        LimpiarBytesExportados();
        CancelarConsultaActiva(ListarSolicitudesCommand);
    }

    protected override void AlLiberar()
    {
        LimpiarBytesExportados();
        CancelarConsultaActiva(ListarSolicitudesCommand);
        base.AlLiberar();
    }

    private void LimpiarBytesExportados()
    {
        if (_bytesExportados.Length > 0)
        {
            CryptographicOperations.ZeroMemory(_bytesExportados);
            _bytesExportados = [];
        }
    }

    protected override void LimpiarFormulario()
    {
        FiltroSocioId = SocioId = RecibidaUtc = SolicitudDerechoId = RespSolicitudDerechoId =
            Motivo = SustentoConservacion = RespondidaUtc = ExpSolicitudDerechoId = DetalleExcepcionLegal = string.Empty;
        Derecho = Resultado = FormatoExportacion = null;
        TitularAcreditado = TratamientoAutomatizado = true;
        ExisteExcepcionLegal = false;
        LimpiarBytesExportados();
        _nombreExportado = "portabilidad.json";
        ResumenExportacion = string.Empty;
        TablaSolicitudes.Limpiar();
    }
}
