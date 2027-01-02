using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una suplencia propia.</summary>
public sealed record FormularioRegistrarSuplencia(PantallaSuplenciaViewModel Pantalla);

/// <summary>Fila de suplencia mostrada en la tabla de control administrativo.</summary>
/// <param name="SuplenciaId">Identificador UUID de la suplencia.</param>
/// <param name="Periodo">Rango de fechas configurado para la suplencia.</param>
/// <param name="Motivo">Justificación registrada.</param>
/// <param name="Resolucion">Etiqueta de la resolución de respaldo o guion.</param>
/// <param name="Estado">Estado textual de la suplencia.</param>
public sealed record FilaSuplenciaTabla(
    string SuplenciaId,
    string Periodo,
    string Motivo,
    string Resolucion,
    string Estado);

/// <summary>Registro y cierre de la suplencia del oficial de cumplimiento.</summary>
public sealed partial class PantallaSuplenciaViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private const string RespaldoRolRepresentanteLegalId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
    private const string RespaldoRolOficialCumplimientoId = "3907235b-8e5f-5c1a-9303-cf24aa7c4dbd";

    private readonly List<FilaSuplenciaTabla> _suplenciasSesion = [];
    private string? _rolTitularId;
    private string? _rolSuplidoId;

    /// <inheritdoc />
    public string Titulo => "Suplencia de cumplimiento";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos => [];

    /// <summary>Paginador local para la tabla de suplencias registradas en la sesión.</summary>
    public PaginadorLista<FilaSuplenciaTabla> PaginadorSuplencias { get; } = new(8);

    /// <summary>Filtro aplicado sobre la consulta de suplencias.</summary>
    [ObservableProperty]
    public partial string BusquedaSuplencias { get; set; } = string.Empty;

    /// <summary>Restringe la consulta a suplencias vigentes.</summary>
    [ObservableProperty]
    public partial bool SoloVigentes { get; set; }

    /// <summary>Fila seleccionada actualmente en la tabla de suplencias.</summary>
    [ObservableProperty]
    public partial FilaSuplenciaTabla? SuplenciaSeleccionada { get; set; }

    /// <summary>El representante legal puede registrar su propia suplencia.</summary>
    [ObservableProperty]
    public partial bool PuedeRegistrar { get; private set; }

    /// <summary>El representante legal o administrador puede solicitar el cierre.</summary>
    [ObservableProperty]
    public partial bool PuedeCerrar { get; private set; }

    /// <summary>Indica si está abierto el formulario de cierre.</summary>
    [ObservableProperty]
    public partial bool MostrarCierre { get; private set; }

    /// <summary>Inicio solicitado para la suplencia.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? Desde { get; set; }

    /// <summary>Fin obligatorio de la suplencia.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? Hasta { get; set; }

    /// <summary>Motivo del registro.</summary>
    [ObservableProperty]
    public partial string Motivo { get; set; } = string.Empty;

    /// <summary>Resolución opcional de respaldo.</summary>
    [ObservableProperty]
    public partial string ResolucionId { get; set; } = string.Empty;

    /// <summary>Resoluciones institucionales disponibles como respaldo opcional de la suplencia.</summary>
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
    [
        new(string.Empty, "Sin resolución de respaldo"),
    ];

    /// <summary>Resolución seleccionada desde el catálogo.</summary>
    [ObservableProperty]
    public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null)
        {
            ResolucionId = value.ResolucionId;
        }
    }

    private async Task CargarResolucionesInicialesAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(
            Canal,
            Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)),
            ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución de respaldo"));
        foreach (var r in resoluciones)
        {
            ResolucionesDisponibles.Add(r);
        }

        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault(x => x.ResolucionId == ResolucionId)
            ?? ResolucionesDisponibles[0];
    }

    /// <summary>Identificador de la suplencia por cerrar.</summary>
    [NotifyPropertyChangedFor(nameof(ResumenSuplencia))]
    [ObservableProperty]
    public partial string SuplenciaId { get; set; } = string.Empty;

    /// <summary>Fecha efectiva de cierre.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaCierre { get; set; }

    /// <summary>Indica que el cierre corresponde a un retiro anticipado.</summary>
    [ObservableProperty]
    public partial bool Revocar { get; set; }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.SuplenciaRegistrar),
            sesion.TieneCapacidad(CatalogoPermisos.SuplenciaCerrar));
    }

    internal void EstablecerAutorizacion(bool puedeRegistrar, bool puedeCerrar)
    {
        PuedeRegistrar = puedeRegistrar;
        PuedeCerrar = puedeCerrar;
    }

    partial void OnSuplenciaSeleccionadaChanged(FilaSuplenciaTabla? value)
    {
        if (value is not null)
        {
            SuplenciaId = value.SuplenciaId;
        }
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        CancelarConsultaSuplencias();
        _filtroSuplenciasAplicado = string.Empty;
        _soloVigentesAplicado = false;
        _consultaSuplenciasActiva = false;
        BusquedaSuplencias = string.Empty;
        SoloVigentes = false;
        PuedeRegistrar = false;
        PuedeCerrar = false;
        MostrarCierre = false;
        SuplenciaSeleccionada = null;
        _rolTitularId = null;
        _rolSuplidoId = null;
        _suplenciasSesion.Clear();
        PaginadorSuplencias.RefrescarFuente(_suplenciasSesion);
    }

    [RelayCommand]
    private void AbrirModalRegistro()
    {
        if (!PuedeRegistrar || !PuedeEditar)
        {
            return;
        }

        Mensaje = string.Empty;
        AbrirModalFlotante(new FormularioRegistrarSuplencia(this));
    }

    [RelayCommand]
    private void AbrirCierreFila(FilaSuplenciaTabla? fila)
    {
        if (fila is not null)
        {
            SuplenciaSeleccionada = fila;
        }

        AbrirCierre();
    }

    [RelayCommand]
    private void AbrirCierre()
    {
        if (!PuedeCerrar || !PuedeEditar)
        {
            return;
        }

        Mensaje = string.Empty;
        MostrarCierre = true;
    }

    [RelayCommand]
    private void CancelarCierre()
    {
        if (Ocupado)
        {
            return;
        }

        MostrarCierre = false;
        FechaCierre = null;
        Revocar = false;
        SuplenciaId = SuplenciaSeleccionada?.SuplenciaId ?? string.Empty;
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeRegistrar || UsuarioActualId is not { } usuario)
        {
            PublicarAviso(TipoNotificacion.Error, "Inicie sesión como representante legal para registrar su suplencia.");
            return;
        }

        if (Desde is not { } desde || Hasta is not { } hasta || hasta.Date < desde.Date || string.IsNullOrWhiteSpace(Motivo))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el motivo y un período con fecha de fin igual o posterior al inicio.");
            return;
        }

        var resolucion = ResolucionId.Trim();
        if (resolucion.Length > 0)
        {
            if (!Guid.TryParseExact(resolucion, "D", out var id) || id == Guid.Empty)
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la resolución o deje el campo vacío.");
                return;
            }

            resolucion = id.ToString("D");
        }

        var version = VersionSesion;
        var referenciaResolucion = resolucion.Length == 0 ? "—"
            : ResolucionesDisponibles.FirstOrDefault(opcion => string.Equals(opcion.ResolucionId, resolucion, StringComparison.OrdinalIgnoreCase))?.Etiqueta
                ?? "Resolución sin número";
        var (rolTitularId, rolSuplidoId) = await ResolverRolesSuplenciaAsync(ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version) || UsuarioActualId != usuario || !PuedeRegistrar)
        {
            return;
        }

        var motivoRegistrado = Motivo.Trim();
        var solicitud = new RegistrarSuplenciaSolicitud
        {
            UsuarioSuplenteId = usuario.ToString("D"),
            RolTitularId = rolTitularId,
            RolSuplidoId = rolSuplidoId,
            ResolucionOrganoControlId = resolucion,
            Desde = FechaIso(desde),
            Hasta = FechaIso(hasta),
            Motivo = motivoRegistrado,
        };

        await EjecutarYReconsultarAsync(
            "D13.RegistrarSuplencia",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .RegistrarSuplenciaAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo registrar la suplencia." },
            respuesta =>
            {
                RegistrarSuplenciaEnTabla(
                    respuesta.SuplenciaRolId,
                    $"{respuesta.Desde} al {respuesta.Hasta}",
                    motivoRegistrado,
                    referenciaResolucion,
                    TextoEstado(respuesta.Estado));
                LimpiarFormulario();
                CerrarFormularioFlotanteAlExito();
                SuplenciaId = respuesta.SuplenciaRolId;
                PublicarAviso(TipoNotificacion.Exito, $"Suplencia registrada por {respuesta.DiasHabiles} días hábiles.");
                return respuesta.SuplenciaRolId;
            },
            ct,
            conservarAltaConfirmada: true);
    }

    private async Task<(string RolTitularId, string RolSuplidoId)> ResolverRolesSuplenciaAsync(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_rolTitularId) && !string.IsNullOrEmpty(_rolSuplidoId))
        {
            return (_rolTitularId, _rolSuplidoId);
        }

        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ConsultarRolesAsync(
                    new ConsultarRolesSolicitud(),
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(10)),
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (respuesta.Exito)
            {
                var titular = respuesta.Roles.FirstOrDefault(r => string.Equals(r.RolId, RespaldoRolRepresentanteLegalId, StringComparison.OrdinalIgnoreCase))?.RolId;
                var suplido = respuesta.Roles.FirstOrDefault(r => string.Equals(r.RolId, RespaldoRolOficialCumplimientoId, StringComparison.OrdinalIgnoreCase))?.RolId;
                if (!string.IsNullOrWhiteSpace(titular) && !string.IsNullOrWhiteSpace(suplido))
                {
                    _rolTitularId = titular;
                    _rolSuplidoId = suplido;
                    return (titular, suplido);
                }
            }
        }
        catch (Exception ex) when (ex is Grpc.Core.RpcException or OperationCanceledException or ObjectDisposedException)
        {
            // Respaldo con los identificadores canónicos semilla cuando la consulta de roles no está disponible.
        }

        return (RespaldoRolRepresentanteLegalId, RespaldoRolOficialCumplimientoId);
    }

    [RelayCommand]
    private Task CerrarAsync(CancellationToken ct)
    {
        if (!PuedeCerrar || UsuarioActualId is null)
        {
            PublicarAviso(TipoNotificacion.Error, "No tiene autorización para solicitar el cierre de suplencias.");
            return Task.CompletedTask;
        }

        if (!Guid.TryParseExact(SuplenciaId.Trim(), "D", out var suplenciaId) || suplenciaId == Guid.Empty
            || FechaCierre is not { } fecha)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la suplencia y seleccione la fecha de cierre.");
            return Task.CompletedTask;
        }

        var revocar = Revocar;
        var solicitud = new CerrarSuplenciaSolicitud
        {
            SuplenciaRolId = suplenciaId.ToString("D"),
            NuevoEstado = revocar ? EstadoSuplenciaRol.Revocada : EstadoSuplenciaRol.Finalizada,
            FechaCierre = FechaIso(fecha),
        };

        return EjecutarYReconsultarAsync(
            "D13.CerrarSuplencia",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CerrarSuplenciaAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo cerrar la suplencia." },
            respuesta =>
            {
                MostrarCierre = false;
                var estado = TextoEstado(respuesta.Estado);
                ActualizarEstadoSuplenciaEnTabla(respuesta.SuplenciaRolId, estado);
                SuplenciaId = string.Empty;
                FechaCierre = null;
                Revocar = false;
                if (respuesta.Estado is EstadoSuplenciaRol.Finalizada or EstadoSuplenciaRol.Revocada)
                {
                    PublicarAviso(TipoNotificacion.Exito, $"Suplencia {estado.ToLowerInvariant()}. Fecha de cierre: {FechaVisible.Formatear(respuesta.FechaCierre)}");
                }
                else
                {
                    PublicarAviso(TipoNotificacion.Advertencia, "El servidor confirmó la operación, pero no informó un estado de cierre.");
                }

                return respuesta.SuplenciaRolId;
            },
            ct);
    }

    private async Task EjecutarYReconsultarAsync<T>(
        string operacion,
        Func<Guid, CancellationToken, Task<T>> enviar,
        Func<T, Error?> obtenerError,
        Func<T, string?> alConfirmar,
        CancellationToken ct,
        bool conservarAltaConfirmada = false)
        where T : class
    {
        var generacion = GeneracionConsultaActual;
        string? suplenciaConfirmada = null;
        await EjecutarEscrituraAsync(
            operacion,
            enviar,
            obtenerError,
            respuesta => suplenciaConfirmada = alConfirmar(respuesta),
            ct);

        if (_consultaSuplenciasActiva && suplenciaConfirmada is not null
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarSuplenciasAsync(_filtroSuplenciasAplicado, _soloVigentesAplicado, ct, suplenciaConfirmada, conservarAltaConfirmada);
        }
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        Desde = Hasta = FechaCierre = null;
        Motivo = ResolucionId = SuplenciaId = string.Empty;
        Revocar = false;
    }

    private void RegistrarSuplenciaEnTabla(string id, string periodo, string motivo, string resolucion, string estado)
    {
        var fila = new FilaSuplenciaTabla(id, periodo, motivo, resolucion, estado);
        _suplenciasSesion.RemoveAll(s => string.Equals(s.SuplenciaId, id, StringComparison.OrdinalIgnoreCase));
        _suplenciasSesion.Insert(0, fila);
        PaginadorSuplencias.EstablecerFuente(_suplenciasSesion);
        SuplenciaSeleccionada = fila;
    }

    private void ActualizarEstadoSuplenciaEnTabla(string id, string nuevoEstado)
    {
        var indice = _suplenciasSesion.FindIndex(s => string.Equals(s.SuplenciaId, id, StringComparison.OrdinalIgnoreCase));
        if (indice >= 0)
        {
            _suplenciasSesion[indice] = _suplenciasSesion[indice] with { Estado = nuevoEstado };
            PaginadorSuplencias.EstablecerFuente(_suplenciasSesion);
        }
    }

    private static string TextoEstado(EstadoSuplenciaRol estado) => estado switch
    {
        EstadoSuplenciaRol.Vigente => "Vigente",
        EstadoSuplenciaRol.Finalizada => "Finalizada",
        EstadoSuplenciaRol.Revocada => "Revocada",
        _ => "No informado",
    };

    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenSuplencia => string.IsNullOrWhiteSpace(SuplenciaId)
        ? "Seleccione una suplencia en la tabla."
        : SuplenciaSeleccionada is { } fila && fila.SuplenciaId == SuplenciaId
            ? $"{fila.Periodo} · {fila.Motivo}"
            : "Suplencia seleccionada para cerrar.";

}
