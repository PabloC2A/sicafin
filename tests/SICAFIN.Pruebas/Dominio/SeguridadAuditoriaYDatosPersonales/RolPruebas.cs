using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-32")]
public sealed class RolPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-3")]
    public void Crear_RolValidoConPermisosEIncompatibilidades_ConstruyeRolYAutorizaMontos()
    {
        var rolId = Guid.CreateVersion7();
        var resultado = Rol.Crear(
            rolId,
            "SUPERVISOR_CAJA",
            [
                new PermisoRol("d1.aprobar_retiro", Dinero.DeDolares(500)),
                new PermisoRol("d13.consultar_bitacora", Dinero.Cero),
            ],
            [Rol.AuditorId, Rol.AuditorId]);

        Assert.True(resultado.EsExito);
        var rol = resultado.Valor;
        Assert.Equal("SUPERVISOR_CAJA", rol.Nombre);
        Assert.Single(rol.RolesIncompatibles);
        Assert.True(rol.EsIncompatibleCon(Rol.AuditorId));

        Assert.True(rol.Puede("d1.aprobar_retiro"));
        Assert.True(rol.Puede("d1.aprobar_retiro", Dinero.DeDolares(500)));
        Assert.False(rol.Puede("d1.aprobar_retiro", Dinero.DeCentavos(50_001)));
        Assert.False(rol.Puede("d1.aprobar_retiro", Dinero.DeCentavos(-1)));
        Assert.False(rol.Puede("permiso.inexistente", Dinero.Cero));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-3")]
    public void Crear_SinPermisosODuplicadosOAutorreferencia_RechazaConEAud019()
    {
        var rolId = Guid.CreateVersion7();

        var sinPermisos = Rol.Crear(rolId, "VACIO", []);
        Assert.True(sinPermisos.EsFallo);
        Assert.Equal("E-AUD-019", sinPermisos.Error.Codigo);

        var duplicado = Rol.Crear(
            rolId,
            "DUPLICADO",
            [
                new PermisoRol("d1.depositar", Dinero.Cero),
                new PermisoRol("d1.depositar", Dinero.DeDolares(100)),
            ]);
        Assert.True(duplicado.EsFallo);
        Assert.Equal("E-AUD-019", duplicado.Error.Codigo);

        var autorreferencia = Rol.Crear(
            rolId,
            "AUTOINCOMPATIBLE",
            [new PermisoRol("d1.depositar", Dinero.Cero)],
            [rolId]);
        Assert.True(autorreferencia.EsFallo);
        Assert.Equal("E-AUD-019", autorreferencia.Error.Codigo);

        var montoNegativo = Rol.Crear(
            rolId,
            "NEGATIVO",
            [new PermisoRol("d1.depositar", Dinero.DeCentavos(-10))]);
        Assert.True(montoNegativo.EsFallo);
        Assert.Equal("E-AUD-019", montoNegativo.Error.Codigo);
    }
}
