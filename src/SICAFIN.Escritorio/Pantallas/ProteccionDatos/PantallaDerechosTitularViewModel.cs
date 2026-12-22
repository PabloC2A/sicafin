using System.Globalization;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una solicitud de derechos LOPDP.</summary>
public sealed record FormularioDerechoTitular(PantallaDerechosTitularViewModel Pantalla);

/// <summary>Formulario modal para registrar la respuesta motivada a una solicitud LOPDP.</summary>
public sealed record FormularioResponderDerechoTitular(PantallaDerechosTitularViewModel Pantalla);

/// <summary>Formulario modal para exportar datos de portabilidad de una solicitud LOPDP.</summary>
public sealed record FormularioPortabilidadTitular(PantallaDerechosTitularViewModel Pantalla);

/// <summary>Atención de derechos del titular LOPDP y exportación estructurada de portabilidad.</summary>
public sealed partial class PantallaDerechosTitularViewModel : PantallaOperativaViewModel, IPantalla
{
    private int _versionBusqueda;
    private int _versionFiltro;
    private int _versionExportacion;
    private readonly Dictionary<string, string> _etiquetasSolicitud = [];
    private readonly Dictionary<string, DerechoTitularContrato> _derechosSolicitud = [];
    private string _nombreExportado = "portabilidad.json";
    private byte[] _bytesExportados = [];

    public PantallaDerechosTitularViewModel(CanalServicio canal) : base(canal)
    {
        TablaSolicitudes.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                SeleccionarSolicitud(id);
                Canal.Operativo.UltimaSolicitudDerechoId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Derechos del titular y portabilidad";

    /// <inheritdoc />
    public string Modulo => "Privacidad y seguridad";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AtenderDerechosDelTitular];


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
    [NotifyPropertyChangedFor(nameof(ResumenFiltroSocio))]
    [ObservableProperty] public partial string FiltroSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroIdentificacionSocio { get; set; } = string.Empty;

    [NotifyPropertyChangedFor(nameof(ResumenFiltroSocio))]
    [ObservableProperty] public partial string NombreFiltroSocio { get; private set; } = string.Empty;

    public string ResumenFiltroSocio => string.IsNullOrWhiteSpace(FiltroSocioId)
        ? "Mostrando solicitudes de todos los socios."
        : string.IsNullOrWhiteSpace(NombreFiltroSocio)
            ? "Filtrando por socio vinculado desde sesión."
            : $"Filtrando solicitudes de {NombreFiltroSocio}.";

    partial void OnFiltroIdentificacionSocioChanged(string value)
    {
        _versionFiltro++;
        ListarSolicitudesCommand.Cancel();
        NombreFiltroSocio = FiltroSocioId = string.Empty;
        LimpiarListado();
    }

    [ObservableProperty] public partial int TotalSolicitudes { get; private set; }
    [ObservableProperty] public partial int Pendientes { get; private set; }
    [ObservableProperty] public partial int Vencidas { get; private set; }
    [ObservableProperty] public partial bool TieneResumenSolicitudes { get; private set; }

    private void SeleccionarSolicitud(string id)
    {
        _versionExportacion++;
        CancelarConfirmacion();
        LimpiarBytesExportados();
        ResumenExportacion = string.Empty;
        SolicitudDerechoId = RespSolicitudDerechoId = ExpSolicitudDerechoId = id;
        OnPropertyChanged(nameof(ResumenRespSolicitudDerecho));
        OnPropertyChanged(nameof(ResumenExpSolicitudDerecho));
        if (!string.IsNullOrWhiteSpace(id))
        {
            Canal.Operativo.UltimaSolicitudDerechoId = id;
        }
    }

    private void LimpiarListado()
    {
        TablaSolicitudes.Limpiar();
        _etiquetasSolicitud.Clear();
        _derechosSolicitud.Clear();
        TotalSolicitudes = Pendientes = Vencidas = 0;
        TieneResumenSolicitudes = false;
        SeleccionarSolicitud(string.Empty);
    }

    // Registro
    [NotifyPropertyChangedFor(nameof(ResumenSocio))]
    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Derecho { get; set; }
    [ObservableProperty] public partial string RecibidaUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudDerechoId { get; set; } = string.Empty;

