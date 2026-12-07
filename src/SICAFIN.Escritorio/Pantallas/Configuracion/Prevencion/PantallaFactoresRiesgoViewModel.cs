using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra un factor de riesgo de cumplimiento (SCRUM-89).</summary>
public sealed partial class PantallaFactoresRiesgoViewModel(CanalServicio canal) : PantallaRegistroD11ViewModel(canal), IPantalla
{
    public string Titulo => "Factores de riesgo";
    public string Modulo => "Prevención de lavado";
    protected override string Tabla => "pla_factor_riesgo";
    protected override string Entidad => "el factor";
    protected override string MensajeConfirmado(Guid id) => $"Factor registrado. Identificador: {id:D}.";

    public IReadOnlyList<DimensionD11> Dimensiones { get; } =
    [
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoContraparte, "Contraparte"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoProducto, "Producto"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoCanal, "Canal"),
        new(DimensionFactorRiesgoContrato.DimensionFactorRiesgoGeografia, "Geografía"),
    ];

    [ObservableProperty] public partial DimensionD11? Dimension { get; set; }
    [ObservableProperty] public partial string? Descripcion { get; set; }
    [ObservableProperty] public partial string? Peso { get; set; }
    [ObservableProperty] public partial string? VersionMetodologia { get; set; }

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

    protected override void LimpiarFormulario()
    {
        Dimension = null;
        Descripcion = Peso = VersionMetodologia = null;
    }

    protected override void AlCambiarUsuario() => CancelarRegistro();
    protected override void AlLiberar() => CancelarRegistro();

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }
}

public sealed record DimensionD11(DimensionFactorRiesgoContrato Valor, string Etiqueta);
