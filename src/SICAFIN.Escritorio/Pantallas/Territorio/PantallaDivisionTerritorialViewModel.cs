using System.Collections.Frozen;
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

/// <summary>Mantenimiento de división territorial INEC y tipos de relación entre personas.</summary>
public sealed partial class PantallaDivisionTerritorialViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaDivisionTerritorialViewModel(CanalServicio canal) : base(canal)
    {
        TablaProvincias.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                FiltroProvinciaId = ProvinciaId = CantonProvinciaId = id;
            }
        };
        TablaCantones.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                FiltroCantonId = CantonId = ParroquiaCantonId = id;
            }
        };
        TablaTiposRelacion.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                TipoRelacionId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "División territorial y relaciones";

    /// <inheritdoc />
    public string Modulo => "Organización";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerDivisionTerritorialYTiposDeRelacion];


    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public IReadOnlyList<string> TiposElemento { get; } = ["PROVINCIA", "CANTON", "PARROQUIA", "TIPO_RELACION"];

    public IReadOnlyList<OpcionContrato> TiposParroquia { get; } =
    [
        OpcionContrato.De(TipoParroquiaContrato.TipoParroquiaUrbana, "Urbana"),
        OpcionContrato.De(TipoParroquiaContrato.TipoParroquiaRural, "Rural"),
    ];

    public TablaTextoViewModel TablaProvincias { get; } = new("CÓDIGO", "PROVINCIA", string.Empty, string.Empty, string.Empty);
    public TablaTextoViewModel TablaCantones { get; } = new("CÓDIGO", "PROVINCIA", "CANTÓN", string.Empty, string.Empty);
    public TablaTextoViewModel TablaParroquias { get; } = new("CÓDIGO", "CANTÓN", "PARROQUIA", "TIPO", string.Empty);
    public TablaTextoViewModel TablaTiposRelacion { get; } = new("RELACIÓN", "CÓDIGO", "GRADO MÁXIMO", string.Empty, string.Empty);

    // Filtros
    [ObservableProperty] public partial string FiltroProvinciaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroCantonId { get; set; } = string.Empty;

    // Elemento a mantener
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsProvincia), nameof(EsCanton), nameof(EsParroquia), nameof(EsTipoRelacion))]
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

    [NotifyPropertyChangedFor(nameof(ResumenTipoRelacion))]
    [ObservableProperty] public partial string TipoRelacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoRelacionCodigo { get; set; } = string.Empty;
    [ObservableProperty] public partial string GradoMaximoTexto { get; set; } = "2";
    [ObservableProperty] public partial string ResumenElemento { get; private set; } = string.Empty;

    public bool EsProvincia => TipoElemento == "PROVINCIA";
    public bool EsCanton => TipoElemento == "CANTON";
    public bool EsParroquia => TipoElemento == "PARROQUIA";
    public bool EsTipoRelacion => TipoElemento == "TIPO_RELACION";

    [RelayCommand]
    private void AbrirFormularioElemento()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioDivisionTerritorial(this));
        }
    }

    [RelayCommand]
    private Task ListarCatalogosAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarDivisionTerritorialYTiposRelacionAsync(
                new ListarDivisionTerritorialYTiposRelacionSolicitud
                {
                    ProvinciaId = FiltroProvinciaId.Trim(),
                    CantonId = FiltroCantonId.Trim(),
                },
                deadline: Plazo(),
                cancellationToken: token),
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
                    string.Empty,
                    p.ParroquiaId)));
                TablaTiposRelacion.Cargar(r.TiposRelacion.Select(t => new FilaTexto(
                    t.TipoRelacionId,
                    t.Codigo,
                    t.GradoMaximo.ToString(CultureInfo.InvariantCulture),
                    string.Empty,
                    string.Empty,
                    t.TipoRelacionId)));
                AvisarExito($"Provincias: {r.Provincias.Count} · Cantones: {r.Cantones.Count} · Parroquias: {r.Parroquias.Count} · Relaciones: {r.TiposRelacion.Count}.");
            },
            "No se pudo listar la división territorial y tipos de relación.",
            ct,
            LimpiarConsulta);

    private static readonly FrozenDictionary<string, IEstrategiaElementoTerritorial> EstrategiasElemento =
        new Dictionary<string, IEstrategiaElementoTerritorial>(StringComparer.Ordinal)
        {
            ["PROVINCIA"] = new EstrategiaProvincia(),
            ["CANTON"] = new EstrategiaCanton(),
            ["PARROQUIA"] = new EstrategiaParroquia(),
            ["TIPO_RELACION"] = new EstrategiaTipoRelacion(),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    [RelayCommand]
    private async Task GuardarElementoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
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

        await EscribirAsync(
            "D13.MantenerDivisionTerritorialYTiposRelacion",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.MantenerDivisionTerritorialYTiposRelacionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo guardar el registro."),
            r =>
            {
                ResumenElemento = $"Actualizado {r.Tabla} · Registro {r.RegistroId}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Registro territorial o de relación guardado.");
            },
            ct);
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
                return "Indique código de tipo de relación, grado máximo (0-10) e identificador opcional si actualiza.";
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
            TipoRelacionCodigo = ResumenElemento = string.Empty;
        TipoElemento = "PROVINCIA";
        GradoMaximoTexto = "2";
        TipoParroquia = null;
        LimpiarConsulta();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ListarCatalogosCommand.CanExecute(null) ? ListarCatalogosCommand.ExecuteAsync(null) : Task.CompletedTask;

    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenTipoRelacion => string.IsNullOrWhiteSpace(TipoRelacionId)
        ? "Se registra un tipo de relación nuevo."
        : "Se actualiza el tipo de relación seleccionado.";


    [RelayCommand]
    private void PrepararTipoRelacionNuevo()
    {
        TablaTiposRelacion.Seleccionada = null;
        TipoRelacionId = string.Empty;
        TipoRelacionCodigo = GradoMaximoTexto = string.Empty;
    }

}
