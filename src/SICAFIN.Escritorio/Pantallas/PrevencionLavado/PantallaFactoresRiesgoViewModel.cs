using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar un factor de riesgo.</summary>
public sealed record FormularioFactorRiesgo(PantallaFactoresRiesgoViewModel Pantalla);

/// <summary>Fila de factor de riesgo consultado desde el servidor.</summary>
public sealed record FilaFactorRiesgoTabla(string FactorId, string Dimension, string Descripcion, long PesoMillonesimas, int Version);

/// <summary>Registra y consulta factores de riesgo de cumplimiento.</summary>
public sealed partial class PantallaFactoresRiesgoViewModel(CanalServicio canal) : PantallaCatalogoPrevencionViewModel(canal), IPantalla
{
    private readonly List<FilaFactorRiesgoTabla> _factoresEnTabla = [];

    public string Titulo => "Factores de riesgo";
    public string Modulo => "Prevención de lavado";
    protected override EntidadComando EntidadComprobante => EntidadComando.FactorRiesgo;
    protected override string Entidad => "el factor";
    protected override string MensajeConfirmado(Guid id) => "Factor de riesgo registrado correctamente.";

    /// <summary>Paginador de factores de riesgo consultados (8 filas por hoja).</summary>
    public PaginadorLista<FilaFactorRiesgoTabla> PaginadorFactores { get; } = new(8);

    public IReadOnlyList<OpcionDimensionRiesgo> Dimensiones { get; } =
    [
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoContraparte, "Contraparte"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoProducto, "Producto"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoCanal, "Canal"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoGeografia, "Geografía"),
    ];

    [ObservableProperty] public partial OpcionDimensionRiesgo? Dimension { get; set; }
    [ObservableProperty] public partial string? Descripcion { get; set; }
    [ObservableProperty] public partial string? Peso { get; set; }
    [ObservableProperty] public partial string? VersionMetodologia { get; set; }

    [RelayCommand]
    private void VerDetalleFactor(FilaFactorRiesgoTabla? fila)
    {
        if (fila is null)
        {
            return;
        }

        AbrirModalFlotante(new DetalleRegistroModal(
            "Detalle del factor de riesgo",
            [
                new CampoDetalleRegistro("Dimensión", fila.Dimension),
                new CampoDetalleRegistro("Descripción", fila.Descripcion),
                new CampoDetalleRegistro("Peso (millonésimas)", fila.PesoMillonesimas.ToString("N0", CultureInfo.InvariantCulture)),
                new CampoDetalleRegistro("Versión", fila.Version.ToString(CultureInfo.InvariantCulture)),
            ],
            CerrarFormularioFlotante));
    }

    [RelayCommand]
    private void AbrirModalRegistro()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioFactorRiesgo(this));
        }
    }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Dimension is not { } dimension || !Dimensiones.Contains(dimension) ||
            Descripcion?.Trim() is not { Length: > 0 and <= 2000 } descripcion ||
            !long.TryParse(Peso?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var peso) ||
            peso is <= 0 or > 999_999_999 ||
            !int.TryParse(VersionMetodologia?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione la dimensión, describa el factor e ingrese un peso entero de 1 a 999999999 y una versión no negativa.");
            return Task.CompletedTask;
        }

        return RegistrarElementoAsync(new MantenerElementoDeLavadoSolicitud
        {
            FactorRiesgo = new DatosFactorRiesgo
            {
                Dimension = dimension.Valor,
                Descripcion = descripcion,
                Peso = new Tasa { Millonesimas = peso },
                MetodologiaVersion = version,
            },
        }, ct);
    }

    protected override Task EjecutarBusquedaElementosAsync(string filtro, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        ConsultarElementosPrevencionAsync(
            filtro,
            Dimension?.Valor ?? DimensionFactorRiesgoContrato.DimensionFactorRiesgoNoEspecificada,
            respuesta =>
            {
                _factoresEnTabla.Clear();
                _factoresEnTabla.AddRange(respuesta.FactoresRiesgo.Select(f =>
                    new FilaFactorRiesgoTabla(
                        f.FactorId,
                        Dimensiones.FirstOrDefault(d => d.Valor == f.Dimension)?.Etiqueta ?? "No especificada",
                        f.Descripcion,
                        f.Peso?.Millonesimas ?? 0,
                        f.MetodologiaVersion)));
                PaginadorFactores.RefrescarFuente(_factoresEnTabla);
            },
            () => _factoresEnTabla.Count > 0,
            "No se pudieron consultar los factores de riesgo.",
            mensajeConfirmacionPrevio,
            ct);

    protected override void LimpiarElementosConsultados()
    {
        _factoresEnTabla.Clear();
        PaginadorFactores.RefrescarFuente(_factoresEnTabla);
    }

    protected override void LimpiarFormulario()
    {
        Dimension = null;
        Descripcion = Peso = VersionMetodologia = null;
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

public sealed record OpcionDimensionRiesgo(DimensionFactorRiesgoContrato Valor, string Etiqueta);
