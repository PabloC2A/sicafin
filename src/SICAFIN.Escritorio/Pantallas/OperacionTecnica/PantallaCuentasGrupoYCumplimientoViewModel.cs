using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal centrado para marcar cuentas inactivas.</summary>
public sealed record FormularioCuentasInactivas(PantallaCuentasGrupoYCumplimientoViewModel Pantalla);

/// <summary>Formulario modal centrado para reclasificar el grupo normativo.</summary>
public sealed record FormularioReclasificarGrupo(PantallaCuentasGrupoYCumplimientoViewModel Pantalla);

/// <summary>Formulario modal centrado para evaluar reglas de cumplimiento.</summary>
public sealed record FormularioEvaluarReglas(PantallaCuentasGrupoYCumplimientoViewModel Pantalla);

/// <summary>Pantalla independiente para cuentas inactivas, reclasificación de grupo y evaluación de cumplimiento.</summary>
public sealed partial class PantallaCuentasGrupoYCumplimientoViewModel(CanalServicio canal)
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

    [RelayCommand]
    private void AbrirCuentasInactivas()
    {
        if (!PuedeMarcarInactivas)
        {
            return;
        }

        AbrirModalFlotante(new FormularioCuentasInactivas(this), anchoPreferido: 520);
    }

    [RelayCommand]
    private void AbrirReclasificarGrupo()
    {
        if (!PuedeReclasificarGrupo)
        {
            return;
        }

        AbrirModalFlotante(new FormularioReclasificarGrupo(this), anchoPreferido: 640);
    }

    [RelayCommand]
    private void AbrirEvaluarReglas()
    {
        if (!PuedeEvaluarReglas)
        {
            return;
        }

        AbrirModalFlotante(new FormularioEvaluarReglas(this), anchoPreferido: 640);
    }
}
