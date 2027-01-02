using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para mantener la división territorial INEC o tipos de relación.</summary>
public sealed record FormularioDivisionTerritorial(PantallaDivisionTerritorialViewModel Pantalla);

/// <summary>Opción legible para selectores de provincia y cantón.</summary>
public sealed record OpcionTerritorioCatalogo(string Id, string Etiqueta)
{
    public override string ToString() => Etiqueta;
}

/// <summary>Mantenimiento de división territorial INEC y tipos de relación entre personas.</summary>
public sealed partial class PantallaDivisionTerritorialViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaDivisionTerritorialViewModel(CanalServicio canal) : base(canal)
    {
        ProvinciasFiltroDisponibles.Add(new OpcionTerritorioCatalogo(string.Empty, "Todas las provincias"));
        CantonesFiltroDisponibles.Add(new OpcionTerritorioCatalogo(string.Empty, "Todos los cantones"));
        ProvinciaFiltroSeleccionada = ProvinciasFiltroDisponibles[0];
        CantonFiltroSeleccionado = CantonesFiltroDisponibles[0];

    }

    public ObservableCollection<OpcionTerritorioCatalogo> ProvinciasFiltroDisponibles { get; } = [];
    public ObservableCollection<OpcionTerritorioCatalogo> CantonesFiltroDisponibles { get; } = [];
    public ObservableCollection<OpcionTerritorioCatalogo> ProvinciasDisponibles { get; } = [];
    public ObservableCollection<OpcionTerritorioCatalogo> CantonesDisponibles { get; } = [];

    [ObservableProperty] public partial OpcionTerritorioCatalogo? ProvinciaFiltroSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionTerritorioCatalogo? CantonFiltroSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionTerritorioCatalogo? ProvinciaPadreSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionTerritorioCatalogo? CantonPadreSeleccionado { get; set; }

    partial void OnProvinciaFiltroSeleccionadaChanged(OpcionTerritorioCatalogo? value)
    {
        if (value is not null)
        {
            FiltroProvinciaId = value.Id;
        }
    }

    partial void OnCantonFiltroSeleccionadoChanged(OpcionTerritorioCatalogo? value)
    {
        if (value is not null)
        {
            FiltroCantonId = value.Id;
        }
    }

    partial void OnProvinciaPadreSeleccionadaChanged(OpcionTerritorioCatalogo? value)
    {
        var provinciaId = value?.Id ?? string.Empty;
        if (value is null || string.Equals(CantonProvinciaId, provinciaId, StringComparison.Ordinal))
        {
            return;
        }

        CantonProvinciaId = provinciaId;
        // El cantón anterior ya no corresponde a la provincia elegida.
        CantonPadreSeleccionado = null;
        ParroquiaCantonId = string.Empty;
    }

    partial void OnCantonPadreSeleccionadoChanged(OpcionTerritorioCatalogo? value)
    {
        if (value is { Id.Length: > 0 })
        {
            ParroquiaCantonId = value.Id;
        }
    }

    private void SincronizarSelectoresTerritorio()
    {
        if (ProvinciasFiltroDisponibles.Count > 0)
        {
            ProvinciaFiltroSeleccionada = ProvinciasFiltroDisponibles.FirstOrDefault(p => p.Id == FiltroProvinciaId);
        }

        if (CantonesFiltroDisponibles.Count > 0)
        {
            CantonFiltroSeleccionado = CantonesFiltroDisponibles.FirstOrDefault(c => c.Id == FiltroCantonId);
        }

        if (ProvinciasDisponibles.Count > 0)
        {
            ProvinciaPadreSeleccionada = ProvinciasDisponibles.FirstOrDefault(p => p.Id == CantonProvinciaId)
                ?? ProvinciasDisponibles[0];
        }

        if (CantonesDisponibles.Count > 0)
        {
            CantonPadreSeleccionado = CantonesDisponibles.FirstOrDefault(c => c.Id == ParroquiaCantonId)
                ?? CantonesDisponibles[0];
        }
    }

    /// <inheritdoc />
    public string Titulo => "División territorial y relaciones";

    /// <inheritdoc />
    public string Modulo => "Organización";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerDivisionTerritorialYTiposDeRelacion];


    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<OpcionTerritorioCatalogo> TiposElemento { get; } =
    [
        new("PROVINCIA", "Provincia"),
        new("CANTON", "Cantón"),
        new("PARROQUIA", "Parroquia"),
        new("TIPO_RELACION", "Tipo de relación"),
    ];

    public OpcionTerritorioCatalogo? TipoElementoSeleccionado
    {
        get => TiposElemento.FirstOrDefault(opcion => opcion.Id == TipoElemento);
        set
        {
            if (value is not null)
            {
                TipoElemento = value.Id;
            }
        }
    }

    public IReadOnlyList<OpcionContrato> TiposParroquia { get; } =
    [
        OpcionContrato.De(TipoParroquiaContrato.TipoParroquiaUrbana, "Urbana"),
        OpcionContrato.De(TipoParroquiaContrato.TipoParroquiaRural, "Rural"),
    ];

    public TablaTextoViewModel TablaProvincias { get; } = new("CÓDIGO", "PROVINCIA", string.Empty, string.Empty, string.Empty);
    public TablaTextoViewModel TablaCantones { get; } = new("CÓDIGO", "PROVINCIA", "CANTÓN", string.Empty, string.Empty);
    public TablaTextoViewModel TablaParroquias { get; } = new("CÓDIGO", "CANTÓN", "PARROQUIA", "TIPO", string.Empty);
    public TablaTextoViewModel TablaTiposRelacion { get; } = new("RELACIÓN", "GRADO MÁXIMO", string.Empty, string.Empty, string.Empty);

    [ObservableProperty] public partial string? ErrorConsultaTerritorial { get; private set; }

    // Filtros
    [ObservableProperty] public partial string FiltroProvinciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroCantonId { get; set; } = string.Empty;

    partial void OnFiltroProvinciaIdChanged(string value)
    {
        InvalidarConsultaTerritorial();
        if (value.Length > 0 && !FiltroCantonId.StartsWith(value, StringComparison.Ordinal))
        {
            FiltroCantonId = string.Empty;
            CantonFiltroSeleccionado = CantonesFiltroDisponibles.FirstOrDefault(opcion => opcion.Id.Length == 0);
        }
    }

    partial void OnFiltroCantonIdChanged(string value) => InvalidarConsultaTerritorial();

    private void InvalidarConsultaTerritorial()
    {
        ErrorConsultaTerritorial = null;
        CancelarConsultaActiva(ListarCatalogosCommand);
        TablaProvincias.Limpiar();
        TablaCantones.Limpiar();
        TablaParroquias.Limpiar();
        TablaTiposRelacion.Limpiar();
    }

    // Elemento a mantener
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsProvincia), nameof(EsCanton), nameof(EsParroquia), nameof(EsTipoRelacion), nameof(TipoElementoSeleccionado), nameof(TituloFormulario))]
    public partial string TipoElemento { get; set; } = "PROVINCIA";

    [ObservableProperty] public partial string ProvinciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProvinciaNombre { get; set; } = string.Empty;

    [ObservableProperty] public partial string CantonId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CantonProvinciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CantonNombre { get; set; } = string.Empty;

    [ObservableProperty] public partial string ParroquiaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ParroquiaCantonId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ParroquiaNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? TipoParroquia { get; set; }

    [ObservableProperty] public partial string TipoRelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoRelacionCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string GradoMaximoTexto { get; set; } = "2";

    public bool EsProvincia => TipoElemento == "PROVINCIA";
    public bool EsCanton => TipoElemento == "CANTON";
    public bool EsParroquia => TipoElemento == "PARROQUIA";
    public bool EsTipoRelacion => TipoElemento == "TIPO_RELACION";

    /// <summary>Indica si el formulario corresponde a una fila existente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloFormulario))]
    public partial bool EsEdicion { get; private set; }

    /// <summary>Título del formulario según el registro y la operación.</summary>
    public string TituloFormulario => (TipoElemento, EsEdicion) switch
    {
        ("PROVINCIA", true) => "Editar provincia",
        ("PROVINCIA", false) => "Nueva provincia",
        ("CANTON", true) => "Editar cantón",
        ("CANTON", false) => "Nuevo cantón",
        ("PARROQUIA", true) => "Editar parroquia",
        ("PARROQUIA", false) => "Nueva parroquia",
        (_, true) => "Editar tipo de relación",
        _ => "Nuevo tipo de relación",
    };

    [RelayCommand]
    private void AbrirFormularioElemento()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioDivisionTerritorial(this), 680);
        }
    }

    [RelayCommand]
    private void NuevoElemento()
    {
        if (PuedeEscribir)
        {
            PrepararEdicion(TipoElemento);
            AbrirFormularioElemento();
        }
    }

    [RelayCommand]
    private void EditarProvincia(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila?.Id is not { Length: > 0 } id || !TablaProvincias.Paginador.Elementos.Contains(fila))
        {
            return;
        }

        PrepararEdicion("PROVINCIA", esEdicion: true);
        ProvinciaId = id;
        ProvinciaNombre = fila.C2;
        AbrirFormularioElemento();
    }

    [RelayCommand]
    private void EditarCanton(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila?.Id is not { Length: > 0 } id || !TablaCantones.Paginador.Elementos.Contains(fila))
        {
            return;
        }

        var provincia = ProvinciasDisponibles.FirstOrDefault(opcion => opcion.Id == fila.C2);
        if (provincia is null)
        {
            AvisarError("La provincia del cantón no está disponible. Actualice el catálogo antes de editar.");
            return;
        }

        PrepararEdicion("CANTON", esEdicion: true);
        CantonId = id;
        ProvinciaPadreSeleccionada = provincia;
        CantonNombre = fila.C3;
        AbrirFormularioElemento();
    }

    [RelayCommand]
    private void EditarParroquia(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila?.Id is not { Length: > 0 } id || !TablaParroquias.Paginador.Elementos.Contains(fila))
        {
            return;
        }

        var canton = CantonesDisponibles.FirstOrDefault(opcion => opcion.Id == fila.C2);
        var tipo = TiposParroquia.FirstOrDefault(opcion => opcion.Valor.ToString(CultureInfo.InvariantCulture) == fila.C5);
        if (canton is null || tipo is null)
        {
            AvisarError("No se pudo resolver el cantón o el tipo de parroquia. Actualice el catálogo antes de editar.");
            return;
        }

        PrepararEdicion("PARROQUIA", esEdicion: true);
        ParroquiaId = id;
        CantonPadreSeleccionado = canton;
        ParroquiaNombre = fila.C3;
        TipoParroquia = tipo;
        AbrirFormularioElemento();
    }

    [RelayCommand]
    private void EditarRelacion(FilaTexto? fila)
    {
        if (!PuedeEscribir || fila?.Id is not { Length: > 0 } id || !TablaTiposRelacion.Paginador.Elementos.Contains(fila))
        {
            return;
        }

        PrepararEdicion("TIPO_RELACION", esEdicion: true);
        TipoRelacionId = id;
        TipoRelacionCodigo = fila.C1;
        GradoMaximoTexto = fila.C2;
        AbrirFormularioElemento();
    }

    private void PrepararEdicion(string tipo, bool esEdicion = false)
    {
        EsEdicion = esEdicion;
        ProvinciaId = ProvinciaNombre = CantonId = CantonProvinciaId = CantonNombre =
            ParroquiaId = ParroquiaCantonId = ParroquiaNombre = TipoRelacionId = TipoRelacionCodigo = string.Empty;
        ProvinciaPadreSeleccionada = CantonPadreSeleccionado = null;
        TipoParroquia = null;
        GradoMaximoTexto = "2";
        TipoElemento = tipo;
    }

    [RelayCommand]
    private Task ListarCatalogosAsync(CancellationToken ct) => CargarCatalogosAsync(trasConfirmacion: false, mensajeConfirmacionPrevio: null, ct);

    private Task CargarCatalogosAsync(bool trasConfirmacion, string? mensajeConfirmacionPrevio, CancellationToken ct)
    {
        ErrorConsultaTerritorial = null;
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && (!Ocupado || trasConfirmacion),
            async token =>
            {
                using var llamada = Cliente.ListarDivisionTerritorialYTiposRelacionAsync(
                    new ListarDivisionTerritorialYTiposRelacionSolicitud
                    {
                        ProvinciaId = FiltroProvinciaId.Trim(),
                        CantonId = FiltroCantonId.Trim(),
                    },
                    deadline: Plazo(),
                    cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaProvincias.Cargar(r.Provincias.Select(p => new FilaTexto(p.ProvinciaId, p.Nombre, string.Empty, string.Empty, string.Empty, p.ProvinciaId)));
                TablaCantones.Cargar(r.Cantones.Select(c => new FilaTexto(c.CantonId, c.ProvinciaId, c.Nombre, string.Empty, string.Empty, c.CantonId)));
                TablaParroquias.Cargar(r.Parroquias.Select(p => new FilaTexto(
                    p.ParroquiaId,
                    p.CantonId,
                    p.Nombre,
                    OpcionContrato.EtiquetaDe(TiposParroquia, p.Tipo),
                    ((int)p.Tipo).ToString(CultureInfo.InvariantCulture),
                    p.ParroquiaId)));
                TablaTiposRelacion.Cargar(r.TiposRelacion.Select(t => new FilaTexto(
                    t.Codigo,
                    t.GradoMaximo.ToString(CultureInfo.InvariantCulture),
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    t.TipoRelacionId)));

                ProvinciasFiltroDisponibles.Clear();
                ProvinciasFiltroDisponibles.Add(new OpcionTerritorioCatalogo(string.Empty, "Todas las provincias"));
                ProvinciasDisponibles.Clear();
                foreach (var p in r.Provincias)
                {
                    var opcion = new OpcionTerritorioCatalogo(p.ProvinciaId, $"{p.ProvinciaId} — {p.Nombre}");
                    ProvinciasFiltroDisponibles.Add(opcion);
                    ProvinciasDisponibles.Add(opcion);
                }

                CantonesFiltroDisponibles.Clear();
                CantonesFiltroDisponibles.Add(new OpcionTerritorioCatalogo(string.Empty, "Todos los cantones"));
                CantonesDisponibles.Clear();
                foreach (var c in r.Cantones)
                {
                    var opcion = new OpcionTerritorioCatalogo(c.CantonId, $"{c.CantonId} — {c.Nombre}");
                    CantonesFiltroDisponibles.Add(opcion);
                    CantonesDisponibles.Add(opcion);
                }

                SincronizarSelectoresTerritorio();
                if (string.IsNullOrWhiteSpace(mensajeConfirmacionPrevio))
                {
                    AvisarExito($"Provincias: {r.Provincias.Count} · Cantones: {r.Cantones.Count} · Parroquias: {r.Parroquias.Count} · Relaciones: {r.TiposRelacion.Count}.");
                }
            },
            LimpiarConsulta,
            () => false,
            "No se pudo listar la división territorial y tipos de relación.",
            ct,
            mensajeConfirmacionPrevio: mensajeConfirmacionPrevio,
            mostrarErrorEnVista: aviso => ErrorConsultaTerritorial = aviso);
    }

    private static readonly FrozenDictionary<string, IEstrategiaElementoTerritorial> EstrategiasElemento =
        new Dictionary<string, IEstrategiaElementoTerritorial>(StringComparer.Ordinal)
        {
            ["PROVINCIA"] = new EstrategiaProvincia(),
            ["CANTON"] = new EstrategiaCanton(),
            ["PARROQUIA"] = new EstrategiaParroquia(),
            ["TIPO_RELACION"] = new EstrategiaTipoRelacion(),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private const string OperacionGuardar = "D13.MantenerDivisionTerritorialYTiposRelacion";

    [RelayCommand]
    private async Task GuardarElementoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        var solicitud = new MantenerDivisionTerritorialYTiposRelacionSolicitud();
        var estrategia = EstrategiasElemento.GetValueOrDefault(TipoElemento) ?? EstrategiasElemento["TIPO_RELACION"];
        if (estrategia.Aplicar(this, solicitud) is { } errorValidacion)
        {
            AvisarError(errorValidacion);
            return;
        }

        var confirmado = false;
        await EscribirAsync(
            OperacionGuardar,
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.MantenerDivisionTerritorialYTiposRelacionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo guardar el registro."),
            r =>
            {
                confirmado = true;
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Registro territorial o de relación guardado.");
            },
            ct);

        if (confirmado)
        {
            await CargarCatalogosAsync(trasConfirmacion: false, mensajeConfirmacionPrevio: "Registro territorial o de relación guardado.", ct);
        }
    }

    /// <inheritdoc />
    protected override async Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct)
    {
        if (operacion == OperacionGuardar)
        {
            CerrarFormularioFlotanteAlExito();
            await CargarCatalogosAsync(trasConfirmacion: true, mensajeConfirmacionPrevio: Mensaje, ct);
        }
    }

    private interface IEstrategiaElementoTerritorial
    {
        string? Aplicar(PantallaDivisionTerritorialViewModel modelo, MantenerDivisionTerritorialYTiposRelacionSolicitud solicitud);
    }

    private sealed class EstrategiaProvincia : IEstrategiaElementoTerritorial
    {
        public string? Aplicar(PantallaDivisionTerritorialViewModel modelo, MantenerDivisionTerritorialYTiposRelacionSolicitud solicitud)
        {
            if (string.IsNullOrWhiteSpace(modelo.ProvinciaId) || string.IsNullOrWhiteSpace(modelo.ProvinciaNombre))
            {
                return "Indique el código INEC y el nombre de la provincia.";
            }

            solicitud.Provincia = new ProvinciaDatosContrato
            {
                ProvinciaId = modelo.ProvinciaId.Trim(),
                Nombre = modelo.ProvinciaNombre.Trim(),
            };
            return null;
        }
    }

    private sealed class EstrategiaCanton : IEstrategiaElementoTerritorial
    {
        public string? Aplicar(PantallaDivisionTerritorialViewModel modelo, MantenerDivisionTerritorialYTiposRelacionSolicitud solicitud)
        {
            if (string.IsNullOrWhiteSpace(modelo.CantonId)
                || string.IsNullOrWhiteSpace(modelo.CantonProvinciaId)
                || string.IsNullOrWhiteSpace(modelo.CantonNombre))
            {
                return "Indique código de cantón, código de provincia y nombre.";
            }

            solicitud.Canton = new CantonDatosContrato
            {
                CantonId = modelo.CantonId.Trim(),
                ProvinciaId = modelo.CantonProvinciaId.Trim(),
                Nombre = modelo.CantonNombre.Trim(),
            };
            return null;
        }
    }

    private sealed class EstrategiaParroquia : IEstrategiaElementoTerritorial
    {
        public string? Aplicar(PantallaDivisionTerritorialViewModel modelo, MantenerDivisionTerritorialYTiposRelacionSolicitud solicitud)
        {
            if (modelo.TipoParroquia is not { } tipo
                || string.IsNullOrWhiteSpace(modelo.ParroquiaId)
                || string.IsNullOrWhiteSpace(modelo.ParroquiaCantonId)
                || string.IsNullOrWhiteSpace(modelo.ParroquiaNombre))
            {
                return "Indique código de parroquia, código de cantón, nombre y tipo urbana/rural.";
            }

            solicitud.Parroquia = new ParroquiaDatosContrato
            {
                ParroquiaId = modelo.ParroquiaId.Trim(),
                CantonId = modelo.ParroquiaCantonId.Trim(),
                Nombre = modelo.ParroquiaNombre.Trim(),
                Tipo = tipo.Como<TipoParroquiaContrato>(),
            };
            return null;
        }
    }

    private sealed class EstrategiaTipoRelacion : IEstrategiaElementoTerritorial
    {
        public string? Aplicar(PantallaDivisionTerritorialViewModel modelo, MantenerDivisionTerritorialYTiposRelacionSolicitud solicitud)
        {
            if (!FormatosOperativos.TryParseUuidOpcional(modelo.TipoRelacionId, out var relId)
                || string.IsNullOrWhiteSpace(modelo.TipoRelacionCodigo)
                || !FormatosOperativos.TryParseEntero(modelo.GradoMaximoTexto, 0, 10, out var grado))
            {
                return "Indique un código de relación y un grado máximo entre 0 y 10.";
            }

            solicitud.TipoRelacion = new TipoRelacionDatosContrato
            {
                TipoRelacionId = relId,
                Codigo = modelo.TipoRelacionCodigo.Trim(),
                GradoMaximo = grado,
            };
            return null;
        }
    }

    private void LimpiarConsulta()
    {
        ProvinciaFiltroSeleccionada = CantonFiltroSeleccionado = ProvinciaPadreSeleccionada = CantonPadreSeleccionado = null;
        ProvinciasFiltroDisponibles.Clear();
        CantonesFiltroDisponibles.Clear();
        ProvinciasDisponibles.Clear();
        CantonesDisponibles.Clear();
        ErrorConsultaTerritorial = null;
        TablaProvincias.Limpiar();
        TablaCantones.Limpiar();
        TablaParroquias.Limpiar();
        TablaTiposRelacion.Limpiar();
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ListarCatalogosCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ListarCatalogosCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroProvinciaId = FiltroCantonId = ProvinciaId = ProvinciaNombre = CantonId = CantonProvinciaId =
            CantonNombre = ParroquiaId = ParroquiaCantonId = ParroquiaNombre = TipoRelacionId =
            TipoRelacionCodigo = string.Empty;
        EsEdicion = false;
        TipoElemento = "PROVINCIA";
        GradoMaximoTexto = "2";
        TipoParroquia = null;
        LimpiarConsulta();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ListarCatalogosCommand.CanExecute(null) ? ListarCatalogosCommand.ExecuteAsync(null) : Task.CompletedTask;

}
