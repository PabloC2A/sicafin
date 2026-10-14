using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Ahorros;
using System.Reflection;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>Rol de seguridad: validaciones, permisos sin duplicados y desactivación.</summary>
public sealed class RolTests
{

    [Fact]
    public void Rol_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El nombre del rol es obligatorio", Assert.Throws<DomainException>(() => Rol.Crear("  ", [Permisos.ClientesConsultar])).Message);
        Assert.Contains("El rol debe tener al menos un permiso", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", [])).Message);
        Assert.Contains("El rol debe tener al menos un permiso", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["   "])).Message);
        Assert.Contains("El permiso 'PERMISO_INEXISTENTE_X' no existe en el catálogo", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["PERMISO_INEXISTENTE_X"])).Message);
    }

    [Fact]
    public void Rol_TienePermiso_YDesactivar()
    {
        var rol = Rol.Crear("Cajero", [Permisos.ClientesConsultar, Permisos.AhorrosOperar], "desc");
        Assert.True(rol.TienePermiso(Permisos.ClientesConsultar));
        Assert.True(rol.TienePermiso("clientes.consultar"));
        Assert.False(rol.TienePermiso(Permisos.CreditosAprobar));
        rol.Desactivar();
        Assert.False(rol.Activo);
        Assert.False(rol.TienePermiso(Permisos.ClientesConsultar));
    }

    [Fact]
    public void Rol_PermisosDuplicadosPorMayusculas_SeUnificanSinDuplicados()
    {
        var r = Rol.Crear("Oficial", ["clientes.crear", "CLIENTES.CREAR", "Clientes.Crear"]);
        Assert.Single(r.Permisos);
        Assert.True(r.TienePermiso("CLIENTES.CREAR"));
    }
}
