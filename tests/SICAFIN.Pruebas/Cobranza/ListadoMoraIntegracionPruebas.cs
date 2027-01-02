using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Cobranza;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Cobranza;

[Trait("Categoria", "Integracion")]
public sealed class ListadoMoraIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task ListadoReal_RespetaPermisosBusquedaPaginacionYCuotasVencidas()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var actor = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        var persona = Guid.CreateVersion7();
        var socio = Guid.CreateVersion7();
        var token = SesionActual.GenerarTokenOpaco();
        var headers = new Metadata { { "sicafin-sesion", token } };
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 8, 1, 0, TimeSpan.Zero));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0, l => l.Protocols = HttpProtocols.Http2));
        builder.Services.AddSingleton<TimeProvider>(reloj);
        new ModuloComun().RegistrarServicios(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(_ => CrearFabricaOperativaConSesionActual());
        new ModuloSeguridadYAdministracion().RegistrarServicios(builder.Services, builder.Configuration);
        new ModuloCobranzaYGarantias().RegistrarServicios(builder.Services, builder.Configuration);
        builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter(ServidorGrpc.PoliticaTasaCriticos, politica =>
        {
            politica.PermitLimit = 60;
            politica.Window = TimeSpan.FromMinutes(1);
        }));
        const int limiteMensaje = 32 * 1024 * 1024;
        builder.Services.AddGrpc(o =>
        {
            o.MaxReceiveMessageSize = limiteMensaje;
            o.MaxSendMessageSize = limiteMensaje;
            o.Interceptors.Add<ValidadorSesion>();
        });
        await using var aplicacion = builder.Build();
        aplicacion.UseRouting();
        aplicacion.UseRateLimiter();
        new ModuloCobranzaYGarantias().MapearEndpoints(aplicacion);

        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
              fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
              actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@personaActor, 'N', 'C', '1700000099', 'Operador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z'),
              (@persona, 'N', 'C', '1700000098', 'Ana', 'Pérez', '1990-01-01', 'F', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @personaActor, 'mora.prueba', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @actor, '2026-11-26T08:00:00.000Z', '127.0.0.1', 'COBRANZA', 'EXITO', @huellaToken);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'COBRANZA_PRUEBA');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, @rol, '2020-01-01', @sistema);
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @persona, 'SOC-MORA', '2026-01-01', 'ACTIVO', 0);
            """, new
        {
            actor,
            persona,
            personaActor = Guid.CreateVersion7(),
            sesion,
            huellaToken = SesionActual.CalcularHuellaToken(token),
            rol,
            sistema = SesionActual.UsuarioSistemaId,
            socio
        }, cancellationToken: ct));

        await aplicacion.StartAsync(ct);
        try
        {
            aplicacion.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(sesion);
            using var handler = new SocketsHttpHandler { UseProxy = false, EnableMultipleHttp2Connections = true };
            using var canal = GrpcChannel.ForAddress(aplicacion.Urls.Single(), new GrpcChannelOptions
            {
                HttpHandler = handler,
                MaxReceiveMessageSize = limiteMensaje,
                MaxSendMessageSize = limiteMensaje,
            });
            var cliente = new ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient(canal);
            var peticion = new ListarCreditosEnMoraSolicitud();
            Assert.Equal(StatusCode.Unauthenticated, (await Assert.ThrowsAsync<RpcException>(() => ConsultarAsync(false))).StatusCode);
            var denegada = await ConsultarAsync();
            Assert.False(denegada.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
            await cn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);
                """, new { rol, permiso = CatalogoPermisos.GestionarCobranza }, cancellationToken: ct));

            await cn.ExecuteAsync(new CommandDefinition("""
                PRAGMA foreign_keys = OFF;
                """, cancellationToken: ct));
            for (var i = 1; i <= 10; i++)
            {
                await cn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO cre_solicitud_credito (solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                      destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado)
                    VALUES (@solicitud, @socio, @referencia, @referencia, 20000, 12, 'Prueba', 10000, 0, 0, 'APROBADA');
                    INSERT INTO cre_credito (credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                      periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, destino_financiero, actividad_destino,
                      parroquia_destino_id, fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual, saldo_capital, estado)
                    VALUES (@credito, @operacion, @solicitud, @socio, @referencia, 20000, 12, 'MENSUAL', 'NUEVA',
                      'NACIONAL', 'CONSUMO', 'CONSUMO', 'COMERCIO', '170150', '2026-01-01', '2027-01-01', 1000, 1000, 20000, 'VIGENTE');
                    INSERT INTO cre_cuota_credito (cuota_id, credito_id, numero, vencimiento, capital, interes, capital_pagado, interes_pagado, estado)
                    VALUES (@cuota, @credito, 1, @fecha, 10000, 500, 1000, 0, 'PENDIENTE');
                    """, new
                {
                    socio,
                    solicitud = Guid.CreateVersion7(),
                    credito = Guid.CreateVersion7(),
                    cuota = Guid.CreateVersion7(),
                    referencia = Guid.CreateVersion7(),
                    operacion = $"MORA-{i:D2}",
                    fecha = i == 10 ? "2030-01-01" : "2026-01-02"
                }, cancellationToken: ct));
            }
            await cn.ExecuteAsync(new CommandDefinition("PRAGMA foreign_keys = ON;", cancellationToken: ct));

            peticion.Busqueda = "SOC-MORA";
            var primera = await ConsultarAsync();
            Assert.True(primera.Exito, primera.Error?.Mensaje);
            Assert.Equal(9, primera.TotalRegistros);
            Assert.Equal(8, primera.Creditos.Count);
            Assert.All(primera.Creditos, fila => Assert.Equal(9000, fila.CapitalVencido.Centavos));
            peticion.Pagina = 2;
            var segunda = await ConsultarAsync();
            Assert.Equal("MORA-09", Assert.Single(segunda.Creditos).NumeroOperacion);
            peticion.Pagina = 99;
            var fuera = await ConsultarAsync();
            Assert.True(fuera.Exito);
            Assert.Equal(9, fuera.TotalRegistros);
            Assert.Equal(2, fuera.Pagina);
            Assert.Equal("MORA-09", Assert.Single(fuera.Creditos).NumeroOperacion);
            peticion.Pagina = 1;
            peticion.Busqueda = "PÉREZ";
            Assert.Equal(9, (await ConsultarAsync()).TotalRegistros);
            peticion.Busqueda = "MORA-01";
            Assert.Equal("MORA-01", Assert.Single((await ConsultarAsync()).Creditos).NumeroOperacion);
            peticion.Busqueda = "170000009";
            Assert.Empty((await ConsultarAsync()).Creditos);
            peticion.Busqueda = "ausente";
            Assert.Equal(0, (await ConsultarAsync()).TotalRegistros);
            peticion.TamanoPagina = -1;
            Assert.Equal("E-CRE-MORA-FILTRO", (await ConsultarAsync()).Error.Codigo);

            async Task<ListarCreditosEnMoraRespuesta> ConsultarAsync(bool identificada = true)
            {
                using var llamada = cliente.ListarCreditosEnMoraAsync(peticion, identificada ? headers : null,
                    deadline: TimeProvider.System.GetUtcNow().AddSeconds(60).UtcDateTime, cancellationToken: ct);
                return await llamada.ResponseAsync;
            }
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }
}
