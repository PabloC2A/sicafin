using SICAFIN.Contratos.ControlAcceso;

namespace SICAFIN.Pruebas.ProteccionDatos;

[Trait("Categoria", "Integracion")]
public sealed class ListadoEvidenciasIncidentePruebas
{
    [Fact]
    public void ListaSoloMetadatosMinimos()
    {
        var metodo = Assert.Single(ServicioSeguridadYAdministracion.Descriptor.Methods,
            m => m.Name == "ListarEvidenciasIncidente");
        var fila = metodo.OutputType.FindFieldByName("filas").MessageType;
        Assert.Equal(["archivo_id", "referencia", "registrado_en"], fila.Fields.InFieldNumberOrder().Select(c => c.Name));
    }
}
