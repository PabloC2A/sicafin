using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
        CancelarConsultaActiva(ConsultarCommand);
        ErrorConsulta = null;
    }

    [RelayCommand]
    private Task LimpiarFiltroAsync()
    {
        CodigoEnte = string.Empty;
        return ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var codigoEnte = CodigoEnte?.Trim() ?? string.Empty;
        Catalogos = [];
        ErrorConsulta = null;
        MensajeCatalogosVacios = MensajeSinConsulta;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ListarCatalogosExternosAsync(new ListarCatalogosExternosSolicitud { EnteCodigo = codigoEnte, IncluirValores = false },
                        deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync;
            },
            respuesta => respuesta.Exito,
            respuesta => respuesta.Error,
            respuesta =>
            {
                Catalogos = respuesta.Catalogos.ToArray();
                if (Catalogos.Count == 0)
                {
                    MensajeCatalogosVacios = codigoEnte.Length == 0
                        ? "No encontramos catálogos externos registrados."
                        : "No encontramos catálogos para el ente indicado.";
                }
            },
            () => Catalogos = [],
            () => false,
            "No se pudo consultar. Compruebe la conexión e intente nuevamente.",
            ct,
            mostrarErrorEnVista: detalle => ErrorConsulta = detalle);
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
        CancelarConsultaActiva(ConsultarCommand);
        ConsultarNormasReferenciaCommand.Cancel();
        ConsultarArticulosReferenciaCommand.Cancel();
        ConfirmarReferenciaCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
