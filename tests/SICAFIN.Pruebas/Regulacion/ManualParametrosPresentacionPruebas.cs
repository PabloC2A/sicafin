using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class ManualParametrosPresentacionPruebas
{
    [Fact]
    public Task Manual_IndicadoresReflejanLasFilasYClasificacionEsLegible() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaManualCreditoViewModel(canal);
                modelo.TablaNiveles.Cargar([new FilaTexto("0", "100", "Bajo", "Ref. órgano", "2")]);
                modelo.TablaHistorial.Cargar([new FilaTexto("v1"), new FilaTexto("v2")]);
                return (modelo, new PantallaManualCredito { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaManualCreditoViewModel>(vista.DataContext);
                Assert.Equal(1, modelo.CantidadNiveles);
                Assert.Equal(0, modelo.CantidadRequisitos);
                Assert.Equal(2, modelo.CantidadVersiones);
                Assert.Contains("Confidencial", modelo.ClasificacionesArchivo);
            });

    [Fact]
    public Task Feriado_SeleccionSePresentaSinExponerIdentificadorYSeInvalidaAlRecargar() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaParametrosYFeriadosViewModel(canal);
                var fila = new FilaTexto("01/01/2027", "Año Nuevo", "Nacional", "01/01/2027", "Sin término",
                    "00000000-0000-0000-0000-000000000001");
                modelo.TablaFeriados.Cargar([fila]);
                modelo.TablaFeriados.Seleccionada = fila;
                return (modelo, new PantallaParametrosYFeriados { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaParametrosYFeriadosViewModel>(vista.DataContext);
                Assert.Equal("Año Nuevo · 01/01/2027", modelo.ResumenBajaFeriado);
                Assert.Equal("2027-01-01", modelo.FeriadoFecha);
                modelo.TablaFeriados.Limpiar();
                Assert.Contains("Selecciona", modelo.ResumenBajaFeriado, StringComparison.Ordinal);
            });
}
