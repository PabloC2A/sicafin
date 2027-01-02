using System.Net;
using Dapper;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Tesoreria;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Tesoreria;

[Trait("Categoria", "Integracion")]
public sealed class ListadoTesoreriaIntegracionPruebas : BaseDePrueba
{
    [Theory]
    [InlineData("ListarEntidadesSfn")]
    [InlineData("ListarCuentasInstitucionales")]
    [InlineData("ListarOrdenesTesoreria")]
    [InlineData("ListarConciliacionesBancarias")]
    [InlineData("ListarInversiones")]
    public void ExponeListadosUnariosAditivos(string operacion)
    {
        var metodo = Assert.Single(ServicioTesoreriaEInversiones.Descriptor.Methods, m => m.Name == operacion);
        Assert.False(metodo.IsClientStreaming);
        Assert.False(metodo.IsServerStreaming);
        Assert.NotNull(metodo.InputType.FindFieldByName("pagina"));
        Assert.NotNull(metodo.OutputType.FindFieldByName("total_registros"));
    }

    [Fact]
    public async Task CincoConsultasAislanPermisosYFiltranPorPaginaEnGrpcReal()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero));
        var actor = Guid.CreateVersion7();
        var persona = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        string token = SesionActual.GenerarTokenOpaco();
        string huella = SesionActual.CalcularHuellaToken(token);
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        ManejadoresDeTipo.Registrar();
        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
              fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
              actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@persona, 'N', 'C', '1700000082', 'Operador', 'Tesorería', '1990-01-01', 'M', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @persona, 'tesoreria.listados', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo',
              'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @actor, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Prueba local', 'EXITO', @huella);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'TES_LISTADOS');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, @rol, '2020-01-01', @sistema);
            """, new { persona, actor, rol, sesionId, huella, sistema = SesionActual.UsuarioSistemaId }, cancellationToken: ct));

        var fabrica = CrearFabricaOperativaConSesionActual();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(config => config.Listen(IPAddress.Loopback, 0, punto => punto.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc(opciones =>
        {
            opciones.EnableDetailedErrors = false;
            opciones.MaxReceiveMessageSize = opciones.MaxSendMessageSize = 1024 * 1024;
            opciones.Interceptors.Add<ValidadorSesion>();
        });
        builder.Services.AddRateLimiter(opciones => opciones.AddPolicy(ServidorGrpc.PoliticaTasaCriticos,
            static _ => System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("tesoreria-pruebas")));
        builder.Services.AddSingleton<TimeProvider>(reloj);
        builder.Services.AddSingleton(fabrica);
        builder.Services.AddScoped<ConsultaSql>();
        builder.Services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        builder.Services.AddScoped<ITraductorErrores, TraductorErrores>();
        builder.Services.AddSingleton<IRepositorioValidacionSesion, RepositorioValidacionSesion>();
        builder.Services.AddSingleton<ISesion, SesionActual>();
        builder.Services.AddSingleton<ValidadorSesion>();
        var modulo = new ModuloTesoreriaEInversiones();
        modulo.RegistrarServicios(builder.Services, builder.Configuration);
        // Las operaciones existentes de escritura no se resuelven en el host de lectura.
        builder.Services.AddScoped(sp => new TesoreriaEInversionesGrpc(sp.GetRequiredService<ServicioConciliarCuentaBancaria>(),
            servicioListado: sp.GetRequiredService<ServicioListarTesoreria>()));

        await using WebApplication app = builder.Build();
        app.UseRateLimiter();
        modulo.MapearEndpoints(app);
        await app.StartAsync(ct);
        try
        {
            app.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(sesionId);
            using var handler = new SocketsHttpHandler { UseProxy = false };
            using var canal = GrpcChannel.ForAddress(app.Urls.Single(), new GrpcChannelOptions
            {
                HttpHandler = handler,
                MaxReceiveMessageSize = 1024 * 1024,
                MaxSendMessageSize = 1024 * 1024,
            });
            var cliente = new ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient(canal);
            var acceso = new Metadata { { "sicafin-sesion", token } };
            async Task<ListadoTesoreriaRespuesta> InvocarAsync(
                int recurso, string busqueda, string estado, string tipo, string entidadSfnId, string cuentaInstId, int pagina, Metadata? metadata, string periodo = "", int tamanoPagina = 0)
            {
                var plazo = TimeProvider.System.GetUtcNow().AddSeconds(60).UtcDateTime;
                using AsyncUnaryCall<ListadoTesoreriaRespuesta> llamada = recurso switch
                {
                    0 => cliente.ListarEntidadesSfnAsync(new ListarEntidadesSfnSolicitud { Busqueda = busqueda, Estado = estado, Tipo = tipo, EntidadSfnId = entidadSfnId, CuentaInstId = cuentaInstId, Periodo = periodo, Pagina = pagina, TamanoPagina = tamanoPagina }, metadata, plazo, ct),
                    1 => cliente.ListarCuentasInstitucionalesAsync(new ListarCuentasInstitucionalesSolicitud { Busqueda = busqueda, Estado = estado, Tipo = tipo, EntidadSfnId = entidadSfnId, CuentaInstId = cuentaInstId, Periodo = periodo, Pagina = pagina, TamanoPagina = tamanoPagina }, metadata, plazo, ct),
                    2 => cliente.ListarOrdenesTesoreriaAsync(new ListarOrdenesTesoreriaSolicitud { Busqueda = busqueda, Estado = estado, Tipo = tipo, EntidadSfnId = entidadSfnId, CuentaInstId = cuentaInstId, Periodo = periodo, Pagina = pagina, TamanoPagina = tamanoPagina }, metadata, plazo, ct),
                    3 => cliente.ListarConciliacionesBancariasAsync(new ListarConciliacionesBancariasSolicitud { Busqueda = busqueda, Estado = estado, Tipo = tipo, EntidadSfnId = entidadSfnId, CuentaInstId = cuentaInstId, Periodo = periodo, Pagina = pagina, TamanoPagina = tamanoPagina }, metadata, plazo, ct),
                    _ => cliente.ListarInversionesAsync(new ListarInversionesSolicitud { Busqueda = busqueda, Estado = estado, Tipo = tipo, EntidadSfnId = entidadSfnId, CuentaInstId = cuentaInstId, Periodo = periodo, Pagina = pagina, TamanoPagina = tamanoPagina }, metadata, plazo, ct),
                };
                return await llamada.ResponseAsync;
            }

            async Task HabilitarAsync(string permiso)
            {
                await cn.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
                    new { rol, permiso }, cancellationToken: ct));
            }

            for (int recurso = 0; recurso < 5; recurso++)
            {
                ListadoTesoreriaRespuesta denegada = await InvocarAsync(recurso, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, acceso);
                Assert.False(denegada.Exito);
                Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
                Assert.Equal(TipoError.Funcional, denegada.Error.Tipo);
                Assert.Empty(denegada.Filas);
            }

            var anonima = await Assert.ThrowsAsync<RpcException>(() => InvocarAsync(0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, null));
            Assert.Equal(StatusCode.Unauthenticated, anonima.StatusCode);
            await HabilitarAsync(CatalogoPermisos.ConciliarCuentaBancaria);
            await HabilitarAsync(CatalogoPermisos.RegistrarInversion);
            await HabilitarAsync(CatalogoPermisos.RegistrarOrdenDeIngreso);
            for (int recurso = 0; recurso < 5; recurso++)
            {
                ListadoTesoreriaRespuesta vacia = await InvocarAsync(recurso, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, acceso);
                Assert.True(vacia.Exito, vacia.Error?.Mensaje);
                Assert.Equal(0L, vacia.TotalRegistros);
                Assert.Equal(1, vacia.Pagina);
                Assert.Empty(vacia.Filas);
            }

            Guid entidad = Guid.CreateVersion7();
            Guid cuenta = Guid.CreateVersion7();
            Guid ejercicio = Guid.CreateVersion7();
            Guid periodo = Guid.CreateVersion7();
            await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicio, 2090, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@periodo, @ejercicio, 2, 'ABIERTO');

            INSERT INTO tes_entidad_sfn (entidad_sfn_id, persona_id, tipo, codigo_entidad)
            VALUES (@entidad, @persona, 'BANCO', 'TES-PAG00');
            INSERT INTO tes_cuenta_institucional (cuenta_inst_id, entidad_sfn_id, numero, tipo, firmas_autorizadas, cuenta_contable_id)
            VALUES (@cuenta, @entidad, '156900001234', 'AHORROS', 'Dato no proyectado', @cuentaContable);

            -- Esta copia prepara órdenes contabilizadas sin ejecutar los flujos de ventanilla,
            -- que tienen su propia cobertura de escritura.
            DROP TRIGGER trg_con_asiento_contable__estado_inicial;
            DROP TRIGGER trg_tes_transaccion__turno_segun_efectivo;
            """, new
            {
                entidad,
                cuenta,
                ejercicio,
                periodo,
                persona,
                cuentaContable = SemillaContablePrueba.CuentaBancos110310,
            }, cancellationToken: ct));

            for (int i = 1; i <= 9; i++)
            {
                await cn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO tes_entidad_sfn (entidad_sfn_id, persona_id, tipo, codigo_entidad)
                VALUES (@otraEntidad, @persona, 'BANCO', @codigo);
                INSERT INTO tes_cuenta_institucional (cuenta_inst_id, entidad_sfn_id, numero, tipo, firmas_autorizadas, cuenta_contable_id)
                VALUES (@otraCuenta, @entidad, @numero, 'AHORROS', 'No proyectar', @cuentaContable);
                INSERT INTO tes_conciliacion_bancaria (conciliacion_id, cuenta_inst_id, periodo, saldo_estado_cuenta,
                    saldo_libros, diferencia, elaborado_por)
                VALUES (@conciliacion, @cuenta, @mes, 1500, 1499, 1, @sistema);
                INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen,
                    glosa, total_debe, total_haber, estado, elaborado_por, hash_registro)
                VALUES (@asiento, @codigo, @periodo, '2090-02-01', 'DIARIO', 'AUTOMATICO',
                    'Órdenes de prueba de Tesorería', 1000, 1000, 'APROBADO', @sistema, @hash);
                INSERT INTO tes_transaccion (transaccion_id, comprobante, tipo_id, fecha_contable, fecha_hora_real,
                    valor, estado, registrado_por, asiento_id, hash_registro)
                VALUES (@orden, @codigo, @tipoOrden, '2090-02-01', '2090-02-01T10:00:00.000Z',
                    1000, 'V', @sistema, @asiento, @hash);
                INSERT INTO tes_inversion (inversion_id, entidad_sfn_id, tipo, monto, tasa, apertura, vencimiento, estado)
                VALUES (@inversion, @entidad, 'PLAZO_FIJO', 3000, 1000, '2090-02-01', '2090-03-01', 'VIGENTE');
                """, new
                {
                    persona,
                    entidad,
                    cuenta,
                    periodo,
                    sistema = SesionActual.UsuarioSistemaId,
                    otraEntidad = Guid.CreateVersion7(),
                    otraCuenta = Guid.CreateVersion7(),
                    conciliacion = Guid.CreateVersion7(),
                    asiento = Guid.CreateVersion7(),
                    orden = Guid.CreateVersion7(),
                    inversion = Guid.CreateVersion7(),
                    codigo = $"TES-PAG{i:00}",
                    numero = $"1569000012{i:00}",
                    mes = $"2090-{i:00}",
                    hash = new string('0', 64),
                    tipoOrden = SemillaContablePrueba.TipoOrdenIngreso,
                    cuentaContable = SemillaContablePrueba.CuentaBancos110310,
                }, cancellationToken: ct));
            }

            (string Busqueda, string Estado, string Tipo, string EntidadSfnId, string CuentaInstId)[] filtros =
            [
                ("TES-PAG", "REGISTRADA", string.Empty, string.Empty, string.Empty),
                ("Tesorería", "REGISTRADA", string.Empty, entidad.ToString("D"), string.Empty),
                ("órdenes de prueba", "V", "ORDEN_INGRESO", string.Empty, string.Empty),
                (string.Empty, "PENDIENTE", string.Empty, string.Empty, cuenta.ToString("D")),
                ("tes-pag00", "VIGENTE", string.Empty, entidad.ToString("D"), string.Empty),
            ];
            for (int recurso = 0; recurso < 5; recurso++)
            {
                var f = filtros[recurso];
                long total = recurso < 2 ? 10 : 9;
                ListadoTesoreriaRespuesta primera = await InvocarAsync(recurso, f.Busqueda, f.Estado, f.Tipo, f.EntidadSfnId, f.CuentaInstId, 0, acceso);
                Assert.True(primera.Exito, primera.Error?.Mensaje);
                Assert.Equal(total, primera.TotalRegistros);
                Assert.Equal(8, primera.Filas.Count);
                Assert.Equal(1, primera.Pagina);
                ListadoTesoreriaRespuesta segunda = await InvocarAsync(recurso, f.Busqueda, f.Estado, f.Tipo, f.EntidadSfnId, f.CuentaInstId, 2, acceso);
                Assert.Equal((int)(total - 8), segunda.Filas.Count);
                Assert.Equal(2, segunda.Pagina);
                Assert.Empty(primera.Filas.Select(x => x.Id).Intersect(segunda.Filas.Select(x => x.Id)));
                ListadoTesoreriaRespuesta fuera = await InvocarAsync(recurso, f.Busqueda, f.Estado, f.Tipo, f.EntidadSfnId, f.CuentaInstId, 99, acceso);
                Assert.True(fuera.Exito, fuera.Error?.Mensaje);
                Assert.Equal(total, fuera.TotalRegistros);
                Assert.Equal(2, fuera.Pagina);
                Assert.Equal((int)(total - 8), fuera.Filas.Count);
            }

            Assert.Empty((await InvocarAsync(0, "1700000082", "", "", "", "", 0, acceso)).Filas);
            await HabilitarAsync("d3.registrar_persona");
            Assert.Equal(10, (await InvocarAsync(0, "1700000082", "", "", "", "", 0, acceso)).TotalRegistros);
            Assert.Empty((await InvocarAsync(0, "170000008", "", "", "", "", 0, acceso)).Filas);
            var cuentaEncontrada = Assert.Single((await InvocarAsync(1, "156900001234", "", "", "", "", 0, acceso)).Filas);
            Assert.Equal("••••1234", cuentaEncontrada.Referencia);
            Assert.Empty((await InvocarAsync(1, "15690000", "", "", "", "", 0, acceso)).Filas);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", (await InvocarAsync(2, "", "", "ORDEN_PAGO", "", "", 0, acceso)).Error.Codigo);
            Assert.Equal("2090-04", Assert.Single((await InvocarAsync(3, "", "PENDIENTE", "", "", cuenta.ToString("D"), 0, acceso, periodo: "2090-04")).Filas).Periodo);
            Assert.Equal("E-TES-LISTADO-FILTRO", (await InvocarAsync(4, "", "", "", "", "", 0, acceso, tamanoPagina: 9)).Error.Codigo);
        }
        finally
        {
            using var cierre = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await app.StopAsync(cierre.Token);
        }
    }
}
