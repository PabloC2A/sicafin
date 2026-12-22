using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para consultar y versionar parámetros institucionales.</summary>
public sealed class PantallaParametrosInstitucionalesViewModel(CanalServicio canal)
    : PantallaParametrosYFeriadosViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Parámetros institucionales";

    /// <inheritdoc />
    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is not null && ConsultarParametrosInstitucionalesCommand.CanExecute(null)
            ? ConsultarParametrosInstitucionalesCommand.ExecuteAsync(null)
            : Task.CompletedTask;
}
