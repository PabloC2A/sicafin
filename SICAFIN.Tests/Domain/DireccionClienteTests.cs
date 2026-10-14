using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>Dirección del socio: validaciones, reactivación, edición y cómo se muestra.</summary>
public sealed class DireccionClienteTests
{

    private static readonly Guid SucursalId = Guid.CreateVersion7();

    private static int _sec;

    private static string NuevoNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _sec) + 800000);

    private static Cliente NuevoCliente(string cedula = "1101010104") =>
        Cliente.Crear(NuevoNumero(), cedula, TipoDocumento.Cedula, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");

    [Fact]
    public void Direccion_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.Empty, TipoDireccion.Domicilio, "Quito", "Pichincha")).Message);
        Assert.Contains("La ciudad/cantón es obligatoria", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "  ", "Pichincha")).Message);
        Assert.Contains("La provincia es obligatoria", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "Quito", "  ")).Message);
    }

    [Fact]
    public void Direccion_DesactivadaSePuedeReactivar()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        c.DesactivarDireccion(d.Id);
        Assert.False(d.EsActiva);
        d.Reactivar();
        Assert.True(d.EsActiva);
    }

    // La cadena que las listas muestran para una dirección.
    [Fact]
    public void Direccion_ToString_MuestraCiudadYProvincia()
    {
        var simple = new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Negocio, "Cuenca", "Azuay");

        Assert.Equal("Cuenca, Azuay", simple.ToString());
    }

    [Fact]
    public void Direccion_Actualizar_CiudadVacia_Lanza()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        Assert.Contains("Ciudad y provincia son obligatorias", Assert.Throws<DomainException>(() =>
            c.ActualizarDireccion(d.Id, TipoDireccion.Domicilio, "  ", "Pichincha", null, null, null, null, null)).Message);
    }
}
