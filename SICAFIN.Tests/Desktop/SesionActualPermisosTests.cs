using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop;

public sealed class SesionActualPermisosTests
{
    [Theory]
    [InlineData("CLIENTES.CONSULTAR", true)]
    [InlineData("clientes.consultar", true)]
    [InlineData("clientes.crear", false)]
    [InlineData("clientes", false)]
    public void Tiene_UsaLaMismaComparacionDelRol_SinConcederOtrosPermisos(string solicitado, bool esperado)
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "camila.mendoza", "Camila Mendoza", Guid.NewGuid(),
            "Atención", [Permisos.ClientesConsultar], DateTime.UtcNow));
        Assert.Equal(esperado, sesion.Tiene(solicitado));
        sesion.Cerrar();
        Assert.False(sesion.Tiene(solicitado));
    }
}
