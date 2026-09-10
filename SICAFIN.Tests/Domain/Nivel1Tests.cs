using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 1: propiedades de servicio, parámetros de proceso y jerarquía de oficina.
/// </summary>
public sealed class Nivel1Tests
{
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

        Assert.Throws<DomainException>(() =>
            servicio.DefinirPropiedad("password", "****", esSecreto: true));
    }

    [Fact]
    public void QuitarPropiedad_Inexistente_Lanza()
    {
        var servicio = ServicioExterno.Crear("SMS-CLARO", TipoServicioExterno.Mensajeria, "https://x");

        Assert.Throws<DomainException>(() => servicio.QuitarPropiedad("host"));
    }

    [Fact]
    public void DefinirParametro_ReemplazaSinDuplicar()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        proceso.DefinirParametro("tolerancia", "0", "Días de tolerancia");
        proceso.DefinirParametro("TOLERANCIA", "2", null);

        Assert.Single(proceso.Parametros);
        Assert.Equal("2", proceso.ValorParametro("tolerancia"));
        Assert.Equal("Días de tolerancia", proceso.Parametros[0].Descripcion);
    }

    [Fact]
    public void QuitarParametro_Inexistente_Lanza()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");

        Assert.Throws<DomainException>(() => proceso.QuitarParametro("moneda"));
    }

    [Fact]
    public void Sucursal_NaceMatrizYSeSubordina()
    {
        var matriz = Sucursal.Crear("Oficina Matriz", "01");
        Assert.True(matriz.EsMatriz);

        var agencia = Sucursal.Crear("Guamaní", "02", padreId: matriz.Id);
        Assert.False(agencia.EsMatriz);
        Assert.Equal(matriz.Id, agencia.PadreId);
    }

    [Fact]
    public void Sucursal_AutoPadre_Lanza()
    {
        var sucursal = Sucursal.Crear("Oficina Matriz", "01");

        Assert.Throws<DomainException>(() => sucursal.SubordinarA(sucursal.Id));
    }
}
