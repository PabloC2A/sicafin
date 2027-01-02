using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.AuditoriaInterna;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.AuditoriaInterna;

[Trait("Categoria", "Integracion")]
public sealed class ListadoAuditoriaPruebas : BaseDePrueba
{
    [Theory]
    [InlineData("ListarAuditorias")]
    [InlineData("ListarPlanesAccion")]
    [InlineData("ListarRevisionesCartera")]
    public void ConsultasExponenPaginacionAditiva(string nombre)
    {
        var metodo = Assert.Single(ServicioAuditoriaInterna.Descriptor.Methods, m => m.Name == nombre);
        Assert.NotNull(metodo.InputType.FindFieldByName("pagina"));
        Assert.NotNull(metodo.OutputType.FindFieldByName("total_registros"));
        Assert.False(metodo.IsServerStreaming);
    }

    [Fact]
    public async Task ListadosYSelectorAislanPermisosYMetadatosEnGrpcReal()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero));
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        ManejadoresDeTipo.Registrar();
        using var conexion = AbrirConexion();
        var auditor = await SembrarUsuarioAsync("AUDITOR", "1700000082", "listados.auditor");
        var operador = await SembrarUsuarioAsync("ADMINISTRADOR_SISTEMA", "1710034065", "listados.operador");

        var auditorId = Guid.CreateVersion7().ToString("D");
        var hallazgoId = Guid.CreateVersion7().ToString("D");
        var idAuditoria = Guid.CreateVersion7().ToString("D");
        var idPlan = Guid.CreateVersion7().ToString("D");
        var idRevision = Guid.CreateVersion7().ToString("D");
        await EjecutarAsync("""
            INSERT INTO aud_auditor (auditor_id, persona_id, tipo, registro_calificacion_seps)
            VALUES (@auditorId, @personaAuditor, 'INTERNO', 'SEPS-AI-2026-0120');
            INSERT INTO aud_auditoria (auditoria_id, auditor_id, tipo, periodo_desde)
            VALUES (@idAuditoria, @auditorId, 'INTERNA', '2026-11-01'),
                   (@otraAuditoria, @auditorId, 'INTERNA', '2026-11-02');
            INSERT INTO aud_hallazgo (hallazgo_id, auditoria_id, titulo, condicion, criterio, articulo_id, riesgo, recomendacion)
            VALUES (@hallazgoId, @idAuditoria, 'Arqueo de caja', 'Condición', 'Criterio',
                    '534ecbeb-e014-51b1-9947-096c24433e2b', 'ALTO', 'Recomendación');
            INSERT INTO aud_plan_accion (plan_accion_id, hallazgo_id, accion, responsable_id, fecha_compromiso, estado)
            VALUES (@idPlan, @hallazgoId, 'Revisar conciliación', @responsable, '2026-11-06', 'PENDIENTE'),
                   (@otroPlan, @hallazgoId, 'Conciliar 1710034065 desde oficina', @responsable, '2026-11-07', 'PENDIENTE');
            INSERT INTO cre_revision_cartera (revision_cartera_id, periodicidad, fecha_corte, morosidad_ampliada, cobertura_provisiones, conclusiones)
            VALUES (@idRevision, 'MENSUAL', '2026-11-08', 200000, 300000, 'Revisión de prueba'),
                   (@otraRevision, 'MENSUAL', '2026-11-09', 200000, 300000, 'Otra revisión de prueba');
            """, new
        {
            auditorId,
            personaAuditor = auditor.PersonaId,
            idAuditoria,
            hallazgoId,
            idPlan,
            idRevision,
            otraAuditoria = Guid.CreateVersion7().ToString("D"),
            otroPlan = Guid.CreateVersion7().ToString("D"),
            otraRevision = Guid.CreateVersion7().ToString("D"),
            responsable = operador.UsuarioId,
        });

        SesionDePrueba = operador.SesionId;
        var evidenciaPropia = await SembrarArchivoAsync(operador.UsuarioId, "EVIDENCIA", "CONFIDENCIAL");
        await SembrarArchivoAsync(operador.UsuarioId, "EVIDENCIA", "RESERVADA_PLA");
        await SembrarArchivoAsync(operador.UsuarioId, "INFORME", "CONFIDENCIAL");
        SesionDePrueba = auditor.SesionId;
        await SembrarArchivoAsync(auditor.UsuarioId, "EVIDENCIA", "PUBLICA");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(config => config.Listen(IPAddress.Loopback, 0, p => p.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc(opciones =>
        {
            opciones.EnableDetailedErrors = false;
            opciones.MaxReceiveMessageSize = opciones.MaxSendMessageSize = 1024 * 1024;
            opciones.Interceptors.Add<ValidadorSesion>();
        });
        builder.Services.AddRateLimiter(opciones =>
        {
            opciones.AddPolicy(ServidorGrpc.PoliticaTasaCriticos,
                static _ => System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("listados-auditoria"));
            opciones.AddPolicy(ServidorGrpc.PoliticaTasaAutenticacion,
                static _ => System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("autenticacion-auditoria"));
        });
        builder.Services.AddSingleton<TimeProvider>(reloj);
        var comun = new ModuloComun();
        var moduloSeguridad = new ModuloSeguridadYAdministracion();
        var moduloAuditoria = new ModuloAuditoriaInterna();
        comun.RegistrarServicios(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabricaOperativaConSesionActual());
        moduloSeguridad.RegistrarServicios(builder.Services, builder.Configuration);
        moduloAuditoria.RegistrarServicios(builder.Services, builder.Configuration);
        builder.Services.AddScoped(sp => new AuditoriaInternaGrpc(sp.GetRequiredService<ServicioPlanificarYEjecutarAuditoria>(),
            servicioListado: sp.GetRequiredService<ServicioListarAuditoria>()));

        await using var app = builder.Build();
        app.UseRateLimiter();
        moduloSeguridad.MapearEndpoints(app);
        moduloAuditoria.MapearEndpoints(app);
        await app.StartAsync(ct);
        try
        {
            var validador = app.Services.GetRequiredService<ValidadorSesion>();
            validador.RegistrarActividad(auditor.SesionId);
            validador.RegistrarActividad(operador.SesionId);
            using var handler = new SocketsHttpHandler { UseProxy = false, EnableMultipleHttp2Connections = true };
            using var canal = GrpcChannel.ForAddress(app.Urls.Single(), new GrpcChannelOptions
            {
                HttpHandler = handler,
                MaxReceiveMessageSize = 1024 * 1024,
                MaxSendMessageSize = 1024 * 1024,
            });
            var cliente = new ServicioAuditoriaInterna.ServicioAuditoriaInternaClient(canal);
            var seguridad = new ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient(canal);
            var accesoAuditor = new Metadata { { "sicafin-sesion", auditor.Token } };
            var accesoOperador = new Metadata { { "sicafin-sesion", operador.Token } };
            (Func<string, string, int, int, Metadata?, DateTime?, CancellationToken, AsyncUnaryCall<ListadoAuditoriaRespuesta>> Invocar,
                string Filtro, string Busqueda, string IdEsperado)[] consultas =
            [
                ((b, f, p, t, m, d, c) => cliente.ListarAuditoriasAsync(new ListarAuditoriasSolicitud { Busqueda = b, Filtro = f, Pagina = p, TamanoPagina = t }, m, d, c), "interna", "2026-11-01", idAuditoria),
                ((b, f, p, t, m, d, c) => cliente.ListarPlanesAccionAsync(new ListarPlanesAccionSolicitud { Busqueda = b, Filtro = f, Pagina = p, TamanoPagina = t }, m, d, c), "pendiente", "CONCILIACIÓN", idPlan),
                ((b, f, p, t, m, d, c) => cliente.ListarRevisionesCarteraAsync(new ListarRevisionesCarteraSolicitud { Busqueda = b, Filtro = f, Pagina = p, TamanoPagina = t }, m, d, c), "mensual", "2026-11-08", idRevision),
            ];

            foreach (var (invocar, filtro, busqueda, esperado) in consultas)
            {
                var denegada = await RespuestaAsync(invocar(busqueda, filtro, 0, 1, accesoOperador, Plazo(), ct));
                Assert.False(denegada.Exito);
                Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
                Assert.Empty(denegada.Filas);
                var anonima = await Assert.ThrowsAsync<RpcException>(() => RespuestaAsync(invocar(busqueda, filtro, 0, 1, null, Plazo(), ct)));
                Assert.Equal(StatusCode.Unauthenticated, anonima.StatusCode);

                var filtrada = await RespuestaAsync(invocar(busqueda, filtro, 0, 1, accesoAuditor, Plazo(), ct));
                Assert.True(filtrada.Exito, filtrada.Error?.Mensaje);
                Assert.Equal(1L, filtrada.TotalRegistros);
                Assert.Equal(esperado, Assert.Single(filtrada.Filas).Id);
                Assert.DoesNotContain(esperado, filtrada.Filas[0].Referencia);

                var segunda = await RespuestaAsync(invocar(string.Empty, filtro, 2, 1, accesoAuditor, Plazo(), ct));
                Assert.True(segunda.Exito, segunda.Error?.Mensaje);
                Assert.Equal(2L, segunda.TotalRegistros);
                Assert.Equal(2, segunda.Pagina);
                Assert.Equal(esperado, Assert.Single(segunda.Filas).Id);

                var fuera = await RespuestaAsync(invocar(string.Empty, filtro, 99, 1, accesoAuditor, Plazo(), ct));
                Assert.True(fuera.Exito, fuera.Error?.Mensaje);
                Assert.Equal(2L, fuera.TotalRegistros);
                Assert.Equal(2, fuera.Pagina);
                Assert.Single(fuera.Filas);

                var vacia = await RespuestaAsync(invocar("no-hay-coincidencia", filtro, 1, 1, accesoAuditor, Plazo(), ct));
                Assert.True(vacia.Exito, vacia.Error?.Mensaje);
                Assert.Equal(0L, vacia.TotalRegistros);
                Assert.Empty(vacia.Filas);
                var invalida = await RespuestaAsync(invocar("no-hay-coincidencia", "filtro-invalido", 1, 1, accesoAuditor, Plazo(), ct));
                Assert.False(invalida.Exito);
                Assert.Equal(TipoError.Funcional, invalida.Error.Tipo);
            }

            var sinDigitos = await RespuestaAsync(cliente.ListarPlanesAccionAsync(
                new() { Busqueda = "1710034" }, accesoAuditor, Plazo(), ct));
            Assert.True(sinDigitos.Exito, sinDigitos.Error?.Mensaje);
            Assert.Empty(sinDigitos.Filas);

            var solicitudEvidencia = new ListarEvidenciasIncidenteSolicitud { TamanoPagina = 1 };
            var sinPermiso = await RespuestaAsync(seguridad.ListarEvidenciasIncidenteAsync(solicitudEvidencia, accesoAuditor, Plazo(), ct));
            Assert.False(sinPermiso.Exito);
            Assert.Equal(TipoError.Funcional, sinPermiso.Error.Tipo);
            var evidencias = await RespuestaAsync(seguridad.ListarEvidenciasIncidenteAsync(solicitudEvidencia, accesoOperador, Plazo(), ct));
            Assert.True(evidencias.Exito, evidencias.Error?.Mensaje);
            Assert.Equal(1L, evidencias.TotalRegistros);
            var evidencia = Assert.Single(evidencias.Filas);
            Assert.Equal(evidenciaPropia, evidencia.ArchivoId);
            Assert.Equal("Ref. " + evidenciaPropia[^8..].ToUpperInvariant(), evidencia.Referencia);
            Assert.Equal("2026-11-25T09:00:00.000Z", evidencia.RegistradoEn);

            solicitudEvidencia.Busqueda = "2026-11-25";
            solicitudEvidencia.Pagina = 99;
            var fueraEvidencia = await RespuestaAsync(seguridad.ListarEvidenciasIncidenteAsync(solicitudEvidencia, accesoOperador, Plazo(), ct));
            Assert.True(fueraEvidencia.Exito, fueraEvidencia.Error?.Mensaje);
            Assert.Equal(1L, fueraEvidencia.TotalRegistros);
            Assert.Equal(1, fueraEvidencia.Pagina);
            Assert.Single(fueraEvidencia.Filas);
            solicitudEvidencia.Busqueda = "privado";
            var noBuscaNombre = await RespuestaAsync(seguridad.ListarEvidenciasIncidenteAsync(solicitudEvidencia, accesoOperador, Plazo(), ct));
            Assert.True(noBuscaNombre.Exito, noBuscaNombre.Error?.Mensaje);
            Assert.Equal(0L, noBuscaNombre.TotalRegistros);
        }
        finally
        {
            await app.StopAsync(ct);
        }

        Task<int> EjecutarAsync(string sql, object parametros) =>
            conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct));

        async Task<(string UsuarioId, string PersonaId, Guid SesionId, string Token)> SembrarUsuarioAsync(string rol, string cedula, string nombre)
        {
            var usuario = Guid.CreateVersion7().ToString("D");
            var persona = Guid.CreateVersion7().ToString("D");
            var sesion = Guid.CreateVersion7();
            var token = SesionActual.GenerarTokenOpaco();
            await EjecutarAsync("""
                INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                VALUES (@persona, 'N', 'C', @cedula, 'Usuario', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
                    'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
                INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
                VALUES (@usuario, @persona, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesion, @usuario, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Prueba local', 'EXITO', @huella);
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                SELECT @usuario, rol_id, '2026-01-01', @sistema FROM aud_rol WHERE nombre = @rol;
                """, new
            {
                usuario,
                persona,
                cedula,
                nombre,
                sesion = sesion.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(token),
                rol,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            });
            return (usuario, persona, sesion, token);
        }

        async Task<string> SembrarArchivoAsync(string actor, string tipo, string clase)
        {
            var id = Guid.CreateVersion7().ToString("D");
            await EjecutarAsync("""
                INSERT INTO cmp_archivo_digital (
                    archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_en, registrado_por, politica_retencion_id)
                VALUES (@id, 'C:/privado/1710034065.pdf', @tipo, @clase,
                    '0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef',
                    1234, '2026-11-25T09:00:00.000Z', @actor, '01920000-0000-7000-8000-0000000000b1');
                """, new { id, actor, tipo, clase });
            return id;
        }
    }

    private static DateTime Plazo() => TimeProvider.System.GetUtcNow().AddSeconds(60).UtcDateTime;

    private static async Task<T> RespuestaAsync<T>(AsyncUnaryCall<T> llamada)
    {
        using (llamada)
        {
            return await llamada.ResponseAsync;
        }
    }
}
