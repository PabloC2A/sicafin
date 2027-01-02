using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción seleccionable de sesión consultada para adoptar resolución.</summary>
public sealed record OpcionSesionConsultada(string SesionId, string Descripcion);

/// <summary>Fila de resolución consultada en el servidor.</summary>
public sealed record FilaResolucionTabla(
    string ResolucionId,
    string Numero,
    string Organo,
    string Materia,
    string Votacion,
    string Acta);

public sealed partial class PantallaAdoptarResolucionViewModel
{
    private readonly List<FilaResolucionTabla> _resolucionesEnTabla = [];
    private string _filtroResolucionesAplicado = string.Empty;
    private bool _resolucionesConsultadas;
    private bool _recargandoSesiones;

    /// <summary>Sesiones consultadas disponibles para seleccionar sin digitar UUID.</summary>
    public ObservableCollection<OpcionSesionConsultada> SesionesDisponibles { get; } = [];

    /// <summary>Paginador de resoluciones adoptadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaResolucionTabla> PaginadorResoluciones { get; } = new(8);

    /// <summary>Sesión seleccionada en el selector.</summary>
    [ObservableProperty]
    public partial OpcionSesionConsultada? SesionSeleccionada { get; set; }

    /// <summary>Texto de búsqueda por número o texto de resolución.</summary>
    [ObservableProperty]
    public partial string BusquedaResoluciones { get; set; } = string.Empty;

    /// <summary>Resolución seleccionada en la tabla.</summary>
    [ObservableProperty]
    public partial FilaResolucionTabla? ResolucionSeleccionada { get; set; }

    partial void OnSesionSeleccionadaChanged(OpcionSesionConsultada? value)
    {
        if (!_recargandoSesiones)
        {
            SesionId = value?.SesionId;
        }
    }

    [RelayCommand]
    private Task BuscarResolucionesAsync(CancellationToken ct) =>
        ConsultarResolucionesAsync(BusquedaResoluciones.Trim(), ct);

    [RelayCommand]
    private Task LimpiarResolucionesAsync(CancellationToken ct)
    {
        if (!PuedeConsultarResoluciones())
        {
            return Task.CompletedTask;
        }

        BusquedaResoluciones = string.Empty;
        return ConsultarResolucionesAsync(string.Empty, ct);
    }

    private bool PuedeConsultarResoluciones() => UsuarioActualId is not null && PuedeEditar;

    private Task ConsultarResolucionesAsync(string filtro, CancellationToken ct, string? mensajeConfirmacionPrevio = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarResoluciones,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                    .ConsultarSesionesYResolucionesAsync(
                        new ConsultarSesionesYResolucionesSolicitud { FiltroTexto = filtro },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _resolucionesConsultadas = true;
                _filtroResolucionesAplicado = filtro;
                var sesionId = SesionId;
                var seleccionAnterior = SesionSeleccionada;
                _recargandoSesiones = true;
                try
                {
                    SesionSeleccionada = null;
                    SesionesDisponibles.Clear();
                    foreach (var sesion in respuesta.Sesiones)
                    {
                        var quorum = sesion.Quorum ? "Con quórum" : "Sin quórum";
                        var etiqueta = $"{EtiquetasGobierno.TextoTipoOrgano(sesion.TipoOrgano)} · {sesion.InicioUtc} · {quorum}";
                        SesionesDisponibles.Add(new OpcionSesionConsultada(sesion.SesionId, etiqueta));
                    }
                    var coincidencia = SesionesDisponibles.FirstOrDefault(s => s.SesionId == sesionId);
                    if (coincidencia is null && filtro.Length > 0 && seleccionAnterior?.SesionId == sesionId && seleccionAnterior is not null)
                    {
                        // El filtro oculta resultados, pero no cambia la sesión que se está editando.
                        SesionesDisponibles.Insert(0, seleccionAnterior);
                        coincidencia = seleccionAnterior;
                    }

                    SesionSeleccionada = coincidencia;
                }
                finally
                {
                    _recargandoSesiones = false;
                }
                SesionId = SesionSeleccionada?.SesionId ?? (filtro.Length > 0 ? sesionId : null);

                ResolucionSeleccionada = null;
                _resolucionesEnTabla.Clear();
                _resolucionesEnTabla.AddRange(respuesta.Resoluciones.Select(MapearResolucion));
                PaginadorResoluciones.RefrescarFuente(_resolucionesEnTabla);
            },
            LimpiarTablaResoluciones,
            () => _resolucionesEnTabla.Count > 0,
            "No se pudieron consultar las sesiones y resoluciones. Intente nuevamente.",
            ct,
            mensajeConfirmacionPrevio);

    private void ReiniciarConsultasResoluciones()
    {
        CancelarConsultaResoluciones();
        BusquedaResoluciones = string.Empty;
        _filtroResolucionesAplicado = string.Empty;
        LimpiarTablaResoluciones();
    }

    private void LimpiarTablaResoluciones()
    {
        _resolucionesConsultadas = false;
        SesionSeleccionada = null;
        SesionId = null;
        SesionesDisponibles.Clear();
        ResolucionSeleccionada = null;
        _resolucionesEnTabla.Clear();
        PaginadorResoluciones.RefrescarFuente(_resolucionesEnTabla);
    }

    private void CancelarConsultaResoluciones() =>
        CancelarConsultaActiva(BuscarResolucionesCommand, LimpiarResolucionesCommand);

    private static FilaResolucionTabla MapearResolucion(ResolucionConsultaResumen resolucion) => new(
        resolucion.ResolucionId,
        resolucion.Numero,
        EtiquetasGobierno.TextoTipoOrgano(resolucion.TipoOrgano),
        EtiquetasGobierno.TextoMateriaResolucion(resolucion.Materia),
        $"{resolucion.VotosFavor}F / {resolucion.VotosContra}C / {resolucion.Abstenciones}A",
        string.IsNullOrWhiteSpace(resolucion.NombreArchivo) ? "—" : resolucion.NombreArchivo);
}
