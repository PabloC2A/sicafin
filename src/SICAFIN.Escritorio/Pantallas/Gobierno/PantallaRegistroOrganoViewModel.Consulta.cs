using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de órgano institucional consultado en el servidor.</summary>
public sealed record FilaOrganoTabla(string OrganoId, string Tipo, string Modalidad, string Integracion)
{
    public string Referencia => OrganoId.Length > 8 ? OrganoId[..8] : OrganoId;
}

public sealed partial class PantallaRegistroOrganoViewModel
{
    private readonly List<FilaOrganoTabla> _organosEnTabla = [];
    private string _filtroOrganosAplicado = string.Empty;
    private bool _organosConsultados;

    /// <summary>Paginador de órganos consultados (8 filas por hoja).</summary>
    public PaginadorLista<FilaOrganoTabla> PaginadorOrganos { get; } = new(8);

    /// <summary>Filtro textual por tipo o modalidad de órgano.</summary>
    [ObservableProperty]
    public partial string BusquedaOrganos { get; set; } = string.Empty;

    /// <summary>Órgano seleccionado actualmente en la tabla.</summary>
    [ObservableProperty]
    public partial FilaOrganoTabla? OrganoSeleccionado { get; set; }

    [RelayCommand]
    private Task BuscarOrganosAsync(CancellationToken ct) =>
        ConsultarOrganosAsync(BusquedaOrganos.Trim(), ct);

    [RelayCommand]
    private Task LimpiarOrganosAsync(CancellationToken ct)
    {
        if (!PuedeConsultarOrganos())
        {
            return Task.CompletedTask;
        }

        BusquedaOrganos = string.Empty;
        return ConsultarOrganosAsync(string.Empty, ct);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        BuscarOrganosCommand.CanExecute(null) ? BuscarOrganosCommand.ExecuteAsync(null) : Task.CompletedTask;

    protected override void AlLiberar() => CancelarConsultaOrganos();

    private bool PuedeConsultarOrganos() => UsuarioActualId is not null && PuedeEditar;

    private Task ConsultarOrganosAsync(string filtro, CancellationToken ct, string? mensajeConfirmacionPrevio = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarOrganos,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                    .ConsultarOrganosAsync(new ConsultarOrganosSolicitud { FiltroTexto = EtiquetasGobierno.CodigoBusquedaOrgano(filtro) },
                        deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _organosConsultados = true;
                _filtroOrganosAplicado = filtro;
                OrganoSeleccionado = null;
                _organosEnTabla.Clear();
                _organosEnTabla.AddRange(respuesta.Organos.Select(MapearOrgano));
                PaginadorOrganos.RefrescarFuente(_organosEnTabla);
            },
            LimpiarTablaOrganos,
            () => _organosEnTabla.Count > 0,
            "No se pudieron consultar los órganos institucionales. Intente nuevamente.",
            ct,
            mensajeConfirmacionPrevio);

    private void ReiniciarConsultasOrganos()
    {
        CancelarConsultaOrganos();
        BusquedaOrganos = string.Empty;
        _filtroOrganosAplicado = string.Empty;
        LimpiarTablaOrganos();
    }

    private void LimpiarTablaOrganos()
    {
        _organosConsultados = false;
        OrganoSeleccionado = null;
        _organosEnTabla.Clear();
        PaginadorOrganos.RefrescarFuente(_organosEnTabla);
    }

    private void CancelarConsultaOrganos() =>
        CancelarConsultaActiva(BuscarOrganosCommand, LimpiarOrganosCommand);

    private static FilaOrganoTabla MapearOrgano(OrganoRegistradoContrato organo) => new(
        organo.OrganoId,
        EtiquetasGobierno.TextoTipoOrgano(organo.Tipo),
        EtiquetasGobierno.TextoModalidadAsamblea(organo.ModalidadAsamblea),
        organo.EsUnipersonal ? "Unipersonal" : "Colegiado");
}
