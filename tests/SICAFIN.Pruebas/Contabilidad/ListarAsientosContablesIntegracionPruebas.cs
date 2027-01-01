using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Contabilidad;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Integracion")]
public sealed class ListarAsientosContablesIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task Modulo_ListaAsientosConPermisoFiltrosTotalesYPaginas()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        var ejercicio = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var otroPeriodo = Guid.CreateVersion7();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var token = SesionActual.GenerarTokenOpaco();
        var headers = new Metadata { { "sicafin-sesion", token } };
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 8, 1, 0, TimeSpan.Zero));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0, l => l.Protocols = HttpProtocols.Http2));
        var servicios = builder.Services;
        servicios.AddSingleton<TimeProvider>(reloj);
        new ModuloComun().RegistrarServicios(servicios, builder.Configuration);
        servicios.AddSingleton(_ => CrearFabricaOperativaConSesionActual());
        new ModuloContabilidadYCierre().RegistrarServicios(servicios, builder.Configuration);
        const int limiteMensaje = 32 * 1024 * 1024;
        servicios.AddGrpc(o =>
        {
            o.MaxReceiveMessageSize = limiteMensaje;
            o.MaxSendMessageSize = limiteMensaje;
            o.Interceptors.Add<ValidadorSesion>();
        });
        await using var aplicacion = builder.Build();
        aplicacion.MapGrpcService<ContabilidadYCierreGrpc>();
        using var alcance = aplicacion.Services.CreateScope();
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioListarAsientosContables>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IListarAsientosContablesRepositorio>());

        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@persona, 'N', 'C', '1700000099', 'Contador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
                'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @persona, 'asientos.prueba', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @actor, '2026-11-26T08:00:00.000Z', '127.0.0.1', 'CONTABILIDAD', 'EXITO', @huellaToken);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'CONTABILIDAD_PRUEBA');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, @rol, '2020-01-01', @sistema);
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicio, 2098, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes)
            VALUES (@periodo, @ejercicio, 3), (@otroPeriodo, @ejercicio, 4);
            """, new
        {
            actor,
            persona = Guid.CreateVersion7(),
            sesion,
            huellaToken = SesionActual.CalcularHuellaToken(token),
            rol,
            sistema = SesionActual.UsuarioSistemaId,
            ejercicio,
            periodo,
            otroPeriodo,
        }, cancellationToken: ct));

        await aplicacion.StartAsync(ct);
        try
        {
            aplicacion.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(sesion);
            using var handler = new SocketsHttpHandler { UseProxy = false };
            using var canal = GrpcChannel.ForAddress(aplicacion.Urls.Single(), new GrpcChannelOptions
            {
                HttpHandler = handler,
                MaxReceiveMessageSize = limiteMensaje,
                MaxSendMessageSize = limiteMensaje,
            });
            var cliente = new ServicioContabilidadYCierre.ServicioContabilidadYCierreClient(canal);

            var peticion = new ListarAsientosContablesSolicitud { Periodo = "2098-03" };
            var sinSesion = await Assert.ThrowsAsync<RpcException>(() => ConsultarAsync(peticion, false));
            Assert.Equal(StatusCode.Unauthenticated, sinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", sinSesion.Trailers.GetValue("codigo-error"));
            var denegada = await ConsultarAsync(peticion);
            Assert.False(denegada.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
            Assert.Equal(TipoError.Funcional, denegada.Error.Tipo);
            Assert.Empty(denegada.Filas);
            await cn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);
                """, new { rol, permiso = CatalogoPermisos.CorregirAsiento }, cancellationToken: ct));

            var vacia = await ConsultarAsync(peticion);
            Assert.True(vacia.Exito, vacia.Error?.Mensaje);
            Assert.Equal(0, vacia.TotalRegistros);
            Assert.Equal(1, vacia.Pagina);
            Assert.Empty(vacia.Filas);
            for (var i = 1; i <= 10; i++)
            {
                await cn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen,
                        glosa, total_debe, total_haber, estado, elaborado_por, hash_registro)
                    VALUES (@id, @numero, @periodo, @fecha, 'AJUSTE', 'MANUAL', @glosa,
                        12345, 12345, 'BORRADOR', @actor, @huella);
                    """, new
                {
                    id = Guid.CreateVersion7(),
                    numero = $"AS-PRUEBA-{i:D2}",
                    periodo = i == 10 ? otroPeriodo : periodo,
                    fecha = i == 10 ? "2098-04-10" : "2098-03-10",
                    glosa = i == 10 ? $"Soporte de ejemplo {new string('0', 10)}" : "Provisión mensual",
                    actor = SesionActual.UsuarioSistemaId,
                    huella = new string('a', 64),
                }, cancellationToken: ct));
            }

            peticion.Busqueda = "PROVISIÓN";
            peticion.Estado = "borrador";
            peticion.FechaDesde = "2098-03-10";
            peticion.FechaHasta = "2098-04-10";
            var primera = await ConsultarAsync(peticion);
            Assert.True(primera.Exito, primera.Error?.Mensaje);
            Assert.Equal(9, primera.TotalRegistros);
            Assert.Equal(8, primera.Filas.Count);
            Assert.All(primera.Filas, f =>
            {
                Assert.Equal("2098-03", f.Periodo);
                Assert.Equal("BORRADOR", f.Estado);
                Assert.Equal("Provisión mensual", f.Glosa);
                Assert.Equal(12345, f.TotalDebeCentavos);
                Assert.Equal(12345, f.TotalHaberCentavos);
                Assert.False(f.PuedeAprobar);
                Assert.False(f.PuedeRechazar);
                Assert.True(f.PuedeRevertir);
            });

            peticion.Pagina = 2;
            var segunda = await ConsultarAsync(peticion);
            Assert.Equal(2, segunda.Pagina);
            var fila = Assert.Single(segunda.Filas);
            Assert.DoesNotContain(primera.Filas, f => f.AsientoId == fila.AsientoId);
            peticion.Pagina = 99;
            var fuera = await ConsultarAsync(peticion);
            Assert.True(fuera.Exito);
            Assert.Equal(9, fuera.TotalRegistros);
            Assert.Equal(99, fuera.Pagina);
            Assert.Empty(fuera.Filas);
            peticion.Pagina = 1;
            peticion.Busqueda = "AS-PRUEBA-01";
            Assert.Equal("AS-PRUEBA-01", Assert.Single((await ConsultarAsync(peticion)).Filas).Numero);
            peticion.Periodo = "2098-04";
            peticion.Busqueda = "AS-PRUEBA-10";
            Assert.Equal("Glosa protegida", Assert.Single((await ConsultarAsync(peticion)).Filas).Glosa);
            peticion.Busqueda = "soporte de ejemplo";
            Assert.Empty((await ConsultarAsync(peticion)).Filas);
            peticion.Busqueda = "glosa protegida";
            Assert.Equal("AS-PRUEBA-10", Assert.Single((await ConsultarAsync(peticion)).Filas).Numero);
            peticion.TamanoPagina = -1;
            Assert.Equal("E-CON-LISTADO-FILTRO", (await ConsultarAsync(peticion)).Error.Codigo);

            async Task<ListarAsientosContablesRespuesta> ConsultarAsync(
                ListarAsientosContablesSolicitud solicitud, bool identificada = true)
            {
                using var llamada = cliente.ListarAsientosContablesAsync(solicitud, identificada ? headers : null,
                    deadline: TimeProvider.System.GetUtcNow().AddSeconds(60).UtcDateTime, cancellationToken: ct);
                return await llamada.ResponseAsync;
            }
        }
        finally
        {
            using var cierre = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await aplicacion.StopAsync(cierre.Token);
        }
    }
}
