using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para cuentas inactivas, reclasificación de grupo y evaluación de cumplimiento.</summary>
public sealed class PantallaCuentasGrupoYCumplimientoViewModel(CanalServicio canal)
    : PantallaOperacionTecnicaViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Cuentas, grupo y cumplimiento";

    /// <inheritdoc />
    public override IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.MarcarCuentasInactivas,
        CatalogoPermisos.ReclasificarGrupoDeLaCaja,
        CatalogoPermisos.EvaluarReglasDeCumplimiento,
    ];

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        PuedeEvaluarReglas ? CargarResponsablesAlertaAsync(ct) : Task.CompletedTask;
}
