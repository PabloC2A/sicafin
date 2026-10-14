using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>Roles contables de un producto de aporte: la clase de cuenta de cada uno y el canal solo en los fondos.</summary>
public sealed class RolContableAporteTests
{
    [Fact]
    public void RolesDeAporte_ClaseDeCuentaYCanal()
    {
        Assert.Equal(TipoCuenta.Activo, Assert.Single(RolContableAporte.ReferenciaFondos.TiposPermitidos()));
        Assert.Equal(TipoCuenta.Patrimonio, Assert.Single(RolContableAporte.CapitalSocial.TiposPermitidos()));
        Assert.Contains("canal", Assert.Throws<DomainException>(() =>
            MapeoRolAporte.Crear(Guid.CreateVersion7(), RolContableAporte.CapitalSocial, "3.1.03.05.05", Guid.CreateVersion7()))
            .Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TipoCuenta.Patrimonio,
            Assert.Single(ActividadFinanciera.ExcedentesPorDistribuir.TiposPermitidos()));
    }
}
