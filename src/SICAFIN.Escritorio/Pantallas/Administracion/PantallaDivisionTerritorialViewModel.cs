using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    public IReadOnlyList<string> Permisos { get; } = ["d13.mantener_division_territorial_y_tipos_de_relacion"];

    internal override string RolRequerido => "ADMINISTRADOR_SISTEMA";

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

    [RelayCommand]
    private async Task GuardarElementoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var solicitud = new MantenerDivisionTerritorialYTiposRelacionSolicitud();
        if (EsProvincia)
        {
            if (string.IsNullOrWhiteSpace(ProvinciaId) || string.IsNullOrWhiteSpace(ProvinciaNombre))
            {
                AvisarError("Indique el código INEC y el nombre de la provincia.");
                return;
            }

            solicitud.Provincia = new ProvinciaDatosContrato
            {
                ProvinciaId = ProvinciaId.Trim(),
                Nombre = ProvinciaNombre.Trim(),
            };
        }
        else if (EsCanton)
        {
            if (string.IsNullOrWhiteSpace(CantonId) || string.IsNullOrWhiteSpace(CantonProvinciaId) || string.IsNullOrWhiteSpace(CantonNombre))
            {
                AvisarError("Indique código de cantón, código de provincia y nombre.");
                return;
            }

            solicitud.Canton = new CantonDatosContrato
            {
                CantonId = CantonId.Trim(),
                ProvinciaId = CantonProvinciaId.Trim(),
                Nombre = CantonNombre.Trim(),
            };
        }
        else if (EsParroquia)
        {
            if (TipoParroquia is not { } tipo
                || string.IsNullOrWhiteSpace(ParroquiaId)
                || string.IsNullOrWhiteSpace(ParroquiaCantonId)
                || string.IsNullOrWhiteSpace(ParroquiaNombre))
            {
                AvisarError("Indique código de parroquia, código de cantón, nombre y tipo urbana/rural.");
                return;
            }

            solicitud.Parroquia = new ParroquiaDatosContrato
            {
                ParroquiaId = ParroquiaId.Trim(),
                CantonId = ParroquiaCantonId.Trim(),
                Nombre = ParroquiaNombre.Trim(),
                Tipo = tipo.Como<TipoParroquiaContrato>(),
            };
        }
        else
        {
            if (!FormatosOperativos.TryParseUuidOpcional(TipoRelacionId, out var relId)
                || string.IsNullOrWhiteSpace(TipoRelacionCodigo)
                || !FormatosOperativos.TryParseEntero(GradoMaximoTexto, 0, 10, out var grado))
            {
                AvisarError("Indique código de tipo de relación, grado máximo (0-10) y identificador opcional si actualiza.");
                return;
            }

            solicitud.TipoRelacion = new TipoRelacionDatosContrato
            {
                TipoRelacionId = relId,
                Codigo = TipoRelacionCodigo.Trim(),
                GradoMaximo = grado,
            };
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
}
