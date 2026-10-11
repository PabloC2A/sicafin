using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class ServiciosExternosTests
{
    [Fact]
    public void CrearServicioExterno_SinEndpoint_Lanza()
    {
        Assert.Contains("El endpoint del servicio externo es obligatorio", Assert.Throws<DomainException>(() =>
            ServicioExterno.Crear("SMS-CLARO", TipoServicioExterno.Mensajeria, "  ")).Message);
    }

    [Fact]
    public void DefinirPropiedad_SecretaSeEnmascara()
    {
        var servicio = ServicioExterno.Crear("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://x:587");
        servicio.DefinirPropiedad("user", "caja", esSecreto: false);
        servicio.DefinirPropiedad("password", "clave123", esSecreto: true);

        Assert.Equal("caja", servicio.Propiedades[0].ValorVisible);
        Assert.Equal("****", servicio.Propiedades[1].ValorVisible);
        Assert.Equal("clave123", servicio.ValorPropiedad("password"));
    }

    [Fact]
    public void DefinirPropiedad_ConAsteriscos_ConservaAnterior()
    {
        var servicio = ServicioExterno.Crear("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://x:587");
        servicio.DefinirPropiedad("password", "clave123", esSecreto: true);
        servicio.DefinirPropiedad("password", "****", esSecreto: true);

        Assert.Equal("clave123", servicio.ValorPropiedad("password"));
    }

    [Fact]
    public void DefinirPropiedad_NuevaConAsteriscos_Lanza()
    {
        var servicio = ServicioExterno.Crear("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://x:587");

        Assert.Contains("El valor de la propiedad es obligatorio", Assert.Throws<DomainException>(() =>
            servicio.DefinirPropiedad("password", "****", esSecreto: true)).Message);
    }

    [Fact]
    public void QuitarPropiedad_Inexistente_Lanza()
    {
        var servicio = ServicioExterno.Crear("SMS-CLARO", TipoServicioExterno.Mensajeria, "https://x");

        Assert.Contains("La propiedad 'host' no existe en el servicio", Assert.Throws<DomainException>(() => servicio.QuitarPropiedad("host")).Message);
    }
}
