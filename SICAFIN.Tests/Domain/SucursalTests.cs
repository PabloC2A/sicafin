using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class SucursalTests
{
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
