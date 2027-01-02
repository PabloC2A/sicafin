using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para sellado de bitácora y migración controlada de base.</summary>
public sealed class PantallaSelladoYMigracionBaseViewModel(CanalServicio canal)
    : PantallaOperacionTecnicaViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Sellado y migración de base";

    /// <inheritdoc />
    public override IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.SellarBitacora,
        CatalogoPermisos.ActualizarVersionYMigrarLaBase,
    ];

    /// <inheritdoc />
    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (!PuedeSellarBitacora)
        {
            return;
        }

        await Task.WhenAll(CargarPoliticasSelloAsync(ct), ConsultarSellosSilenciosoAsync(ct));
    }
}
