using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Reportes;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Integracion")]
public sealed class ListarEmisionesFinancierasIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task Modulo_ListaEmisionesConPermisoPeriodoVersionYPaginas()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        var ejercicio = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var otroPeriodo = Guid.CreateVersion7();
        var representante = Guid.CreateVersion7();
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
        new ModuloReportesEIndicadores().RegistrarServicios(servicios, builder.Configuration);
        const int limiteMensaje = 32 * 1024 * 1024;
        servicios.AddGrpc(o =>
        {
            o.MaxReceiveMessageSize = limiteMensaje;
            o.MaxSendMessageSize = limiteMensaje;
            o.Interceptors.Add<ValidadorSesion>();
        });
        await using var aplicacion = builder.Build();
        aplicacion.MapGrpcService<ReportesEIndicadoresGrpc>();
        using var alcance = aplicacion.Services.CreateScope();
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioListarEmisionesFinancieras>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IListarEmisionesFinancierasRepositorio>());

        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@persona, 'N', 'C', '1700000099', 'Contador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
                'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @persona, 'emisiones.prueba', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @actor, '2026-11-26T08:00:00.000Z', '127.0.0.1', 'REPORTES', 'EXITO', @huellaToken);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'REPORTES_PRUEBA');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, @rol, '2020-01-01', @sistema);
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @persona, 'SOC-EMISIONES-01', '2026-01-01', 'ACTIVO', 1);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES (@representante, @organo, @socio, 'REPRESENTANTE_LEGAL', 'PRINCIPAL', '2026-01-15');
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
            representante,
            socio = Guid.CreateVersion7(),
            organo = Guid.CreateVersion7(),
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
            var cliente = new ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient(canal);

            var peticion = new ListarEmisionesFinancierasSolicitud { Periodo = "2098-03" };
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
                """, new { rol, permiso = CatalogoPermisos.EmitirEstadosFinancieros }, cancellationToken: ct));

            var vacia = await ConsultarAsync(peticion);
            Assert.True(vacia.Exito, vacia.Error?.Mensaje);
            Assert.Equal(0, vacia.TotalRegistros);
            Assert.Equal(1, vacia.Pagina);
            Assert.Empty(vacia.Filas);
            var anterior = Guid.CreateVersion7();
            for (var i = 1; i <= 10; i++)
            {
                await cn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO rep_reporte_emitido (reporte_emitido_id, clase, tipo, tipo_estado, periodo_contable_id,
                        fecha_corte, version, generado, elaborado_por, registros, es_carga_inicial)
                    VALUES (@id, 'NORMATIVO', 'ESTADO_FINANCIERO', 'RESULTADOS', @periodo,
                        @corte, 1, '2026-11-26T08:00:00.000Z', @actor, 12, 0);
                    """, new
                {
                    id = i == 1 ? anterior : Guid.CreateVersion7(),
                    periodo = i == 10 ? otroPeriodo : periodo,
                    corte = i == 10 ? "2098-04-30" : "2098-03-31",
                    actor = SesionActual.UsuarioSistemaId,
                }, cancellationToken: ct));
            }

            peticion.Version = 1;
            var primera = await ConsultarAsync(peticion);
            Assert.True(primera.Exito, primera.Error?.Mensaje);
            Assert.Equal(9, primera.TotalRegistros);
            Assert.Equal(8, primera.Filas.Count);
            Assert.All(primera.Filas, f =>
            {
                Assert.Equal("2098-03", f.Periodo);
                Assert.Equal("RESULTADOS", f.TipoEstado);
                Assert.Equal("GENERADO", f.Estado);
                Assert.Equal("2098-03-31", f.FechaCorte);
                Assert.Equal(1, f.Version);
                Assert.Equal(12, f.CantidadLineas);
            });

            peticion.Pagina = 2;
            var segunda = await ConsultarAsync(peticion);
            Assert.Equal(2, segunda.Pagina);
            var fila = Assert.Single(segunda.Filas);
            Assert.DoesNotContain(primera.Filas, f => f.ReporteEmitidoId == fila.ReporteEmitidoId);
            peticion.Pagina = 99;
            var fuera = await ConsultarAsync(peticion);
            Assert.True(fuera.Exito);
            Assert.Equal(9, fuera.TotalRegistros);
            Assert.Equal(99, fuera.Pagina);
            Assert.Empty(fuera.Filas);
            peticion.Pagina = 1;
            peticion.Periodo = "2098-04";
            Assert.Equal("2098-04", Assert.Single((await ConsultarAsync(peticion)).Filas).Periodo);
            peticion.Version = 2;
            Assert.Empty((await ConsultarAsync(peticion)).Filas);

            var reemplazo = Guid.CreateVersion7();
            await cn.ExecuteAsync(new CommandDefinition("""
                UPDATE rep_reporte_emitido SET estado = 'VALIDADO' WHERE reporte_emitido_id = @anterior;
                UPDATE rep_reporte_emitido SET estado = 'FIRMADO', firmado_contador = @sistema,
                    firmado_representante = @representante WHERE reporte_emitido_id = @anterior;
                INSERT INTO rep_reporte_emitido (reporte_emitido_id, clase, tipo, tipo_estado, periodo_contable_id,
                    fecha_corte, version, reemplaza_emision_id, generado, elaborado_por, registros, es_carga_inicial)
                VALUES (@reemplazo, 'NORMATIVO', 'ESTADO_FINANCIERO', 'RESULTADOS', @periodo,
                    '2098-03-31', 2, @anterior, '2026-11-26T08:00:00.000Z', @sistema, 12, 0);
                """, new { reemplazo, anterior, periodo, representante, sistema = SesionActual.UsuarioSistemaId },
                cancellationToken: ct));
            peticion.Periodo = "2098-03";
            var versionDos = await ConsultarAsync(peticion);
            Assert.True(versionDos.Exito, versionDos.Error?.Mensaje);
            Assert.Equal(1, versionDos.TotalRegistros);
            Assert.Equal(1, versionDos.TotalReemplazos);
            var reemplazada = Assert.Single(versionDos.Filas);
            Assert.Equal(reemplazo.ToString("D"), reemplazada.ReporteEmitidoId);
            Assert.Equal(2, reemplazada.Version);
            peticion.ClearVersion();
            peticion.Periodo = "2098-13";
            Assert.Equal("E-REP-LISTADO-FILTRO", (await ConsultarAsync(peticion)).Error.Codigo);
            peticion.Periodo = "2098-03";
            peticion.TamanoPagina = -1;
            Assert.Equal("E-REP-LISTADO-FILTRO", (await ConsultarAsync(peticion)).Error.Codigo);

            async Task<ListarEmisionesFinancierasRespuesta> ConsultarAsync(
                ListarEmisionesFinancierasSolicitud solicitud, bool identificada = true)
            {
                using var llamada = cliente.ListarEmisionesFinancierasAsync(solicitud, identificada ? headers : null,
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
