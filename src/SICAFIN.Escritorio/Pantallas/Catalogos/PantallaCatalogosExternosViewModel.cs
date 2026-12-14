using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta los catálogos publicados por los entes reguladores.</summary>
public sealed partial class PantallaCatalogosExternosViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Catálogos externos";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerCatalogosExternos];


    [ObservableProperty]
    public partial string CodigoEnte { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<CatalogoExternoDatosContrato> Catalogos { get; private set; } = [];

    /// <summary>Paginación local de los catálogos de la consulta vigente.</summary>
    public PaginadorLista<CatalogoExternoDatosContrato> PaginadorCatalogos { get; } = new();

    partial void OnCatalogosChanged(IReadOnlyList<CatalogoExternoDatosContrato> value) =>
        PaginadorCatalogos.RefrescarFuente(value);

    partial void OnCodigoEnteChanged(string value)
    {
        Catalogos = [];
        Mensaje = null;
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var codigoEnte = CodigoEnte?.Trim() ?? string.Empty;
        Catalogos = [];
        Mensaje = null;
        Ocupado = true;
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarCatalogosExternosAsync(new ListarCatalogosExternosSolicitud { EnteCodigo = codigoEnte, IncluirValores = false },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested)
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje)
                    ? "No se pudo consultar los catálogos externos."
                    : respuesta.Error.Mensaje, respuesta.Error?.Codigo);
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            Catalogos = respuesta.Catalogos.ToArray();
            if (Catalogos.Count == 0)
            {
                Mensaje = codigoEnte.Length == 0
                    ? "No encontramos catálogos externos registrados."
                    : "No encontramos catálogos para el ente indicado.";
            }
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar. Compruebe la conexión e intente nuevamente.");
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se muestran resultados de una consulta cancelada al salir.
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected override void AlCambiarUsuario() => CancelarOperacionesCatalogos();

    protected override void AlLiberar() => CancelarOperacionesCatalogos();

    protected override void LimpiarFormulario()
    {
        CodigoEnte = string.Empty;
        Catalogos = [];
        LimpiarReferencia();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;

    private void CancelarOperacionesCatalogos()
    {
        ConsultarCommand.Cancel();
        ConfirmarReferenciaCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
