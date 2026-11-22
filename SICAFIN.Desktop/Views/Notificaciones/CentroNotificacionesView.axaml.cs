using Avalonia.Controls;

namespace SICAFIN.Desktop.Views.Notificaciones;

public sealed partial class CentroNotificacionesView : UserControl
{
    public CentroNotificacionesView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => AjustarLectura(e.NewSize.Width < 680);
    }

    private void AjustarLectura(bool compacto)
    {
        AreaLectura.ColumnDefinitions[1].Width = new GridLength(compacto ? 0 : 1, GridUnitType.Star);
        AreaLectura.ColumnDefinitions[1].MaxWidth = compacto ? 0 : 588;
        AreaLectura.ColumnSpacing = compacto ? 0 : 16;
        AreaLectura.RowSpacing = compacto ? 16 : 0;
        Grid.SetColumn(Lectura, compacto ? 0 : 1);
        Grid.SetRow(Lectura, compacto ? 1 : 0);
        ListaAvisos.MaxHeight = compacto ? 230 : 380;
    }
}
