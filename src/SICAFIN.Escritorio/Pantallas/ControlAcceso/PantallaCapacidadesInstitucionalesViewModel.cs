using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para configurar una capacidad institucional.</summary>
public sealed record FormularioCapacidadInstitucional(PantallaCapacidadesInstitucionalesViewModel Pantalla);

/// <summary>Valor exacto del contrato y etiqueta visible para una opción de capacidad.</summary>
public sealed record OpcionCapacidadInstitucional(string Codigo, string Etiqueta);

/// <summary>Fila de capacidad institucional con etiquetas listas para presentación.</summary>
public sealed record FilaCapacidadInstitucionalTabla(
    string Codigo,
    string Nombre,
    string Categoria,
    string Estado,
    string Modalidad);

/// <summary>Administración de capacidades institucionales habilitadas para la caja de ahorro o comunal.</summary>
public sealed partial class PantallaCapacidadesInstitucionalesViewModel : PantallaOperativaViewModel, IPantalla
{
    private readonly Dictionary<string, CapacidadInstitucionalContrato> _porCodigo = new(StringComparer.Ordinal);

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is null ? Task.CompletedTask : CargarCapacidadesAsync(ct);

    public PantallaCapacidadesInstitucionalesViewModel(CanalServicio canal) : base(canal)
    {
    }

    [RelayCommand]
    private void ConfigurarCapacidad(FilaCapacidadInstitucionalTabla? fila)
    {
        if (fila is null || !PuedeEscribir)
        {
            return;
        }

        if (_porCodigo.TryGetValue(fila.Codigo, out var cap))
        {
            CodigoSeleccionado = cap.Codigo;
            NombreSeleccionado = cap.Nombre;
            CategoriaSeleccionada = cap.Categoria;
            PuedeDeshabilitarSeleccionada = cap.PuedeDeshabilitarse;
            PermiteExternaSeleccionada = cap.PermiteModalidadExterna;
            EstadoSeleccionado = string.IsNullOrWhiteSpace(cap.Estado) ? "ACTIVA" : cap.Estado;
            ModalidadSeleccionada = string.IsNullOrWhiteSpace(cap.Modalidad) ? "INTERNA" : cap.Modalidad;
            VigenteDesdeTexto = string.IsNullOrWhiteSpace(cap.VigenteDesde)
                ? DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : cap.VigenteDesde;
            VigenteHastaTexto = cap.VigenteHasta;
            MotivoCambioTexto = cap.MotivoCambio;
        }
        else
        {
            CodigoSeleccionado = fila.Codigo;
            NombreSeleccionado = fila.Nombre;
            CategoriaSeleccionada = fila.Categoria;
            EstadoSeleccionado = "ACTIVA";
            ModalidadSeleccionada = "INTERNA";
            VigenteDesdeTexto = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            VigenteHastaTexto = string.Empty;
            MotivoCambioTexto = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(CodigoSeleccionado) || string.IsNullOrWhiteSpace(NombreSeleccionado) ||
            string.IsNullOrWhiteSpace(CategoriaSeleccionada))
        {
            return;
        }

        AbrirModalFlotante(new FormularioCapacidadInstitucional(this));
    }

    public string Titulo => "Capacidades institucionales";
    public string Modulo => "Administración";
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConfigurarCapacidadesInstitucionales];

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<OpcionCapacidadInstitucional> EstadosDisponibles { get; } =
        [new("ACTIVA", "Activa"), new("SOLO_CONSULTA", "Solo consulta"), new("DESHABILITADA", "Deshabilitada")];
    public IReadOnlyList<OpcionCapacidadInstitucional> ModalidadesDisponibles { get; } =
        [new("INTERNA", "Interna"), new("EXTERNA", "Externa")];

    public PaginadorLista<FilaCapacidadInstitucionalTabla> PaginadorCapacidades { get; } = new(8);

    [ObservableProperty] public partial string CodigoSeleccionado { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreSeleccionado { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CategoriaVisible))]
    public partial string CategoriaSeleccionada { get; set; } = string.Empty;

    /// <summary>Descripción de categoría sin exponer el código de contrato.</summary>
    public string CategoriaVisible => EtiquetaVisible(CategoriaSeleccionada);
    [ObservableProperty] public partial bool PuedeDeshabilitarSeleccionada { get; set; }
    [ObservableProperty] public partial bool PermiteExternaSeleccionada { get; set; }
    [ObservableProperty] public partial string EstadoSeleccionado { get; set; } = "ACTIVA";
    [ObservableProperty] public partial string ModalidadSeleccionada { get; set; } = "INTERNA";
    [ObservableProperty] public partial string VigenteDesdeTexto { get; set; } = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string VigenteHastaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoCambioTexto { get; set; } = string.Empty;

    [RelayCommand]
    private Task CargarCapacidadesAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarCapacidadesInstitucionalesAsync(
                new ListarCapacidadesInstitucionalesSolicitud(),
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _porCodigo.Clear();
                foreach (var cap in r.Capacidades)
                {
                    _porCodigo[cap.Codigo] = cap;
                }

                var filas = r.Capacidades.Select(c => new FilaCapacidadInstitucionalTabla(
                    c.Codigo,
                    c.Nombre,
                    EtiquetaVisible(c.Categoria),
                    EtiquetaVisible(c.Estado),
                    EtiquetaVisible(c.Modalidad))).ToArray();
                PaginadorCapacidades.RefrescarFuente(filas);
                AvisarExito($"Se cargaron {r.Capacidades.Count} capacidades institucionales.");
            },
            "No se pudo consultar la matriz de capacidades institucionales.",
            ct);

    [RelayCommand]
    private Task GuardarCapacidadAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoSeleccionado))
        {
            AvisarError("Seleccione una capacidad de la tabla antes de guardar cambios.");
            return Task.CompletedTask;
        }

        if (!DateOnly.TryParseExact(VigenteDesdeTexto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de inicio de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        if (!string.IsNullOrWhiteSpace(VigenteHastaTexto)
            && !DateOnly.TryParseExact(VigenteHastaTexto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de fin de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "institucion.configurar_capacidades",
            (cmdId, token) => Cliente.ActualizarCapacidadInstitucionalAsync(
                new ActualizarCapacidadInstitucionalSolicitud
                {
                    ComandoId = cmdId,
                    CodigoCapacidad = CodigoSeleccionado.Trim(),
                    NuevoEstado = EstadoSeleccionado,
                    NuevaModalidad = ModalidadSeleccionada,
                    VigenteDesde = VigenteDesdeTexto.Trim(),
                    VigenteHasta = VigenteHastaTexto.Trim(),
                    MotivoCambio = MotivoCambioTexto.Trim(),
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Capacidad is not null)
                {
                    _porCodigo[r.Capacidad.Codigo] = r.Capacidad;
                }

                AvisarExito($"Capacidad {CodigoSeleccionado} actualizada a {EtiquetaVisible(EstadoSeleccionado)} ({EtiquetaVisible(ModalidadSeleccionada)}).");
                CerrarFormularioFlotanteAlExito();
                _ = CargarCapacidadesAsync(CancellationToken.None);
            },
            ct);
    }

    private static string EtiquetaVisible(string codigo)
    {
        var etiqueta = FormatosOperativos.HumanizarCodigo(codigo);
        return etiqueta.Length == 0 ? "—" : etiqueta;
    }
}
