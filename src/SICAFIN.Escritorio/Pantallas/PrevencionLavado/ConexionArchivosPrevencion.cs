using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

internal sealed class ConexionArchivosPrevencion(UserControl vista)
{
    private PantallaOperativaViewModel? _modelo;

    internal void Conectar()
    {
        Desconectar();
        if (vista.DataContext is PantallaOperativaViewModel modelo)
        {
            _modelo = modelo;
            modelo.ConectarArchivos(
                SelectorArchivosAvalonia.CrearPara(vista, "Seleccione el archivo"),
                SelectorArchivosAvalonia.CrearGuardadorPara(vista, "Guardar archivo"));
        }
    }

    internal void Desconectar()
    {
        _modelo?.ConectarArchivos(static (_, _) => Task.CompletedTask, static (_, _, _) => Task.FromResult(false));
        _modelo = null;
    }
}
