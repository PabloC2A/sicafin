using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para devengo, capitalización y mora por lote.</summary>
public sealed class PantallaProcesosFinancierosViewModel(CanalServicio canal)
    : PantallaOperacionTecnicaViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Procesos financieros";

    /// <inheritdoc />
    public override IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.DevengarInteresDiario,
        CatalogoPermisos.CapitalizarIntereses,
        CatalogoPermisos.GenerarMoraYDebitarCuotasVencidas,
    ];

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) => Task.CompletedTask;
}
