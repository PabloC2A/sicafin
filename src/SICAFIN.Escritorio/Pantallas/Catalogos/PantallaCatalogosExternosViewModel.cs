using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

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
    [NotifyPropertyChangedFor(nameof(TieneErrorConsulta))]
    public partial string? ErrorConsulta { get; private set; }

    [ObservableProperty] public partial string MensajeCatalogosVacios { get; private set; } = MensajeSinConsulta;

    private const string MensajeSinConsulta = "Consulte los catálogos registrados o cambie el filtro por ente.";

    public bool TieneErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConteoEntes))]
    public partial IReadOnlyList<CatalogoExternoDatosContrato> Catalogos { get; private set; } = [];

    public int ConteoEntes => Catalogos.Select(c => c.EnteCodigo).Distinct(StringComparer.OrdinalIgnoreCase).Count();

    /// <summary>Paginación local de los catálogos de la consulta vigente.</summary>
    public PaginadorLista<CatalogoExternoDatosContrato> PaginadorCatalogos { get; } = new();

    partial void OnCatalogosChanged(IReadOnlyList<CatalogoExternoDatosContrato> value) =>
        PaginadorCatalogos.RefrescarFuente(value);

    partial void OnCodigoEnteChanged(string value)
    {
        ConsultarCommand.Cancel();
        Catalogos = [];
        ErrorConsulta = null;
        MensajeCatalogosVacios = MensajeSinConsulta;
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = VersionSesion;
        var codigoEnte = CodigoEnte?.Trim() ?? string.Empty;
        Catalogos = [];
        ErrorConsulta = null;
        MensajeCatalogosVacios = MensajeSinConsulta;
        Ocupado = true;
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarCatalogosExternosAsync(new ListarCatalogosExternosSolicitud { EnteCodigo = codigoEnte, IncluirValores = false },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version))
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                ErrorConsulta = string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje)
                    ? "No se pudo consultar los catálogos externos."
                    : respuesta.Error.Mensaje;
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            Catalogos = respuesta.Catalogos.ToArray();
            if (Catalogos.Count == 0)
            {
                MensajeCatalogosVacios = codigoEnte.Length == 0
                    ? "No encontramos catálogos externos registrados."
                    : "No encontramos catálogos para el ente indicado.";
            }
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && EsSesionVigente(version))
            {
                ErrorConsulta = "No se pudo consultar. Compruebe la conexión e intente nuevamente.";
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se muestran resultados de una consulta cancelada al salir.
        }
        finally
        {
            if (EsSesionVigente(version))
            {
                Ocupado = false;
            }
        }
    }

    protected override void AlCambiarUsuario() => CancelarOperacionesCatalogos();

    protected override void AlLiberar() => CancelarOperacionesCatalogos();

    protected override void LimpiarFormulario()
    {
        CodigoEnte = string.Empty;
        ErrorConsulta = null;
        MensajeCatalogosVacios = MensajeSinConsulta;
        Catalogos = [];
        LimpiarReferencia();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;

    private void CancelarOperacionesCatalogos()
    {
        Ocupado = false;
        ConsultarCommand.Cancel();
        ConsultarNormasReferenciaCommand.Cancel();
        ConsultarArticulosReferenciaCommand.Cancel();
        ConfirmarReferenciaCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
