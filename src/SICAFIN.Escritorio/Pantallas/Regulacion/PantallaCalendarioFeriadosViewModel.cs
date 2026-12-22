using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Pantalla independiente para consultar, agregar, editar y dar de baja feriados.</summary>
public sealed class PantallaCalendarioFeriadosViewModel(CanalServicio canal)
    : PantallaParametrosYFeriadosViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Calendario de feriados";

    /// <inheritdoc />
    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var normasTask = CargarReferenciasYNormasAsync(cargarReferencias: false, ct);
        var feriadosTask = ConsultarFeriadosCommand.CanExecute(null) ? ConsultarFeriadosCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(normasTask, feriadosTask);
    }
}
