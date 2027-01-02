using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para consultar y versionar parámetros normativos.</summary>
public sealed class PantallaParametrosNormativosViewModel(CanalServicio canal)
    : PantallaParametrosYFeriadosViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Parámetros normativos";

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is not null && ConsultarParametrosCommand.CanExecute(null)
            ? ConsultarParametrosCommand.ExecuteAsync(null)
            : Task.CompletedTask;
}
