using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-34")]
public sealed class OficinaPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-2")]
    [Trait("Criterio", "SCRUM-34/CA-6")]
    public void ActualizarDireccion_DatosValidos_ActualizaEnElLugarYConservaIdentidad()
    {
        var oficinaId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var creacion = Oficina.Crear(
            oficinaId,
            institucionId,
            "110150",
            "OF-SEPS-001",
            "Av. Universitaria y 10 de Agosto",
            "Junto al parque central",
            exhibeAutorizacion: false);

        Assert.True(creacion.EsExito);
        var oficina = creacion.Valor;

        var actualizacion = oficina.ActualizarDireccion(
            "  Calle Bolívar 12-40 y Rocafuerte  ",
            "Frente a la casa comunal",
            nuevaParroquiaId: "110151",
            exhibeAutorizacion: true);

        Assert.True(actualizacion.EsExito);
        Assert.Equal(oficinaId, oficina.OficinaId);
        Assert.Equal(institucionId, oficina.InstitucionId);
        Assert.Equal("Calle Bolívar 12-40 y Rocafuerte", oficina.Direccion);
        Assert.Equal("Frente a la casa comunal", oficina.Referencia);
        Assert.Equal("110151", oficina.ParroquiaId);
        Assert.True(oficina.ExhibeAutorizacion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-2")]
    public void ActualizarDireccion_DireccionVacia_RechazaSinAlterarEstado()
    {
        var oficina = Oficina.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "110150",
            "OF-SEPS-001",
            "Dirección inicial válida",
            null,
            exhibeAutorizacion: true).Valor;

        var rechazo = oficina.ActualizarDireccion("   ", "Nueva referencia");

        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-REG-DIRECCION-OFICINA", rechazo.Error.Codigo);
        Assert.Equal("Dirección inicial válida", oficina.Direccion);
    }
}
