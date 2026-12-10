using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.CajaOperativa;
using SICAFIN.Servicio.Sesion;
using static SICAFIN.Pruebas.Regulacion.ServicioDefinirProductoDeAhorroPruebas;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-45")]
public sealed class ServicioAbrirTurnoPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const long Limite = 5_000L;

    [Theory]
    [InlineData(0L)]
    [InlineData(Limite)]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    [Trait("Criterio", "SCRUM-45/CA-6")]
    public async Task AbrirTurno_ConPermisoYFechaAbierta_PersisteYEncadena(long saldo)
    {
        var datos = Preparar();
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, saldo);
        using var sesion = Establecer(datos.Cajero);

        var respuesta = await CrearServicio().AbrirTurno(comando, TestContext.Current.CancellationToken);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var turno = Assert.IsType<TurnoAbiertoDto>(respuesta.Datos);
        Assert.Equal(7, turno.TurnoId.Version);
        Assert.Equal(datos.CajaId, turno.CajaId);
        Assert.Equal(datos.Cajero.Id, turno.CajeroId);
        Assert.Equal(new DateOnly(2026, 11, 26), turno.Fecha);
        Assert.Equal((saldo, saldo, "ABIERTO"), (turno.SaldoInicialCentavos, turno.SaldoSistemaCentavos, turno.Estado));

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string CajaId, string CajeroId, string Fecha, long Inicial, long Sistema, string Estado)>(
            "SELECT caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = turno.TurnoId.ToString("D") });
        Assert.Equal((datos.CajaId.ToString("D"), datos.Cajero.Id.ToString("D"), Fecha, saldo, saldo, "ABIERTO"), fila);
        Assert.Equal(datos.Cajero.Id.ToString("D"), cn.QuerySingle<string>(
            "SELECT s.usuario_id FROM aud_comando_procesado c JOIN aud_sesion_usuario s USING (sesion_usuario_id) WHERE c.comando_id = @id;", new { id = comando.ComandoId.ToString("D") }));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'tes_turno_caja' AND registro_id = @id;",
            new { id = turno.TurnoId.ToString("D") }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData(false, "E-TES-008")]
    [InlineData(true, "E-TES-009")]
    [Trait("Criterio", "SCRUM-45/CA-2")]
    [Trait("Criterio", "SCRUM-45/CA-3")]
    [Trait("Criterio", "SCRUM-45/CA-4")]
    public async Task AbrirTurno_Duplicado_DevuelveErrorFuncionalSinDetalleSql(bool mismoCajero, string codigo)
    {
        var datos = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using (Establecer(datos.Cajero))
        {
            Assert.True((await servicio.AbrirTurno(new(Guid.CreateVersion7(), datos.CajaId, 0L), ct)).Exito);
        }

        using var sesion = Establecer(mismoCajero ? datos.Cajero : datos.OtroCajero);
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), mismoCajero ? datos.OtraCajaId : datos.CajaId, 0L);
        var respuesta = await servicio.AbrirTurno(comando, ct);

        VerificarRechazo(respuesta, codigo);
        Assert.DoesNotContain("tes_turno_caja", respuesta.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        VerificarPersistencia(1, comando.ComandoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-5")]
    public async Task AbrirTurno_MismoComando_DevuelveElOriginalSinDuplicar()
    {
        var datos = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, 100L);
        using var sesion = Establecer(datos.Cajero);

        var primera = await servicio.AbrirTurno(comando, ct);
        var repetida = await servicio.AbrirTurno(comando, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repetida.Exito, repetida.Error?.Mensaje);
        Assert.Equal(primera.Datos, repetida.Datos);
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_turno_caja;"));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(Limite + 1)]
    [Trait("Criterio", "SCRUM-45/CA-7")]
    public async Task AbrirTurno_SaldoFueraDeRango_NoPersiste(long saldo)
    {
        var datos = Preparar();
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, saldo);
        using var sesion = Establecer(datos.Cajero);

        var respuesta = await CrearServicio().AbrirTurno(comando, TestContext.Current.CancellationToken);

        VerificarRechazo(respuesta, "E-TES-TURNO-SALDO-INVALIDO");
        VerificarPersistencia(0, comando.ComandoId);
    }

    [Theory]
    [InlineData(false, "E-TES-TURNO-CAJA-NO-ENCONTRADA")]
    [InlineData(true, "E-TES-TURNO-CAJA-NO-VENTANILLA")]
    [Trait("Criterio", "SCRUM-45/CA-8")]
    public async Task AbrirTurno_CajaNoAdmitida_NoPersiste(bool fondo, string codigo)
    {
        var datos = Preparar();
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), fondo ? datos.FondoId : Guid.CreateVersion7(), 0L);
        using var sesion = Establecer(datos.Cajero);

        var respuesta = await CrearServicio().AbrirTurno(comando, TestContext.Current.CancellationToken);

        VerificarRechazo(respuesta, codigo);
        VerificarPersistencia(0, comando.ComandoId);
    }

    [Theory]
    [InlineData(false, true, "E-SEG-SESION")]
    [InlineData(true, false, "E-SEG-PERMISO-DENEGADO")]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    public async Task AbrirTurno_SinSesionOPermiso_NoPersiste(bool autenticada, bool conPermiso, string codigo)
    {
        var datos = Preparar(conPermiso);
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, 0L);
        using var sesion = autenticada ? Establecer(datos.Cajero) : null;

        var respuesta = await CrearServicio().AbrirTurno(comando, TestContext.Current.CancellationToken);

        VerificarRechazo(respuesta, codigo);
        VerificarPersistencia(0, comando.ComandoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    public async Task AbrirTurno_SinFechaOperativaAbierta_NoUsaElRelojNiPersiste()
    {
        var datos = Preparar(conFecha: false);
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, 0L);
        using var sesion = Establecer(datos.Cajero);

        var respuesta = await CrearServicio().AbrirTurno(comando, TestContext.Current.CancellationToken);

        VerificarRechazo(respuesta, "E-REG-013");
        VerificarPersistencia(0, comando.ComandoId);
    }

    [Theory]
    [InlineData(false, "E-TES-008")]
    [InlineData(true, "E-TES-009")]
    [Trait("Criterio", "SCRUM-45/CA-4")]
    public async Task CandadoSql_RechazaDuplicadoYElEjecutorTraduceSinTextoSql(bool mismoCajero, string codigo)
    {
        var datos = Preparar();
        var ct = TestContext.Current.CancellationToken;
        using (Establecer(datos.Cajero))
        {
            Assert.True((await CrearServicio().AbrirTurno(new(Guid.CreateVersion7(), datos.CajaId, 0L), ct)).Exito);
        }

        var cajero = mismoCajero ? datos.Cajero : datos.OtroCajero;
        var cajaId = mismoCajero ? datos.OtraCajaId : datos.CajaId;
        using var sesion = Establecer(cajero);
        var (ejecutor, usuarios) = CrearEjecutor();
        var id = Guid.CreateVersion7();

        // Ejercita el candado real de almacenamiento sin pasar por el chequeo previo de disponibilidad.
        var rechazo = await ejecutor.EjecutarParaServicio<Guid>(
            id, "CajaOperativa.PruebaCandadoTurno", "tes_turno_caja",
            async (tx, token) =>
            {
                var caja = Assert.IsType<Caja>(await new CajaRepositorio().ObtenerPorId(tx, cajaId, token));
                var usuario = Assert.IsType<Usuario>(await usuarios.ObtenerPorId(tx, cajero.Id, token));
                var turno = caja.AbrirTurno(usuario, Dinero.Cero, new DateOnly(2026, 11, 26)).Valor;
                await new TurnoCajaRepositorio().Insertar(tx, turno, token);
                return new SalidaComando<Guid>(turno.TurnoId.ToString("D"), turno.TurnoId);
            }, ct: ct);

        Assert.True(rechazo.EsFallo);
        Assert.False(rechazo.Error.EsTecnico);
        Assert.Equal(codigo, rechazo.Error.Codigo);
        Assert.DoesNotContain("tes_turno_caja", rechazo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        VerificarPersistencia(1, id);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-5")]
    public async Task AbrirTurno_PermisoRevocado_NoDevuelveResultadoGuardado()
    {
        var datos = Preparar();
        var servicio = CrearServicio();
        var id = Guid.CreateVersion7();
        var comando = new AbrirTurnoComando(id, datos.CajaId, 100L);
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);
        Assert.True((await servicio.AbrirTurno(comando, ct)).Exito);

        using var cn = AbrirConexion();
        Assert.Equal(1, cn.Execute(
            "UPDATE aud_rol_permiso SET permiso = 'd1.consultar_fixture' WHERE rol_id = @rol AND permiso = 'd1.abrir_turno';",
            new { rol = RolCajeroId }));
        var repetida = await servicio.AbrirTurno(comando, ct);

        VerificarRechazo(repetida, "E-SEG-PERMISO-DENEGADO");
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_turno_caja;"));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = id.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-7")]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    public async Task AbrirTurno_AdaptadorGrpc_DistingueSaldoOmitidoDeCero()
    {
        var datos = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(datos.Cajero);
        var id = Guid.CreateVersion7();
        var solicitud = CrearContrato("CajaOperativa.AbrirTurnoSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", id.ToString("D")))),
            ("caja_id", datos.CajaId.ToString("D")));
        var adaptador = new VentanillaGrpc(servicio);
        var metodo = typeof(VentanillaGrpc).GetMethod("AbrirTurno")!;
        var contexto = new ContextoGrpc(TestContext.Current.CancellationToken);

        async Task<IMessage> Invocar()
        {
            dynamic tarea = metodo.Invoke(adaptador, [solicitud, contexto])!;
            return (IMessage)await tarea;
        }

        var rechazo = await Invocar();
        Assert.False(LeerCampo<bool>(rechazo, "exito"));
        Assert.Equal("E-TES-TURNO-SALDO-INVALIDO", LeerCampo<string>(LeerCampo<IMessage>(rechazo, "error"), "codigo"));
        VerificarPersistencia(0, id);

        solicitud.Descriptor.FindFieldByName("saldo_inicial").Accessor.SetValue(solicitud, CrearContrato("Comun.Dinero", ("centavos", 0L)));
        var respuesta = await Invocar();
        Assert.True(LeerCampo<bool>(respuesta, "exito"));
        Assert.Equal(Fecha, LeerCampo<string>(respuesta, "fecha"));
        Assert.Equal(datos.Cajero.Id.ToString("D"), LeerCampo<string>(respuesta, "cajero_id"));
        Assert.Equal(0L, LeerCampo<long>(LeerCampo<IMessage>(respuesta, "saldo_sistema"), "centavos"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-2")]
    public async Task AbrirTurno_ConcurrenteMismaCaja_SoloPersisteUno()
    {
        var datos = Preparar();
        var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ct = TestContext.Current.CancellationToken;

        async Task<RespuestaAplicacion<TurnoAbiertoDto>> AbrirCuandoEsteListo(CajeroPrueba cajero)
        {
            using var sesion = Establecer(cajero);
            var servicio = CrearServicio();
            await inicio.Task.WaitAsync(ct);
            return await servicio.AbrirTurno(new(Guid.CreateVersion7(), datos.CajaId, 0L), ct);
        }

        var primera = AbrirCuandoEsteListo(datos.Cajero);
        var segunda = AbrirCuandoEsteListo(datos.OtroCajero);
        inicio.SetResult();
        var resultados = await Task.WhenAll(primera, segunda);

        Assert.Single(resultados, r => r.Exito);
        VerificarRechazo(Assert.Single(resultados, r => r.EsFallo), "E-TES-008");
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_turno_caja;"));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE operacion = 'D1.AbrirTurno';"));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-5")]
    public async Task AbrirTurno_MismoComandoDeOtroCajeroAutorizado_NoExponeElTurno()
    {
        var datos = Preparar();
        var servicio = CrearServicio();
        var comando = new AbrirTurnoComando(Guid.CreateVersion7(), datos.CajaId, 100L);
        var ct = TestContext.Current.CancellationToken;
        using (Establecer(datos.Cajero))
        {
            Assert.True((await servicio.AbrirTurno(comando, ct)).Exito);
        }

        using var otraSesion = Establecer(datos.OtroCajero);
        var respuesta = await servicio.AbrirTurno(comando, ct);

        VerificarRechazo(respuesta, "E-COM-IDEMPOTENCIA-CONFLICTO");
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_turno_caja;"));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    public async Task AbrirTurno_RegistroDelHost_ResuelveElAdaptadorYMapeaLaRutaGrpc()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration.Sources.Clear();
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabricaParaPruebas());
        await using var aplicacion = builder.Build();
        RegistroServicios.Mapear(aplicacion, modulos);

        Assert.Contains(modulos, modulo => modulo is ModuloVentanilla);
        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(fuente => fuente.Endpoints);
        Assert.Single(rutas.OfType<RouteEndpoint>(), ruta =>
            ruta.RoutePattern.RawText == "/sicafin.caja_operativa.v1.ServicioVentanilla/AbrirTurno");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        Assert.NotNull(ActivatorUtilities.CreateInstance<VentanillaGrpc>(ambito.ServiceProvider));
    }

    private ServicioAbrirTurno CrearServicio()
    {
        var (ejecutor, usuarios) = CrearEjecutor();
        return new ServicioAbrirTurno(
            ejecutor, new CajaRepositorio(), new TurnoCajaRepositorio(), usuarios,
            new SesionUsuarioRepositorio(), new SesionActual());
    }

    private (EjecutorComandoIdempotente Ejecutor, UsuarioRepositorio Usuarios) CrearEjecutor()
    {
        var fabrica = CrearFabricaParaPruebas();

        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);
        return (ejecutor, new UsuarioRepositorio(new ConsultaSql(fabrica)));
    }

    private FabricaConexiones CrearFabricaParaPruebas()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private Escenario Preparar(bool conPermiso = true, bool conFecha = true)
    {
        var cajaId = Guid.CreateVersion7();
        var otraCajaId = Guid.CreateVersion7();
        var fondoId = Guid.CreateVersion7();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO reg_provincia VALUES ('17', 'Pichincha');
            INSERT INTO reg_canton VALUES ('1701', '17', 'Quito');
            INSERT INTO reg_parroquia VALUES ('170101', '1701', 'Centro', 'URBANA');
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
            ) VALUES (
                @institucion, '1790000000001', 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
            );
            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@oficina, @institucion, '170101', 'OF-001', 'Calle Principal 123', 1);
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@caja, @oficina, 'VENTANILLA', @limite), (@otraCaja, @oficina, 'VENTANILLA', @limite),
                   (@fondo, @oficina, 'FONDO', @limite);
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                otraCaja = otraCajaId.ToString("D"),
                fondo = fondoId.ToString("D"),
                limite = Limite,
            }, tx);

        var cajero = SembrarCajero(cn, tx, "cajero.d1", "1710000001");
        var otro = SembrarCajero(cn, tx, "otro.cajero.d1", "1710000002");

        if (conPermiso)
        {
            cn.Execute(
                "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, 'd1.abrir_turno', 0);",
                new { rol = RolCajeroId }, tx);
        }

        if (!conFecha)
        {
            cn.Execute(
                "UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE fecha_negocio = @fecha AND estado = 'ABIERTA';",
                new { fecha = Fecha }, tx);
        }

        tx.Commit();
        return new Escenario(cajaId, otraCajaId, fondoId, cajero, otro);
    }

    private static CajeroPrueba SembrarCajero(SqliteConnection cn, SqliteTransaction tx, string nombre, string documento)
    {
        var cajero = new CajeroPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @persona, 'N', 'C', @documento, 'Ana', 'Cajero', '1992-03-10', 'F', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 90000, 0, @ahora
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (@usuario, @persona, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA', 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuario, @rol, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @usuario, @ahora, '127.0.0.1', 'Caja prueba', 'EXITO', @huella);
            """,
            new
            {
                persona = Guid.CreateVersion7().ToString("D"),
                documento,
                usuario = cajero.Id.ToString("D"),
                nombre,
                rol = RolCajeroId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesion = cajero.SesionId.ToString("D"),
                ahora = Instante,
                huella = Convert.ToHexStringLower(SHA256.HashData(cajero.SesionId.ToByteArray())),
            }, tx);
        return cajero;
    }

    private static IDisposable Establecer(CajeroPrueba cajero) =>
        SesionActual.Establecer(cajero.Id, cajero.Nombre, cajero.SesionId, ["CAJERO"]);

    private static void VerificarRechazo(RespuestaAplicacion<TurnoAbiertoDto> resultado, string codigo)
    {
        Assert.True(resultado.EsFallo);
        Assert.Null(resultado.Datos);
        Assert.False(resultado.Error.EsTecnico);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    private void VerificarPersistencia(long turnos, Guid comandoId)
    {
        using var cn = AbrirConexion();
        Assert.Equal(turnos, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_turno_caja;"));
        Assert.Equal(0, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = comandoId.ToString("D") }));
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.caja_operativa.v1.ServicioVentanilla/AbrirTurno";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => token;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record CajeroPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(Guid CajaId, Guid OtraCajaId, Guid FondoId, CajeroPrueba Cajero, CajeroPrueba OtroCajero);
}
