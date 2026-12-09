using Avalonia.Controls;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class PrivacidadPresentacionPruebas
{
    [Fact]
    public Task SolicitudDelTitularIdentificaElSelectorDeDerecho() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaDerechosTitularViewModel(canal);
                return (modelo, new DialogoRegistrarDerechoTitular { DataContext = new FormularioDerechoTitular(modelo) });
            },
            dialogo => AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(dialogo, "Derecho solicitado *"),
            ancho: 850,
            alto: 700);

    [Fact]
    public Task RegistroDeIncidenteIdentificaElSelectorDeTipo() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaIncidentesSeguridadViewModel(canal);
                return (modelo, new PanelRegistrarIncidente { DataContext = new FormularioRegistrarIncidente(modelo) });
            },
            panel => AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(panel, "Tipo de incidente *"),
            ancho: 850,
            alto: 700);
}