    // Respuesta motivada
    [NotifyPropertyChangedFor(nameof(ResumenRespSolicitudDerecho))]
    [ObservableProperty] public partial string RespSolicitudDerechoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Resultado { get; set; }
    [ObservableProperty] public partial string Motivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string SustentoConservacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string RespondidaUtc { get; set; } = string.Empty;

    // Portabilidad
    [NotifyPropertyChangedFor(nameof(ResumenExpSolicitudDerecho))]
    [ObservableProperty] public partial string ExpSolicitudDerechoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? FormatoExportacion { get; set; }
    [ObservableProperty] public partial bool TitularAcreditado { get; set; } = true;
    [ObservableProperty] public partial bool TratamientoAutomatizado { get; set; } = true;
    [ObservableProperty] public partial bool ExisteExcepcionLegal { get; set; }
    [ObservableProperty] public partial string DetalleExcepcionLegal { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneArchivoExportado))]
    public partial string ResumenExportacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ConfirmacionExportacion { get; private set; } = string.Empty;

    /// <summary>Indica si hay un paquete de portabilidad listo para guardar en disco.</summary>
    public bool TieneArchivoExportado => _bytesExportados.Length > 0;

    [RelayCommand]
    private void AbrirRegistrarSolicitud()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioDerechoTitular(this));
        }
    }

    [RelayCommand]
    private void AbrirResponderSolicitud(FilaTexto? fila)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaSolicitudes.Seleccionada = fila;
            if (RespSolicitudDerechoId != id)
            {
                SeleccionarSolicitud(id);
            }
        }

        if (string.IsNullOrWhiteSpace(RespSolicitudDerechoId))
        {
            AvisarError("Seleccione una solicitud en la tabla.");
            return;
        }

        AbrirModalFlotante(new FormularioResponderDerechoTitular(this));
    }

    [RelayCommand]
    private void AbrirPortabilidad(FilaTexto? fila)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (fila?.Id is { Length: > 0 } id)
        {
            TablaSolicitudes.Seleccionada = fila;
            if (ExpSolicitudDerechoId != id)
            {
                SeleccionarSolicitud(id);
            }
        }

        if (string.IsNullOrWhiteSpace(ExpSolicitudDerechoId))
        {
            AvisarError("Seleccione una solicitud en la tabla.");
            return;
        }

        AbrirModalFlotante(new FormularioPortabilidadTitular(this));
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        _versionBusqueda++;
        _versionFiltro++;
        ListarSolicitudesCommand.Cancel();
        BuscarSocioCommand.Cancel();
        TipoIdentificacionSocioBusqueda = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
        IdentificacionSocioBusqueda = NombreSocioEncontrado = NombreFiltroSocio = string.Empty;
        MostrarCapturaSocio = false;
        SocioId = FiltroSocioId = op.UltimoSocioId ?? string.Empty;
        SeleccionarSolicitud(op.UltimaSolicitudDerechoId ?? string.Empty);
    }

    [RelayCommand]
    private async Task ListarSolicitudesAsync(CancellationToken ct)
    {
        var versionFiltro = _versionFiltro;
        var versionSesion = VersionSesion;
        if (Ocupado || UsuarioActualId is null)
        {
            return;
        }
        if (!string.IsNullOrWhiteSpace(FiltroIdentificacionSocio))
        {
            var documento = FiltroIdentificacionSocio.Trim();
            if (documento.Length is not (10 or 13) || !documento.All(char.IsAsciiDigit))
            {
                PublicarAviso(TipoNotificacion.Advertencia, "Ingrese una cédula o RUC válido para filtrar.");
                return;
            }

            var tipoDocumento = documento.Length == 13 ? "R" : "C";
            var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
                Canal, tipoDocumento, documento, Plazo(), ct);
            if (ct.IsCancellationRequested || versionFiltro != _versionFiltro || !EsSesionVigente(versionSesion))
            {
                return;
            }

            if (persona is null || !persona.EsSocio || string.IsNullOrWhiteSpace(persona.SocioId))
            {
                PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró un socio con esa identificación.");
                return;
            }

            FiltroSocioId = persona.SocioId;
            NombreFiltroSocio = persona.NombreCompleto;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(FiltroSocioId, out var socio))
        {
            AvisarError("El identificador de socio del filtro no es válido.");
            return;
        }

        await LeerAsync(
            token =>
            {
                LimpiarListado();
                return Cliente.ListarSolicitudesDerechosAsync(
                    new ListarSolicitudesDerechosSolicitud { SocioId = socio },
                    deadline: Plazo(),
                    cancellationToken: token);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (versionFiltro != _versionFiltro || !EsSesionVigente(versionSesion))
                {
                    return;
                }

                foreach (var solicitud in r.Solicitudes)
                {
                    _etiquetasSolicitud[solicitud.SolicitudDerechoId] = FormatosOperativos.FormatearReferencia(solicitud.SolicitudDerechoId, FormatosOperativos.EstiloReferencia.UuidMinusculas);
                    _derechosSolicitud[solicitud.SolicitudDerechoId] = solicitud.Derecho;
                }
                TablaSolicitudes.Cargar(r.Solicitudes.Select(s => new FilaTexto(
                    FormatosOperativos.FormatearReferencia(s.SolicitudDerechoId, FormatosOperativos.EstiloReferencia.UuidMinusculas),
                    s.SocioId == FiltroSocioId && !string.IsNullOrWhiteSpace(NombreFiltroSocio)
                        ? NombreFiltroSocio : FormatosOperativos.FormatearReferencia(s.SocioId, FormatosOperativos.EstiloReferencia.UuidMinusculas),
                    OpcionContrato.EtiquetaDe(Derechos, s.Derecho),
                    FechaVisible.Formatear(s.FechaLimite),
                    OpcionContrato.EtiquetaDe(Resultados, s.Resultado, "Pendiente"),
                    s.SolicitudDerechoId)));
                TotalSolicitudes = r.Solicitudes.Count;
                Pendientes = r.Solicitudes.Count(s => !Resultados.Any(o => o.Valor == (int)s.Resultado));
                var hoy = DateOnly.FromDateTime(Canal.Reloj.GetUtcNow().UtcDateTime);
                Vencidas = r.Solicitudes.Count(s =>
                    !Resultados.Any(o => o.Valor == (int)s.Resultado)
                    && DateOnly.TryParseExact(s.FechaLimite, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var limite)
                    && limite < hoy);
                TieneResumenSolicitudes = true;

                AvisarExito($"Se encontraron {r.Solicitudes.Count} solicitud(es) LOPDP.");
            },
            "No se pudieron listar las solicitudes de derechos del titular.",
            ct,
            TablaSolicitudes.Limpiar);
    }

    [RelayCommand]
    private async Task RegistrarSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (Derecho is not { } derecho
            || !FormatosOperativos.TryParseUuid(SocioId, out var socio)
            || !FormatosOperativos.TryParseUtcIso(RecibidaUtc, opcional: true, out var recibida))
        {
            AvisarError("Verifique código del socio, derecho solicitado y fecha y hora opcionales.");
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
                SeleccionarSolicitud(s.SolicitudDerechoId);
                CerrarFormularioFlotanteAlExito();
                AvisarExito($"Solicitud {FormatosOperativos.FormatearReferencia(s.SolicitudDerechoId, FormatosOperativos.EstiloReferencia.UuidMinusculas)} registrada. Fecha límite LOPDP: {FechaVisible.Formatear(s.FechaLimite)}.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarRespuesta()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (Resultado is not { } resultado
            || !FormatosOperativos.TryParseUuid(RespSolicitudDerechoId, out var solId)
            || string.IsNullOrWhiteSpace(Motivo)
            || !FormatosOperativos.TryParseUtcIso(RespondidaUtc, opcional: true, out var respondida))
        {
            AvisarError("Verifique código de solicitud, resultado, motivo y fecha y hora opcionales.");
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

        var version = VersionSesion;
        var seleccion = RespSolicitudDerechoId;
        var motivo = Motivo;
        var sustento = SustentoConservacion;
        var fecha = RespondidaUtc;
        PrepararConfirmacion(
            "Responder solicitud de derechos LOPDP",
            "Revise los datos antes de continuar.",
            $"Se registrará la respuesta definitiva ({resultado.Etiqueta}) para la solicitud {EtiquetaSolicitud(seleccion)}.",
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
                    CerrarFormularioFlotanteAlExito();
                    AvisarExito($"Respuesta registrada ({OpcionContrato.EtiquetaDe(Resultados, r.Solicitud.Resultado, "Pendiente")}).");
                },
                ct),
            () => EsSesionVigente(version) && PuedeEscribir && RespSolicitudDerechoId == seleccion
                && Resultado == resultado && Motivo == motivo && SustentoConservacion == sustento && RespondidaUtc == fecha);
    }

    [RelayCommand]
    private Task ExportarPortabilidadAsync()
    {
        ConfirmacionExportacion = string.Empty;
        if (!PuedeEscribir)
        {
            return Task.CompletedTask;
        }

        if (FormatoExportacion is not { } formato
            || !FormatosOperativos.TryParseUuid(ExpSolicitudDerechoId, out var solId))
        {
            AvisarError("Verifique identificador de solicitud de portabilidad y formato.");
            return Task.CompletedTask;
        }

        if (_derechosSolicitud.TryGetValue(ExpSolicitudDerechoId, out var derecho)
            && derecho != DerechoTitularContrato.DerechoTitularPortabilidad)
        {
            AvisarError("Seleccione una solicitud de portabilidad para exportar.");
            return Task.CompletedTask;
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

        var version = VersionSesion;
        var versionExportacion = _versionExportacion;
        var seleccion = ExpSolicitudDerechoId;
        PrepararConfirmacion(
            "Exportar datos de portabilidad", "Revise los datos antes de continuar.",
            $"Se exportará la solicitud {EtiquetaSolicitud(seleccion)} en formato {formato.Etiqueta}.",
            "Exportar",
            ct => EscribirAsync(
            "D13.ExportarDatosPortabilidad",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.ExportarDatosPortabilidadAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo exportar los datos de portabilidad."),
            r =>
            {
                if (ExpSolicitudDerechoId != seleccion || versionExportacion != _versionExportacion)
                {
                    return;
                }

                LimpiarBytesExportados();
                _nombreExportado = string.IsNullOrWhiteSpace(r.NombreArchivo) ? "portabilidad.dat" : r.NombreArchivo;
                _bytesExportados = r.Contenido.ToByteArray();
                OnPropertyChanged(nameof(TieneArchivoExportado));
                ResumenExportacion = $"Exportado {_nombreExportado} ({r.TipoContenido}) · SHA-256 {r.HuellaSha256} · Acceso {FormatosOperativos.FormatearReferencia(r.AccesoDatoId, FormatosOperativos.EstiloReferencia.UuidMinusculas)}.";
                ConfirmacionExportacion = "derechos-portabilidad";
                AvisarExito("Archivo de portabilidad generado y listo para guardar.");
            },
            ct),
            () => EsSesionVigente(version) && PuedeEscribir && ExpSolicitudDerechoId == seleccion
                && versionExportacion == _versionExportacion);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task GuardarExportacionAsync(CancellationToken ct)
    {
        ConfirmacionExportacion = string.Empty;
        if (_bytesExportados.Length > 0
            && await GuardarArchivoConResultadoAsync(_nombreExportado, _bytesExportados, ct))
        {
            ConfirmacionExportacion = "derechos-guardar";
            CerrarFormularioFlotanteAlExito();
        }
    }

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
            OnPropertyChanged(nameof(TieneArchivoExportado));
        }
    }

    protected override void LimpiarFormulario()
    {
        _versionBusqueda++;
        _versionFiltro++;
        _versionExportacion++;
        BuscarSocioCommand.Cancel();
        TipoIdentificacionSocioBusqueda = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
        IdentificacionSocioBusqueda = NombreSocioEncontrado = FiltroIdentificacionSocio = NombreFiltroSocio = string.Empty;
        MostrarCapturaSocio = false;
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

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;

    [ObservableProperty]
    public partial string TipoIdentificacionSocioBusqueda { get; set; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];

    /// <summary>Documento de identidad para buscar en el registro de personas.</summary>
    [ObservableProperty]
    public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;

    /// <summary>Nombre de la persona encontrada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocio))]
    public partial string NombreSocioEncontrado { get; private set; } = string.Empty;

    /// <summary>Persona vinculada al formulario.</summary>
    public string ResumenSocio => !string.IsNullOrWhiteSpace(NombreSocioEncontrado)
        ? NombreSocioEncontrado
        : string.IsNullOrWhiteSpace(SocioId)
            ? "Sin titular seleccionado. Ingrese el documento y presione Enter o buscar."
            : $"Socio seleccionado · {FormatosOperativos.FormatearReferencia(SocioId, FormatosOperativos.EstiloReferencia.UuidMinusculas)}";

    partial void OnIdentificacionSocioBusquedaChanged(string value)
    {
        _versionBusqueda++;
        BuscarSocioCommand.Cancel();
        MostrarCapturaSocio = false;
        NombreSocioEncontrado = SocioId = string.Empty;
    }

    partial void OnTipoIdentificacionSocioBusquedaChanged(string value)
    {
        _versionBusqueda++;
        BuscarSocioCommand.Cancel();
        MostrarCapturaSocio = false;
        NombreSocioEncontrado = SocioId = string.Empty;
    }

    private void InvalidarExportacion()
    {
        _versionExportacion++;
        CancelarConfirmacion();
        LimpiarBytesExportados();
        ResumenExportacion = string.Empty;
    }

    partial void OnFormatoExportacionChanged(OpcionContrato? value) => InvalidarExportacion();
    partial void OnTitularAcreditadoChanged(bool value) => InvalidarExportacion();
    partial void OnTratamientoAutomatizadoChanged(bool value) => InvalidarExportacion();
    partial void OnExisteExcepcionLegalChanged(bool value) => InvalidarExportacion();
    partial void OnDetalleExcepcionLegalChanged(string value) => InvalidarExportacion();
    partial void OnExpSolicitudDerechoIdChanged(string value) => InvalidarExportacion();

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var versionBusqueda = ++_versionBusqueda;
        var documento = IdentificacionSocioBusqueda.Trim();
        var codigoTipo = ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(TipoIdentificacionSocioBusqueda);
        var esValido = codigoTipo switch
        {
            "C" => documento.Length == 10 && documento.All(char.IsAsciiDigit),
            "R" => documento.Length == 13 && documento.All(char.IsAsciiDigit),
            _ => documento.Length >= 4,
        };
        if (!esValido)
        {
            AvisarError("Ingrese una identificación válida según el tipo seleccionado.");
            return;
        }

        SocioId = NombreSocioEncontrado = string.Empty;
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, codigoTipo, documento, Plazo(), ct);
        if (ct.IsCancellationRequested || versionBusqueda != _versionBusqueda || !EsSesionVigente(version))
        {
            return;
        }

        if (persona is null || !persona.EsSocio || string.IsNullOrWhiteSpace(persona.SocioId))
        {
            if (persona is not null)
            {
                NombreSocioEncontrado = $"{persona.NombreCompleto} · Persona registrada sin vínculo de socio.";
            }
            MostrarCapturaSocio = false;
            AvisarError(aviso ?? "La persona registrada no tiene vínculo de socio.");
            return;
        }

        MostrarCapturaSocio = false;
        SocioId = persona.SocioId;
        NombreSocioEncontrado = persona.NombreCompleto;
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenRespSolicitudDerecho => string.IsNullOrWhiteSpace(RespSolicitudDerechoId)
        ? "Seleccione una solicitud en la tabla."
        : $"Solicitud para responder: {EtiquetaSolicitud(RespSolicitudDerechoId)}.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenExpSolicitudDerecho => string.IsNullOrWhiteSpace(ExpSolicitudDerechoId)
        ? "Seleccione una solicitud en la tabla."
        : $"Solicitud para exportar: {EtiquetaSolicitud(ExpSolicitudDerechoId)}.";

    private string EtiquetaSolicitud(string id) =>
        _etiquetasSolicitud.GetValueOrDefault(id) ?? FormatosOperativos.FormatearReferencia(id, FormatosOperativos.EstiloReferencia.UuidMinusculas);


    /// <summary>Ofrece la referencia manual si la consulta no está disponible.</summary>
    [ObservableProperty]
    public partial bool MostrarCapturaSocio { get; private set; }

}
