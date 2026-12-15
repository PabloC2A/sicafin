using Avalonia.Controls;
using Avalonia.Input;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de búsqueda de personas, contactos y ciclo de vida del socio.</summary>
public sealed partial class PantallaSocios : UserControl
{
    public PantallaSocios()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaSociosViewModel modelo)
            {
                modelo.ConectarSelectoresCicloSocio(
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione la solicitud firmada de admisión"),
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione la evidencia de vínculo común"),
                    SelectorArchivosAvalonia.CrearPara(this, "Seleccione el respaldo de baja del socio"));
            }
        };
    }

    private void AbrirFichaDesdeFila(object? sender, TappedEventArgs e)
    {
        if (DataContext is PantallaSociosViewModel modelo && sender is Control { DataContext: FilaPadronSocio fila }
            && modelo.AbrirFichaPadronCommand.CanExecute(fila))
        {
            e.Handled = true;
            modelo.AbrirFichaPadronCommand.Execute(fila);
        }
    }
}
