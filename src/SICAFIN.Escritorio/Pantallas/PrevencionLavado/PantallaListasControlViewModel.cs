using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una lista de control.</summary>
public sealed record FormularioListaControl(PantallaListasControlViewModel Pantalla);

/// <summary>Fila de lista de control consultada desde el servidor.</summary>
public sealed record FilaListaControlTabla(string ListaId, string Fuente, string FechaVersion);

/// <summary>Registra y consulta fuentes y versiones de listas de control.</summary>
public sealed partial class PantallaListasControlViewModel(CanalServicio canal) : PantallaCatalogoPrevencionViewModel(canal), IPantalla
{
    private readonly List<FilaListaControlTabla> _listasEnTabla = [];

    public string Titulo => "Listas de control";
    public string Modulo => "Prevención de lavado";
    protected override EntidadComando EntidadComprobante => EntidadComando.ListaControl;
    protected override string Entidad => "el registro de la lista";
    protected override string DetalleComprobanteInvalido => "El servicio no devolvió un comprobante válido de la lista.";
    protected override string MensajeConfirmado(Guid id) => "Versión de la lista de control registrada correctamente.";

    /// <summary>Paginador de listas de control consultadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaListaControlTabla> PaginadorListas { get; } = new(8);

    [ObservableProperty] public partial string? Fuente { get; set; }
    [ObservableProperty] public partial DateTimeOffset? Version { get; set; }

    [RelayCommand]
    private void VerDetalleLista(FilaListaControlTabla? fila)
    {
        if (fila is null)
        {
            return;
        }

        AbrirModalFlotante(new DetalleRegistroModal(
            "Detalle de la lista de control",
            [
                new CampoDetalleRegistro("Fuente", fila.Fuente),
                new CampoDetalleRegistro("Fecha de versión", FechaVisible.Formatear(fila.FechaVersion)),
            ],
            CerrarFormularioFlotante));
    }

    [RelayCommand]
    private void AbrirModalRegistro()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioListaControl(this));
        }
    }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Fuente?.Trim() is not { Length: > 0 and <= 200 } fuente || Version is not { } fecha
            || fecha.Date == DateTime.MinValue)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fuente y la fecha de versión de la lista.");
            return Task.CompletedTask;
        }

        return RegistrarElementoAsync(new MantenerElementoDeLavadoSolicitud
        {
            ListaControl = new DatosListaControl { Fuente = fuente, FechaVersion = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
        }, ct);
    }

    protected override Task EjecutarBusquedaElementosAsync(string filtro, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        ConsultarElementosPrevencionAsync(
            filtro,
            DimensionFactorRiesgoContrato.DimensionFactorRiesgoNoEspecificada,
            respuesta =>
            {
                _listasEnTabla.Clear();
                _listasEnTabla.AddRange(respuesta.ListasControl.Select(static l =>
                    new FilaListaControlTabla(l.ListaId, l.Fuente, l.FechaVersion)));
                PaginadorListas.RefrescarFuente(_listasEnTabla);
            },
            () => _listasEnTabla.Count > 0,
            "No se pudieron consultar las listas de control.",
            mensajeConfirmacionPrevio,
            ct);

    protected override void LimpiarElementosConsultados()
    {
        _listasEnTabla.Clear();
        PaginadorListas.RefrescarFuente(_listasEnTabla);
    }

    protected override void LimpiarFormulario()
    {
        Fuente = null;
        Version = null;
    }

    protected override void AlCambiarUsuario()
    {
        CancelarRegistro();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarRegistro();
        base.AlLiberar();
    }

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
