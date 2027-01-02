using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción seleccionable de órgano institucional consultado.</summary>
public sealed record OpcionOrganoConsultado(string OrganoId, string Descripcion);

/// <summary>Fila de sesión consultada en el servidor.</summary>
public sealed record FilaSesionTabla(
    string SesionId,
    string Organo,
    string Clase,
    string Modalidad,
    string InicioUtc,
    string Asistencia,
    string Quorum)
{
    public string Referencia => SesionId.Length > 8 ? SesionId[..8] : SesionId;
}

public sealed partial class PantallaRegistroSesionViewModel
{
    private readonly List<FilaSesionTabla> _sesionesEnTabla = [];
    private string _filtroSesionesAplicado = string.Empty;
    private bool _soloConQuorumAplicado;
    private bool _sesionesConsultadas;

    /// <summary>Órganos disponibles obtenidos desde el servidor para seleccionar sin copiar UUID.</summary>
    public ObservableCollection<OpcionOrganoConsultado> OrganosDisponibles { get; } = [];

    /// <summary>Paginador de sesiones consultadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaSesionTabla> PaginadorSesiones { get; } = new(8);

    /// <summary>Órgano elegido de la lista consultada.</summary>
    [ObservableProperty]
    public partial OpcionOrganoConsultado? OrganoSeleccionado { get; set; }

    /// <summary>Texto de búsqueda para sesiones.</summary>
    [ObservableProperty]
    public partial string BusquedaSesiones { get; set; } = string.Empty;

    /// <summary>Restringe la consulta a sesiones con quórum.</summary>
    [ObservableProperty]
    public partial bool SoloConQuorum { get; set; }

    /// <summary>Sesión seleccionada en la tabla.</summary>
    [ObservableProperty]
    public partial FilaSesionTabla? SesionSeleccionada { get; set; }

    partial void OnOrganoSeleccionadoChanged(OpcionOrganoConsultado? value)
    {
        OrganoId = value?.OrganoId;
    }

    [RelayCommand]
    private Task CargarOrganosAsync(CancellationToken ct) =>
        EjecutarConsultaAsync(
            PuedeConsultarSesiones,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                    .ConsultarOrganosAsync(new ConsultarOrganosSolicitud(), deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                OrganoSeleccionado = null;
                OrganosDisponibles.Clear();
                foreach (var organo in respuesta.Organos)
                {
                    var prefijo = organo.OrganoId.Length > 8 ? organo.OrganoId[..8] : organo.OrganoId;
                    var etiqueta = $"{EtiquetasGobierno.TextoTipoOrgano(organo.Tipo)} · {EtiquetasGobierno.TextoModalidadAsamblea(organo.ModalidadAsamblea)} ({prefijo})";
                    OrganosDisponibles.Add(new OpcionOrganoConsultado(organo.OrganoId, etiqueta));
                }
            },
            () => OrganosDisponibles.Clear(),
            () => OrganosDisponibles.Count > 0,
            "No se pudieron cargar los órganos disponibles.",
            ct);

    [RelayCommand]
    private Task BuscarSesionesAsync(CancellationToken ct) =>
        ConsultarSesionesAsync(BusquedaSesiones.Trim(), SoloConQuorum, ct);

    [RelayCommand]
    private Task LimpiarSesionesAsync(CancellationToken ct)
    {
        if (!PuedeConsultarSesiones())
        {
            return Task.CompletedTask;
        }

        BusquedaSesiones = string.Empty;
        SoloConQuorum = false;
        return ConsultarSesionesAsync(string.Empty, soloConQuorum: false, ct);
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        await CargarOrganosAsync(ct);
        if (!EsSesionVigente(version) || ct.IsCancellationRequested)
        {
            return;
        }

        await BuscarSesionesAsync(ct);
    }

    protected override void AlLiberar() => CancelarConsultasSesiones();

    private bool PuedeConsultarSesiones() => UsuarioActualId is not null && PuedeEditar;

    private Task ConsultarSesionesAsync(
        string filtro,
        bool soloConQuorum,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarSesiones,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                    .ConsultarSesionesYResolucionesAsync(
                        new ConsultarSesionesYResolucionesSolicitud
                        {
                            FiltroTexto = filtro,
                            SoloConQuorum = soloConQuorum,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _sesionesConsultadas = true;
                _filtroSesionesAplicado = filtro;
                _soloConQuorumAplicado = soloConQuorum;
                SesionSeleccionada = null;
                _sesionesEnTabla.Clear();
                _sesionesEnTabla.AddRange(respuesta.Sesiones.Select(MapearSesion));
                PaginadorSesiones.RefrescarFuente(_sesionesEnTabla);
            },
            LimpiarTablaSesiones,
            () => _sesionesEnTabla.Count > 0,
            "No se pudieron consultar las sesiones registradas. Intente nuevamente.",
            ct,
            mensajeConfirmacionPrevio);

    private void ReiniciarConsultasSesiones()
    {
        CancelarConsultasSesiones();
        BusquedaSesiones = string.Empty;
        SoloConQuorum = false;
        _filtroSesionesAplicado = string.Empty;
        _soloConQuorumAplicado = false;
        OrganoSeleccionado = null;
        OrganosDisponibles.Clear();
        LimpiarTablaSesiones();
    }

    private void LimpiarTablaSesiones()
    {
        _sesionesConsultadas = false;
        SesionSeleccionada = null;
        _sesionesEnTabla.Clear();
        PaginadorSesiones.RefrescarFuente(_sesionesEnTabla);
    }

    private void CancelarConsultasSesiones() =>
        CancelarConsultaActiva(CargarOrganosCommand, BuscarSesionesCommand, LimpiarSesionesCommand);

    private static FilaSesionTabla MapearSesion(SesionConsultaResumen sesion) => new(
        sesion.SesionId,
        EtiquetasGobierno.TextoTipoOrgano(sesion.TipoOrgano),
        EtiquetasGobierno.TextoClaseSesion(sesion.Clase),
        EtiquetasGobierno.TextoModalidadSesion(sesion.Modalidad),
        sesion.InicioUtc,
        $"{sesion.Presentes}/{sesion.SociosHabilitados}",
        sesion.Quorum ? "Con quórum" : "Sin quórum");
}
