using System.Security.Cryptography;
using System.Text;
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
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.CajaOperativa;
using SICAFIN.Servicio.Sesion;
using static SICAFIN.Pruebas.Regulacion.ServicioDefinirProductoDeAhorroPruebas;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-48")]
public sealed class ServicioCerrarTurnoConArqueoPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const long LimiteCaja = 100_000L;

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-1")]
    [Trait("Criterio", "SCRUM-48/CA-4")]
    [Trait("Criterio", "SCRUM-48/CA-8")]
    public async Task CerrarArqueo_ConFaltanteJustificadoTestigoYActa_CierraTurnoYDejaPendienteYEncadenaBitacora()
    {
        var datos = Preparar(saldoSistemaCentavos: 41_000L, exigeTestigo: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);

        // Ejemplo normativo SAC2020: 3x100 + 5x20 + 7x1 = USD 407 vs USD 410 -> faltante USD 3.
        DetalleConteoEntrada[] detalles =
        [
            new(10_000L, 3),
            new(2_000L, 5),
            new(100L, 7),
        ];

        var previsualizacion = await servicio.Arquear(new ArquearTurnoConsulta(datos.TurnoId, detalles), ct);
        Assert.True(previsualizacion.Exito, previsualizacion.Error?.Mensaje);
        var calculado = Assert.IsType<ArqueoCalculadoDto>(previsualizacion.Datos);
        Assert.Equal(41_000L, calculado.TotalSistemaCentavos);
        Assert.Equal(40_700L, calculado.TotalFisicoCentavos);
        Assert.Equal(-300L, calculado.DiferenciaCentavos);
        Assert.Equal("FALTANTE", calculado.Resultado);
        Assert.True(calculado.ExigeTestigo);
        Assert.True(calculado.RequiereJustificacion);

        var comando = new CerrarTurnoConArqueoComando(
            Guid.CreateVersion7(),
            datos.TurnoId,
            detalles,
            datos.Supervisor.Id,
            "Diferencia por cambio entregado de más; pendiente de regularizar en asiento contable.",
            CrearActaEntrada(datos.PoliticaRetencionId));

        var respuesta = await servicio.CerrarArqueo(comando, ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var cerrado = Assert.IsType<TurnoCerradoConArqueoDto>(respuesta.Datos);
        Assert.Equal("CERRADO", cerrado.EstadoTurno);
        Assert.Equal("CIERRE_DIARIO", cerrado.TipoArqueo);
        Assert.Equal(41_000L, cerrado.TotalSistemaCentavos);
        Assert.Equal(40_700L, cerrado.TotalFisicoCentavos);
        Assert.Equal(-300L, cerrado.DiferenciaCentavos);
        Assert.Equal("FALTANTE", cerrado.Resultado);
        Assert.Equal(datos.Supervisor.Id, cerrado.TestigoId);
        Assert.False(cerrado.ExcepcionSinTestigoRegistrada);
        Assert.True(cerrado.PendienteRegularizar);

        using var cn = AbrirConexion();
        Assert.Equal("CERRADO", cn.QuerySingle<string>(
            "SELECT estado FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = datos.TurnoId.ToString("D") }));
        Assert.Equal(3, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM tes_arqueo_detalle WHERE arqueo_id = @id;",
            new { id = cerrado.ArqueoId.ToString("D") }));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cmp_archivo_digital WHERE archivo_id = @id AND tipo_documental = 'ACTA';",
            new { id = cerrado.ArchivoId.ToString("D") }));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM v_tes_arqueo_pendiente WHERE arqueo_id = @id;",
            new { id = cerrado.ArqueoId.ToString("D") }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData(true, false, "Faltante justificado", "E-TES-011")]
    [InlineData(false, false, "Faltante justificado", "E-TES-007")]
    [InlineData(false, true, null, "E-TES-ARQUEO-JUSTIFICACION-REQUERIDA")]
    [Trait("Criterio", "SCRUM-48/CA-2")]
    public async Task CerrarArqueo_Flujo5aTestigoInvalidoOSinJustificacion_NoCierraTurno(
        bool testigoEsCajero,
        bool usarSupervisor,
        string? justificacion,
        string codigoEsperado)
    {
        var datos = Preparar(saldoSistemaCentavos: 41_000L, exigeTestigo: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);

        Guid? testigoId = testigoEsCajero
            ? datos.Cajero.Id
            : usarSupervisor ? datos.Supervisor.Id : null;

        var comando = new CerrarTurnoConArqueoComando(
            Guid.CreateVersion7(),
            datos.TurnoId,
            [new(10_000L, 4), new(100L, 7)],
            testigoId,
            justificacion,
            CrearActaEntrada(datos.PoliticaRetencionId));

        var respuesta = await servicio.CerrarArqueo(comando, ct);

        VerificarRechazo(respuesta, codigoEsperado);
        using var cn = AbrirConexion();
        Assert.Equal("ABIERTO", cn.QuerySingle<string>(
            "SELECT estado FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = datos.TurnoId.ToString("D") }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_arqueo_caja;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-3")]
    [Trait("Criterio", "SCRUM-48/CA-8")]
    public async Task CerrarArqueo_Flujo5bCajaNoExigeTestigo_CierraYRegistraExcepcionEnBitacora()
    {
        var datos = Preparar(saldoSistemaCentavos: 20_000L, exigeTestigo: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);

        var justificacion = "Excepción R-05 autorizada por gerencia en oficina unipersonal.";
        var comando = new CerrarTurnoConArqueoComando(
            Guid.CreateVersion7(),
            datos.TurnoId,
            [new(2_000L, 10)],
            null,
            justificacion,
            CrearActaEntrada(datos.PoliticaRetencionId));

        var respuesta = await servicio.CerrarArqueo(comando, ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var cerrado = Assert.IsType<TurnoCerradoConArqueoDto>(respuesta.Datos);
        Assert.Equal("CERRADO", cerrado.EstadoTurno);
        Assert.Equal("CUADRA", cerrado.Resultado);
        Assert.Null(cerrado.TestigoId);
        Assert.True(cerrado.ExcepcionSinTestigoRegistrada);
        Assert.False(cerrado.PendienteRegularizar);

        using var cn = AbrirConexion();
        var evento = cn.QuerySingle<(string ValorNuevo, string Motivo)>(
            """
            SELECT valor_nuevo AS ValorNuevo, motivo AS Motivo
            FROM aud_bitacora_auditoria
            WHERE tabla = 'tes_arqueo_caja'
              AND registro_id = @id
              AND valor_nuevo LIKE '%R-05_SIN_TESTIGO_ARQUEO%';
            """,
            new { id = cerrado.ArqueoId.ToString("D") });
        Assert.Contains(datos.Cajero.Id.ToString("D"), evento.ValorNuevo, StringComparison.Ordinal);
        Assert.Contains(Fecha, evento.ValorNuevo, StringComparison.Ordinal);
        Assert.Equal(justificacion, evento.Motivo);
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData(true, "E-TES-011")]
    [InlineData(false, "E-TES-007")]
    [Trait("Criterio", "SCRUM-48/CA-5")]
    public async Task DisparadoresSql_RechazanTestigoInvalidoOExigidoYSeTraducenSinTextoSql(
        bool testigoEsCajero,
        string codigoEsperado)
    {
        var datos = Preparar(saldoSistemaCentavos: 10_000L, exigeTestigo: true);
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);
        var ejecutor = CrearEjecutor();

        // Inserta directamente en tes_arqueo_caja para provocar el disparo real de los triggers SQLite.
        var rechazo = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "CajaOperativa.PruebaDisparadorArqueo",
            "tes_arqueo_caja",
            async (tx, token) =>
            {
                var arqueoId = Guid.CreateVersion7();
                var testigo = testigoEsCajero ? datos.Cajero.Id.ToString("D") : null;
                var realizadoPor = testigoEsCajero ? datos.Supervisor.Id.ToString("D") : datos.Cajero.Id.ToString("D");
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO tes_arqueo_caja (
                        arqueo_id, caja_id, turno_id, tipo, fecha_hora,
                        total_sistema, total_fisico, diferencia, resultado,
                        realizado_por, testigo_id
                    ) VALUES (
                        @arqueoId, @cajaId, @turnoId, 'CIERRE_DIARIO', @fechaHora,
                        10000, 10000, 0, 'CUADRA',
                        @realizadoPor, @testigo
                    );
                    """,
                    new
                    {
                        arqueoId = arqueoId.ToString("D"),
                        cajaId = datos.CajaId.ToString("D"),
                        turnoId = datos.TurnoId.ToString("D"),
                        fechaHora = Instante,
                        realizadoPor,
                        testigo,
                    },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<Guid>(arqueoId.ToString("D"), arqueoId);
            },
            ct: ct);

        Assert.True(rechazo.EsFallo);
        Assert.False(rechazo.Error.EsTecnico);
        Assert.Equal(codigoEsperado, rechazo.Error.Codigo);
        Assert.DoesNotContain("tes_arqueo_caja", rechazo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SELECT", rechazo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-6")]
    public async Task CerrarArqueo_SinTurnoAbiertoDelCajero_RechazaYNoPersiste()
    {
        var datos = Preparar(saldoSistemaCentavos: 10_000L, exigeTestigo: true, abrirTurno: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);

        var comando = new CerrarTurnoConArqueoComando(
            Guid.CreateVersion7(),
            null,
            [new(10_000L, 1)],
            datos.Supervisor.Id,
            null,
            CrearActaEntrada(datos.PoliticaRetencionId));

        var respuesta = await servicio.CerrarArqueo(comando, ct);

        VerificarRechazo(respuesta, "E-TES-SIN-TURNO-ABIERTO");
        using var cn = AbrirConexion();
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_arqueo_caja;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-7")]
    public async Task CerrarArqueo_ComandoRepetido_DevuelveResultadoOriginalSinDuplicar()
    {
        var datos = Preparar(saldoSistemaCentavos: 10_000L, exigeTestigo: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(datos.Cajero);

        var comando = new CerrarTurnoConArqueoComando(
            Guid.CreateVersion7(),
            datos.TurnoId,
            [new(10_000L, 1)],
            datos.Supervisor.Id,
            null,
            CrearActaEntrada(datos.PoliticaRetencionId));

        var primera = await servicio.CerrarArqueo(comando, ct);
        var repetida = await servicio.CerrarArqueo(comando, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repetida.Exito, repetida.Error?.Mensaje);
        Assert.Equal(primera.Datos!.ArqueoId, repetida.Datos!.ArqueoId);
        Assert.Equal(primera.Datos.ArchivoId, repetida.Datos.ArchivoId);
        Assert.Equal(primera.Datos.TotalFisicoCentavos, repetida.Datos.TotalFisicoCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_arqueo_caja;"));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-1")]
    public async Task VentanillaGrpc_YRegistroHost_ExponenArquearYCerrarTurnoConArqueo()
    {
        var datos = Preparar(saldoSistemaCentavos: 10_000L, exigeTestigo: true);
        using var sesion = Establecer(datos.Cajero);
        var ct = TestContext.Current.CancellationToken;

        var adaptador = new VentanillaGrpc(CrearServicioAbrirTurno(), CrearServicio());
        var solicitudArqueo = CrearContrato("CajaOperativa.ArquearTurnoSolicitud",
            ("turno_id", datos.TurnoId.ToString("D")));
        var listaDetalles = (System.Collections.IList)solicitudArqueo.Descriptor.FindFieldByName("detalles").Accessor.GetValue(solicitudArqueo);
        listaDetalles.Add(CrearContrato("CajaOperativa.DetalleConteoContrato",
            ("denominacion", CrearContrato("Comun.Dinero", ("centavos", 10_000L))),
            ("cantidad", 1)));

        var metodoArquear = typeof(VentanillaGrpc).GetMethod("ArquearTurno")!;
        dynamic tareaArqueo = metodoArquear.Invoke(adaptador, [solicitudArqueo, new ContextoGrpc(ct)])!;
        var respuestaArqueo = (IMessage)await tareaArqueo;
        Assert.True(LeerCampo<bool>(respuestaArqueo, "exito"));
        Assert.Equal("CUADRA", LeerCampo<string>(respuestaArqueo, "resultado"));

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

        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(f => f.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Contains(rutas, r => r.RoutePattern.RawText == "/sicafin.caja_operativa.v1.ServicioVentanilla/ArquearTurno");
        Assert.Contains(rutas, r => r.RoutePattern.RawText == "/sicafin.caja_operativa.v1.ServicioVentanilla/CerrarTurnoConArqueo");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        Assert.NotNull(ActivatorUtilities.CreateInstance<VentanillaGrpc>(ambito.ServiceProvider));
    }

    private ServicioCerrarTurnoConArqueo CrearServicio()
    {
        var fabrica = CrearFabricaParaPruebas();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_digitales"));
        return new ServicioCerrarTurnoConArqueo(
            ejecutor,
            uow,
            traductor,
            new TurnoCajaRepositorio(),
            new ArqueoCajaRepositorio(),
            new ArchivoDigitalRepositorio(),
            new InstitucionRepositorio(),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultas),
            new SesionActual(),
            TimeProvider.System,
            almacen);
    }

    private ServicioAbrirTurno CrearServicioAbrirTurno()
    {
        var fabrica = CrearFabricaParaPruebas();
        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);
        return new ServicioAbrirTurno(
            ejecutor,
            new CajaRepositorio(),
            new TurnoCajaRepositorio(),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private EjecutorComandoIdempotente CrearEjecutor()
    {
        var fabrica = CrearFabricaParaPruebas();
        var traductor = new TraductorErrores();
        return new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);
    }

    private FabricaConexiones CrearFabricaParaPruebas()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private Escenario Preparar(long saldoSistemaCentavos, bool exigeTestigo, bool abrirTurno = true)
    {
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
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
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico,
                exige_testigo_arqueo
            ) VALUES (
                @institucion, '1790000000001', 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec',
                @exigeTestigo
            );
            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@oficina, @institucion, '170101', 'OF-001', 'Calle Principal 123', 1);
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@caja, @oficina, 'VENTANILLA', @limite);
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                limite = LimiteCaja,
                exigeTestigo = exigeTestigo ? 1 : 0,
            }, tx);

        var cajero = SembrarUsuario(cn, tx, "cajero.d1.cierre", "1710000011");
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d1.testigo", "1710000012");

        cn.Execute(
            "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, 'd1.cerrar_turno_con_arqueo', 0);",
            new { rol = RolCajeroId }, tx);

        if (abrirTurno)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turno, @caja, @cajero, @fecha, @saldo, @saldo, 'ABIERTO');
                """,
                new
                {
                    turno = turnoId.ToString("D"),
                    caja = cajaId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    fecha = Fecha,
                    saldo = saldoSistemaCentavos,
                }, tx);
        }

        var politicaId = Guid.Parse(cn.QuerySingle<string>(
            "SELECT politica_retencion_id FROM aud_politica_retencion ORDER BY politica_retencion_id ASC LIMIT 1;",
            transaction: tx));

        tx.Commit();
        return new Escenario(cajaId, turnoId, cajero, supervisor, politicaId);
    }

    private static UsuarioPrueba SembrarUsuario(SqliteConnection cn, SqliteTransaction tx, string nombre, string documento)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @persona, 'N', 'C', @documento, 'Ana', 'Ventanilla', '1992-03-10', 'F', 'SOLTERO', 'ECU', 'ECU',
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
                usuario = usuario.Id.ToString("D"),
                nombre,
                rol = RolCajeroId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesion = usuario.SesionId.ToString("D"),
                ahora = Instante,
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            }, tx);
        return usuario;
    }

    private static ActaArqueoEntrada CrearActaEntrada(Guid politicaRetencionId) =>
        new(
            "acta-arqueo-cierre.pdf",
            "INTERNA",
            Encoding.UTF8.GetBytes("%PDF-1.7 Acta de cierre de turno firmada"),
            politicaRetencionId);

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, ["CAJERO"]);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> resultado, string codigo)
    {
        Assert.True(resultado.EsFallo);
        Assert.Null(resultado.Datos);
        Assert.False(resultado.Error.EsTecnico);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.caja_operativa.v1.ServicioVentanilla/ArquearTurno";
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

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(
        Guid CajaId,
        Guid TurnoId,
        UsuarioPrueba Cajero,
        UsuarioPrueba Supervisor,
        Guid PoliticaRetencionId);
}
