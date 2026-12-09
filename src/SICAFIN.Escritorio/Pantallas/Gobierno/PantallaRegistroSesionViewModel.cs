using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra la sesión de un órgano y muestra el quórum confirmado por el servidor.</summary>
public sealed partial class PantallaRegistroSesionViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private const string Operacion = "REGISTRAR_SESION";
    private const string Tabla = "gob_sesion";
    private const string FormatoUtc = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private static readonly string[] FormatosRespuesta = ["O", FormatoUtc];
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public string Titulo => "Registrar sesión";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d4.registrar_sesion_y_resoluciones"];

    internal override string RolRequerido => "SECRETARIO";

    public IReadOnlyList<OpcionClaseSesion> Clases { get; } =
    [
        new(ClaseSesionContrato.ClaseSesionOrdinaria, "ORDINARIA", "Ordinaria"),
        new(ClaseSesionContrato.ClaseSesionExtraordinaria, "EXTRAORDINARIA", "Extraordinaria"),
        new(ClaseSesionContrato.ClaseSesionInformativa, "INFORMATIVA", "Informativa"),
    ];
    public IReadOnlyList<OpcionModalidadSesion> Modalidades { get; } =
    [
        new(ModalidadSesionContrato.ModalidadSesionPresencial, "PRESENCIAL", "Presencial"),
        new(ModalidadSesionContrato.ModalidadSesionVirtual, "VIRTUAL", "Virtual"),
    ];
    public IReadOnlyList<OpcionConvocatoriaSesion> Convocatorias { get; } = [new(1, "Primera"), new(2, "Segunda")];
    public IReadOnlyList<OpcionDesfaseSesion> Desfases { get; } =
    [
        new(TimeSpan.FromHours(-5), "UTC−05:00"),
        new(TimeSpan.FromHours(-6), "UTC−06:00"),
        new(TimeSpan.Zero, "UTC"),
    ];

    [ObservableProperty] public partial string? OrganoId { get; set; }
    [ObservableProperty] public partial OpcionClaseSesion? Clase { get; set; }
    [ObservableProperty] public partial OpcionModalidadSesion? Modalidad { get; set; }
    [ObservableProperty] public partial OpcionConvocatoriaSesion? Convocatoria { get; set; }
    [ObservableProperty] public partial string? Habilitados { get; set; }
    [ObservableProperty] public partial string? Presentes { get; set; }
    [ObservableProperty] public partial OpcionDesfaseSesion? Desfase { get; set; }
    [ObservableProperty] public partial DateTime? FechaInicio { get; set; }
    [ObservableProperty] public partial string? HoraInicio { get; set; }
    [ObservableProperty] public partial bool RegistrarCierre { get; set; }
    [ObservableProperty] public partial DateTime? FechaFin { get; set; }
    [ObservableProperty] public partial string? HoraFin { get; set; }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || PrepararCaptura() is not { } captura)
        {
            return Task.CompletedTask;
        }

        return RegistrarSesionYReconsultarAsync(captura, ct);
    }

    private async Task RegistrarSesionYReconsultarAsync(CapturaSesion captura, CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraPersonalizadaAsync(
            Operacion,
            (id, token) => EnviarAltaAsync(captura, id, token),
            (id, _, token) => RecuperarAltaAsync(captura, id, token),
            (resultado, _) =>
            {
                ProcesarResultado(resultado);
                return Task.CompletedTask;
            },
            ct);

        if (_sesionesConsultadas && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarSesionesAsync(_filtroSesionesAplicado, _soloConQuorumAplicado, ct, Mensaje);
        }
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        ReiniciarConsultasSesiones();
    }

    private CapturaSesion? PrepararCaptura()
    {
        if (!Guid.TryParseExact(OrganoId?.Trim(), "D", out var organoId) || organoId == Guid.Empty ||
            Clase is not { } clase || Modalidad is not { } modalidad || Convocatoria is not { } convocatoria)
        {
            return Avisar("Ingrese el UUID del órgano registrado y seleccione la clase, la modalidad y la convocatoria.");
        }

        if (!int.TryParse(Habilitados?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var habilitados) || habilitados < 1 ||
            !int.TryParse(Presentes?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var presentes) || presentes > habilitados)
        {
            return Avisar("Ingrese al menos un habilitado. Los presentes deben estar entre cero y la cantidad de habilitados.");
        }

        if (Desfase is not { } desfase || !ConvertirUtc(FechaInicio, HoraInicio, desfase.Valor, out var inicio))
        {
            return Avisar("Seleccione el desfase horario e ingrese la fecha y la hora de inicio en formato HH:mm.");
        }

        DateTimeOffset? fin = null;
        if (RegistrarCierre)
        {
            if (!ConvertirUtc(FechaFin, HoraFin, desfase.Valor, out var cierre) || cierre < inicio)
            {
                return Avisar("Ingrese la fecha y la hora del cierre. El cierre no puede ser anterior al inicio.");
            }
            fin = cierre;
        }

        return new CapturaSesion(organoId, clase, modalidad, convocatoria.Numero, habilitados, presentes, inicio, fin);
    }

    private async Task<RespuestaCaptura> EnviarAltaAsync(CapturaSesion captura, Guid id, CancellationToken ct)
    {
        var cliente = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>();
        using var llamada = cliente.RegistrarSesionAsync(new RegistrarSesionSolicitud
        {
            ComandoId = new ComandoId { Valor = id.ToString("D") },
            OrganoId = captura.OrganoId.ToString("D"),
            Clase = captura.Clase.Codigo,
            Modalidad = captura.Modalidad.Codigo,
            InicioUtc = captura.Inicio.ToString(FormatoUtc, CultureInfo.InvariantCulture),
            FinUtc = captura.Fin?.ToString(FormatoUtc, CultureInfo.InvariantCulture) ?? string.Empty,
            SociosHabilitados = captura.Habilitados,
            Presentes = captura.Presentes,
            ConvocatoriaNumero = captura.Convocatoria,
        }, deadline: Plazo(), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        if (respuesta.Error is { } error)
        {
            return new RespuestaCaptura(null, error);
        }

        if (respuesta.Exito && respuesta.Sesion is { } sesion &&
            Guid.TryParseExact(sesion.SesionId, "D", out var sesionId) && sesionId != Guid.Empty &&
            Guid.TryParseExact(sesion.OrganoId, "D", out var organoId) && organoId == captura.OrganoId &&
            sesion.Clase == captura.Clase.Codigo && sesion.Modalidad == captura.Modalidad.Codigo &&
            sesion.SociosHabilitados == captura.Habilitados && sesion.Presentes == captura.Presentes &&
            sesion.ConvocatoriaNumero == captura.Convocatoria &&
            CoincideInstante(sesion.InicioUtc, captura.Inicio) && CoincideInstante(sesion.FinUtc, captura.Fin))
        {
            return new RespuestaCaptura(new ComprobanteSesion(sesionId, sesion.Quorum), null);
        }

        return new RespuestaCaptura(null, new Error { Mensaje = "El servicio no devolvió un comprobante válido para esta sesión." });
    }

    private async Task<RespuestaCaptura?> RecuperarAltaAsync(CapturaSesion captura, Guid id, CancellationToken ct)
    {
        var cliente = Canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != Operacion || estado.EntidadTabla != Tabla ||
            !Guid.TryParseExact(estado.RegistroId, "D", out var sesionId) || sesionId == Guid.Empty)
        {
            return null;
        }

        try
        {
            var recuperada = JsonSerializer.Deserialize<SesionPersistida>(estado.ResultadoJson, OpcionesJson);
            return recuperada is { Quorum: { } quorum }
                   && recuperada.SesionId == sesionId && recuperada.OrganoId == captura.OrganoId
                   && recuperada.Clase == captura.Clase.Literal && recuperada.Modalidad == captura.Modalidad.Literal
                   && recuperada.InicioUtc == captura.Inicio && recuperada.FinUtc == captura.Fin
                   && recuperada.SociosHabilitados == captura.Habilitados && recuperada.Presentes == captura.Presentes
                   && recuperada.ConvocatoriaNumero == captura.Convocatoria
                ? new RespuestaCaptura(new ComprobanteSesion(sesionId, quorum), null)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void ProcesarResultado(ResultadoComandoEscritura<RespuestaCaptura> resultado)
    {
        if (resultado.Estado == EstadoComandoEscritura.Confirmado && resultado.Valor?.Comprobante is { } confirmada)
        {
            LimpiarFormulario();
            PublicarAviso(TipoNotificacion.Exito, confirmada.Quorum
                ? $"Sesión registrada con quórum. Identificador: {confirmada.Id:D}."
                : $"Sesión registrada sin quórum. No se pueden adoptar resoluciones en esta sesión. Identificador: {confirmada.Id:D}.");
            return;
        }

        var error = resultado.Valor?.Error;
        var codigo = error?.Codigo ?? resultado.CodigoError;
        var mensaje = error?.Mensaje ?? resultado.Mensaje;
        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo confirmar la sesión." : mensaje, codigo);
        NotificarErrorSesion(codigo);
    }

    protected override void LimpiarFormulario()
    {
        OrganoId = Habilitados = Presentes = HoraInicio = HoraFin = null;
        Clase = null;
        Modalidad = null;
        Convocatoria = null;
        Desfase = null;
        FechaInicio = FechaFin = null;
        RegistrarCierre = false;
    }

    private CapturaSesion? Avisar(string mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, mensaje);
        return null;
    }

    private static bool ConvertirUtc(DateTime? fecha, string? hora, TimeSpan desfase, out DateTimeOffset instante)
    {
        instante = default;
        if (fecha is not { } dia ||
            !TimeOnly.TryParseExact(hora?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var reloj))
        {
            return false;
        }

        var ticks = dia.Date.Ticks + reloj.Ticks - desfase.Ticks;
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
        {
            return false;
        }

        instante = new DateTimeOffset(ticks, TimeSpan.Zero);
        return true;
    }

    private static bool CoincideInstante(string texto, DateTimeOffset? esperado) => esperado is null
        ? string.IsNullOrEmpty(texto)
        : DateTimeOffset.TryParseExact(texto, FormatosRespuesta, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fecha)
          && fecha.Offset == TimeSpan.Zero && fecha == esperado;

    private sealed record CapturaSesion(Guid OrganoId, OpcionClaseSesion Clase, OpcionModalidadSesion Modalidad,
        int Convocatoria, int Habilitados, int Presentes, DateTimeOffset Inicio, DateTimeOffset? Fin);
    private sealed record SesionPersistida(Guid SesionId, Guid OrganoId, string? Clase, string? Modalidad,
        DateTimeOffset? InicioUtc, DateTimeOffset? FinUtc, int? SociosHabilitados, int? Presentes, bool? Quorum, int? ConvocatoriaNumero);
    private sealed record ComprobanteSesion(Guid Id, bool Quorum);
    private sealed record RespuestaCaptura(ComprobanteSesion? Comprobante, Error? Error);
}

public sealed record OpcionClaseSesion(ClaseSesionContrato Codigo, string Literal, string Etiqueta);
public sealed record OpcionModalidadSesion(ModalidadSesionContrato Codigo, string Literal, string Etiqueta);
public sealed record OpcionConvocatoriaSesion(int Numero, string Etiqueta);
public sealed record OpcionDesfaseSesion(TimeSpan Valor, string Etiqueta);
