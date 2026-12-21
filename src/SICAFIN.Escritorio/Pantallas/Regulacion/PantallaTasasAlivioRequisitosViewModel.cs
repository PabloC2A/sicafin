using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para tasas máximas, medidas de alivio y requisitos de cargo.</summary>
public sealed class PantallaTasasAlivioRequisitosViewModel(CanalServicio canal)
    : PantallaParametrosYFeriadosViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Tasas, alivio y requisitos";

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        CargarReferenciasYNormasAsync(cargarReferencias: true, ct);
}
