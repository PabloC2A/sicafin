using Google.Protobuf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "M18")]
public sealed class ReferenciasRegulacionPruebas : BaseDePrueba
{
    [Fact]
    public void ContratoConservaIdentificadorYEtiqueta()
    {
        var original = new ConsultarReferenciasRegulacionRespuesta { Exito = true };
        original.Opciones.Add(new ReferenciaRegulacionDatos { Id = "id", Etiqueta = "Segmento" });
        var copia = ConsultarReferenciasRegulacionRespuesta.Parser.ParseFrom(original.ToByteArray());
        Assert.True(copia.Exito);
        Assert.Equal("id", Assert.Single(copia.Opciones).Id);
        Assert.Equal("Segmento", copia.Opciones[0].Etiqueta);
    }

    [Fact]
    public async Task ConsultaRechazaPermisoAusenteYTipoDesconocido()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var config = new ConfigurationManager();
        new ModuloComun().RegistrarServicios(servicios, config);
        servicios.AddSingleton(fabrica);
        new ModuloNormasYParametros().RegistrarServicios(servicios, config);
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, config);
        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioConsultarReferenciasRegulacion>();
        using var sesion = SesionActual.Establecer(Guid.CreateVersion7(), "prueba", Guid.CreateVersion7(), []);
        var respuesta = await servicio.Consultar("DESCONOCIDO", ct: TestContext.Current.CancellationToken);
        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-REG-REFERENCIA-TIPO", respuesta.Error.Codigo);
        var denegada = await servicio.Consultar("MATRICES", ct: TestContext.Current.CancellationToken);
        Assert.True(denegada.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
    }
}
