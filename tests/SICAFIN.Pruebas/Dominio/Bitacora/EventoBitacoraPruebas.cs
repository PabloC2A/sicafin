using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-61")]
public sealed class EventoBitacoraPruebas
{
    [Fact]
    public void Sellar_UnEventoSinSello_AsociaElSello()
    {
        var evento = new EventoBitacora(1, Guid.CreateVersion7(), Guid.CreateVersion7(), DateTimeOffset.UtcNow, "aud_usuario", "id", "UPDATE", null, null, null, null, new string('a', 64), null);
        var sello = Guid.CreateVersion7();
        var resultado = evento.Sellar(sello);
        Assert.True(resultado.EsExito);
        Assert.Equal(sello, evento.SelloId);
    }
    [Fact]
    public void Sellar_ConIdentificadorVacio_RechazaSinAsignarSello()
    {
        var evento = new EventoBitacora(1, Guid.CreateVersion7(), Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, "aud_usuario", "id", "UPDATE", null, null, null, null, new string('a', 64), null);
        var resultado = evento.Sellar(Guid.Empty);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AUD-SELLO-ID", resultado.Error.Codigo);
        Assert.Null(evento.SelloId);
    }

    [Fact]
    public void Sellar_UnEventoYaSellado_RechazaSinCambiarElSello()
    {
        var sello = Guid.CreateVersion7();
        var evento = new EventoBitacora(1, Guid.CreateVersion7(), Guid.CreateVersion7(), DateTimeOffset.UtcNow, "aud_usuario", "id", "UPDATE", null, null, null, null, new string('a', 64), sello);
        var resultado = evento.Sellar(Guid.CreateVersion7());
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AUD-009", resultado.Error.Codigo);
        Assert.Equal(sello, evento.SelloId);
    }
}
