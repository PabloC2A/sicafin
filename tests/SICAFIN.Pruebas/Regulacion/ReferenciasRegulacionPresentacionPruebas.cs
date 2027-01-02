using Google.Protobuf;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class ReferenciasRegulacionPresentacionPruebas
{
    [Theory]
    [InlineData("SEGMENTOS")]
    [InlineData("MATRICES")]
    [InlineData("GRUPOS")]
    public void ReferenciaConservaIdSinUsarloComoEtiqueta(string tipo)
    {
        var solicitud = new ConsultarReferenciasRegulacionSolicitud { Tipo = tipo };
        var opcion = new OpcionReferenciaRegulacion("identificador-interno", "Nombre visible");
        Assert.Equal(tipo, ConsultarReferenciasRegulacionSolicitud.Parser.ParseFrom(solicitud.ToByteArray()).Tipo);
        Assert.Equal("identificador-interno", opcion.Id);
        Assert.Equal("Nombre visible", opcion.Etiqueta);
    }
}
