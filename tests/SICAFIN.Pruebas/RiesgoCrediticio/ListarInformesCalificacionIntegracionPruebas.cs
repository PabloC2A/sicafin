using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.RiesgoCrediticio;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.RiesgoCrediticio;

[Trait("Categoria", "Integracion")]
public sealed class ListarInformesCalificacionIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task Modulo_ListaInformesConPermisoFiltrosTotalesYPaginas()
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
        new ModuloRiesgoYProvisiones().RegistrarServicios(servicios, builder.Configuration);
        const int limiteMensaje = 32 * 1024 * 1024;
        servicios.AddGrpc(o =>
        {
            o.MaxReceiveMessageSize = limiteMensaje;
            o.MaxSendMessageSize = limiteMensaje;
            o.Interceptors.Add<ValidadorSesion>();
        });
        await using var aplicacion = builder.Build();
        aplicacion.MapGrpcService<RiesgoYProvisionesGrpc>();
        using var alcance = aplicacion.Services.CreateScope();
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioListarInformesCalificacion>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IListarInformesCalificacionRepositorio>());

        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@persona, 'N', 'C', '1700000099', 'Contador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
                'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @persona, 'riesgo.prueba', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @actor, '2026-11-26T08:00:00.000Z', '127.0.0.1', 'RIESGO', 'EXITO', @huellaToken);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'RIESGO_PRUEBA');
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
            var cliente = new ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient(canal);

            var peticion = new ListarInformesCalificacionSolicitud();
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
                """, new { rol, permiso = CatalogoPermisos.ElaborarInformeDeCalificacion }, cancellationToken: ct));

            var vacia = await ConsultarAsync(peticion);
            Assert.True(vacia.Exito, vacia.Error?.Mensaje);
            Assert.Equal(0, vacia.TotalRegistros);
            Assert.Equal(1, vacia.Pagina);
            Assert.Empty(vacia.Filas);
            for (var i = 1; i <= 9; i++)
            {
                var anio = 2090 + (i - 1) / 4;
                var mes = ((i - 1) % 4 + 1) * 3;
                var periodoInforme = Guid.CreateVersion7();
                await cn.ExecuteAsync(new CommandDefinition("""
                    INSERT OR IGNORE INTO con_ejercicio (ejercicio_id, anio, estado)
                    VALUES (@ejercicioInforme, @anio, 'ABIERTO');
                    INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes)
                    SELECT @periodoInforme, ejercicio_id, @mes FROM con_ejercicio WHERE anio = @anio;
                    INSERT INTO cre_informe_calificacion (informe_calificacion_id, periodo_contable_id, fecha_corte, elaborado_por)
                    VALUES (@id, @periodoInforme, @fecha, @actor);
                    """, new
                {
                    ejercicioInforme = Guid.CreateVersion7(),
                    anio,
                    mes,
                    periodoInforme,
                    id = Guid.CreateVersion7(),
                    fecha = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    actor = SesionActual.UsuarioSistemaId,
                }, cancellationToken: ct));
            }

            peticion.Estado = "borrador";
            var primera = await ConsultarAsync(peticion);
            Assert.True(primera.Exito, primera.Error?.Mensaje);
            Assert.Equal(9, primera.TotalRegistros);
            Assert.Equal(8, primera.Filas.Count);
            Assert.Equal("2092-03-31", primera.Filas[0].FechaCorte);
            Assert.All(primera.Filas, f => Assert.Equal("BORRADOR", f.Estado));

            peticion.Pagina = 2;
            var segunda = await ConsultarAsync(peticion);
            var fila = Assert.Single(segunda.Filas);
            Assert.Equal("2090-03-31", fila.FechaCorte);
            Assert.DoesNotContain(primera.Filas, f => f.InformeCalificacionId == fila.InformeCalificacionId);
            peticion.Pagina = 99;
            var fuera = await ConsultarAsync(peticion);
            Assert.True(fuera.Exito);
            Assert.Equal(9, fuera.TotalRegistros);
            Assert.Equal(99, fuera.Pagina);
            Assert.Empty(fuera.Filas);
            peticion.Pagina = 1;
            peticion.Busqueda = "2091-06";
            Assert.Equal("2091-06-30", Assert.Single((await ConsultarAsync(peticion)).Filas).FechaCorte);
            peticion.Estado = "APROBADO";
            Assert.Empty((await ConsultarAsync(peticion)).Filas);
            peticion.Estado = "NO_VALIDO";
            Assert.Equal("E-CRE-INFORME-LISTADO-FILTRO", (await ConsultarAsync(peticion)).Error.Codigo);
            peticion.Estado = "";
            peticion.TamanoPagina = -1;
            Assert.Equal("E-CRE-INFORME-LISTADO-FILTRO", (await ConsultarAsync(peticion)).Error.Codigo);

            async Task<ListarInformesCalificacionRespuesta> ConsultarAsync(
                ListarInformesCalificacionSolicitud solicitud, bool identificada = true)
            {
                using var llamada = cliente.ListarInformesCalificacionAsync(solicitud, identificada ? headers : null,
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
