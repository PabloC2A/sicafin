using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.ProcesosProgramados;
using SICAFIN.Servicio.Sesion;
using static SICAFIN.Pruebas.Regulacion.ServicioDefinirProductoDeAhorroPruebas;

namespace SICAFIN.Pruebas.ProcesosProgramados;

/// <summary>Sellar bitácora.</summary>
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-61")]
public sealed class ServicioSellarBitacoraPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private DateOnly? _fechaSemillaCache;
    private DateOnly FechaSemilla => _fechaSemillaCache ??= ResolverFechaSemilla();
    private string FechaSemillaTexto => FechaSemilla.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    private DateTimeOffset InstanteEmision => new(FechaSemilla.AddDays(1).ToDateTime(new TimeOnly(23, 59, 0)), TimeSpan.Zero);

    private DateOnly ResolverFechaSemilla()
    {
        using var cn = AbrirConexion();
        var fecha = cn.ExecuteScalar<string>("SELECT substr(MIN(fecha_hora_utc), 1, 10) FROM aud_bitacora_auditoria;");
        return DateOnly.ParseExact(fecha!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-1")]
    [Trait("Criterio", "SCRUM-61/CA-4")]
    public async Task SellarDia_ComoSistemaEnFechaSembrada_SellaEventosArchivaComprobanteYMantieneCadena()
    {
        var ct = TestContext.Current.CancellationToken;
        long eventosSembrados;
        using (var cnInicial = AbrirConexion())
        {
            eventosSembrados = cnInicial.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
        }

        var rutaManifiesto = Path.Combine(RutasRepositorio.Raiz, "database", "sqlite", "manifiesto.json");
        using var manifiesto = JsonDocument.Parse(await File.ReadAllBytesAsync(rutaManifiesto, ct));
        var esperados = manifiesto.RootElement.GetProperty("conteos").GetProperty("bitacora_inicial").GetInt64();
        Assert.True(esperados > 0);
        Assert.Equal(esperados, eventosSembrados);

        var reloj = new FakeTimeProvider(InstanteEmision);
        var servicio = CrearServicio(reloj);
        var comando = new SellarBitacoraComando(Guid.CreateVersion7(), FechaSemilla);

        RespuestaAplicacion<SelloBitacoraDto> respuesta;
        using (new SesionActual().AmbitoSistema())
        {
            respuesta = await servicio.SellarDia(comando, ct);
        }

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var dto = Assert.IsType<SelloBitacoraDto>(respuesta.Datos);
        Assert.Equal(7, dto.SelloId.Version);
        Assert.Equal(FechaSemilla, dto.Fecha);
        Assert.Equal(1L, dto.EventoDesde);
        Assert.Equal(eventosSembrados, dto.EventoHasta);
        Assert.Equal((int)eventosSembrados, dto.CantidadEventos);
        Assert.Equal(64, dto.HashRaiz.Length);
        Assert.Equal(InstanteEmision, dto.EmitidoEnUtc);

        using var cn = AbrirConexion();
        var filaSello = cn.QuerySingle<(string Fecha, long Desde, long Hasta, string HashRaiz, string ArchivoId)>(
            "SELECT fecha, evento_desde, evento_hasta, hash_raiz, archivo_id FROM aud_sello_bitacora WHERE sello_id = @id;",
            new { id = dto.SelloId.ToString("D") });
        Assert.Equal((FechaSemillaTexto, 1L, eventosSembrados, dto.HashRaiz, dto.ComprobanteArchivoId.ToString("D")), filaSello);

        var filaArchivo = cn.QuerySingle<(string Nombre, string Tipo, string Clasificacion, string Huella, long Tamano, string RegistradoPor)>(
            "SELECT nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_por FROM cmp_archivo_digital WHERE archivo_id = @id;",
            new { id = dto.ComprobanteArchivoId.ToString("D") });
        Assert.Equal(
            (dto.ComprobanteNombre, "EVIDENCIA", "INTERNA", dto.ComprobanteHuellaSha256, dto.ComprobanteTamanoBytes, SesionActual.UsuarioSistemaId.ToString("D")),
            filaArchivo);

        var almacen = new AlmacenArchivoDigitalLocal(CarpetaArchivos());
        var bytes = await almacen.Leer(dto.ComprobanteArchivoId, ct);
        Assert.NotNull(bytes);
        Assert.Equal(dto.ComprobanteHuellaSha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(dto.HashRaiz, json.RootElement.GetProperty("hashRaiz").GetString());
        Assert.Equal((int)eventosSembrados, json.RootElement.GetProperty("cantidadEventos").GetInt32());

        Assert.Equal(eventosSembrados, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE sello_id = @id;",
            new { id = dto.SelloId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-1")]
    [Trait("Criterio", "SCRUM-61/CA-4")]
    public async Task SellarDia_PorRangosDisjuntosYSinFechaExplicita_UsaRelojYSellaExacto()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(FechaSemilla.ToDateTime(new TimeOnly(23, 59, 0)), TimeSpan.Zero));
        var admin = SembrarUsuario(RolAdminId, concederPermiso: true, "1710006101", "admin.d15");
        var servicio = CrearServicio(reloj);

        using var sesion = Establecer(admin, ["ADMINISTRADOR_SISTEMA"]);
        var primerTramo = await servicio.SellarDia(new(Guid.CreateVersion7(), Fecha: null, EventoDesde: 1, EventoHasta: 300), ct);
        var segundoTramo = await servicio.SellarDia(new(Guid.CreateVersion7(), FechaSemilla, EventoDesde: 301, EventoHasta: 629), ct);

        Assert.True(primerTramo.Exito, primerTramo.Error?.Mensaje);
        Assert.True(segundoTramo.Exito, segundoTramo.Error?.Mensaje);
        Assert.Equal(FechaSemilla, primerTramo.Datos!.Fecha);
        Assert.Equal(300, primerTramo.Datos.CantidadEventos);
        Assert.Equal(329, segundoTramo.Datos!.CantidadEventos);

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_sello_bitacora;"));
        Assert.Equal(629L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE sello_id IN (@s1, @s2);",
            new { s1 = primerTramo.Datos.SelloId.ToString("D"), s2 = segundoTramo.Datos.SelloId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-2")]
    [Trait("Criterio", "SCRUM-61/CA-4")]
    public async Task SellarDia_ReselladoDeDiaORango_RechazaConAud009SinDuplicarNiRomperCadena()
    {
        var ct = TestContext.Current.CancellationToken;
        var servicio = CrearServicio(new FakeTimeProvider(InstanteEmision));
        using var ambito = new SesionActual().AmbitoSistema();

        var inicial = await servicio.SellarDia(new(Guid.CreateVersion7(), FechaSemilla), ct);
        Assert.True(inicial.Exito, inicial.Error?.Mensaje);

        var segundoDia = await servicio.SellarDia(new(Guid.CreateVersion7(), FechaSemilla), ct);
        var segundoRango = await servicio.SellarDia(new(Guid.CreateVersion7(), FechaSemilla, 10, 20), ct);

        VerificarRechazo(segundoDia, "E-AUD-009");
        VerificarRechazo(segundoRango, "E-AUD-009");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_sello_bitacora;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-2")]
    public async Task SellarDia_CadenaRotaEnVista_RechazaConAud008SinEscribir()
    {
        var ct = TestContext.Current.CancellationToken;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                DROP TRIGGER trg_aud_bitacora_auditoria__solo_insercion;
                UPDATE aud_bitacora_auditoria
                SET hash_actual = @alterado
                WHERE evento_id = 10;
                """,
                new { alterado = new string('f', 64) });
        }

        var servicio = CrearServicio(new FakeTimeProvider(InstanteEmision));
        using var ambito = new SesionActual().AmbitoSistema();
        var comando = new SellarBitacoraComando(Guid.CreateVersion7(), FechaSemilla);

        var respuesta = await servicio.SellarDia(comando, ct);

        VerificarRechazo(respuesta, "E-AUD-008");
        using var cnVerif = AbrirConexion();
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_sello_bitacora;"));
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-2")]
    public async Task DisparadoresBase_CadenaConSesionYSelloUnico_LleganComoErrorFuncionalSinSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = SembrarUsuario(RolAdminId, concederPermiso: true, "1710006102", "admin.triggers");
        var servicio = CrearServicio(new FakeTimeProvider(InstanteEmision));

        Guid selloId;
        using (Establecer(admin, ["ADMINISTRADOR_SISTEMA"]))
        {
            var sellado = await servicio.SellarDia(new(Guid.CreateVersion7(), FechaSemilla, 1, 5), ct);
            Assert.True(sellado.Exito, sellado.Error?.Mensaje);
            selloId = sellado.Datos!.SelloId;
        }

        var ejecutor = CrearEjecutor();
        using var sesion = Establecer(admin, ["ADMINISTRADOR_SISTEMA"]);

        // 1. trg_aud_bitacora_auditoria__sello_unico -> E-AUD-009
        var rSelloUnico = await ejecutor.EjecutarParaServicio<int>(
            Guid.CreateVersion7(),
            "ProcesosProgramados.PruebaTriggerSelloUnico",
            "aud_bitacora_auditoria",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "UPDATE aud_bitacora_auditoria SET sello_id = @otro WHERE evento_id = 1;",
                    new { otro = Guid.CreateVersion7() },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<int>("1", 1);
            },
            ct: ct);

        // 2. trg_aud_bitacora_auditoria__cadena -> E-AUD-008
        var rCadena = await ejecutor.EjecutarParaServicio<int>(
            Guid.CreateVersion7(),
            "ProcesosProgramados.PruebaTriggerCadena",
            "aud_bitacora_auditoria",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO aud_bitacora_auditoria (
                        sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id,
                        accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual
                    ) VALUES (
                        @sesion, '01920000-0000-7000-8000-0000000000b1', '2026-12-05T00:00:00.000Z',
                        'aud_rol', 'x', 'INSERT', NULL, '{}', @hashMalo, @hashMalo
                    );
                    """,
                    new { sesion = admin.SesionId, hashMalo = new string('0', 64) },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<int>("1", 1);
            },
            ct: ct);

        // 3. trg_aud_bitacora_auditoria__con_sesion -> E-AUD-014
        var sesionCerradaId = Guid.CreateVersion7();
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            cn.Execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token)
                VALUES (@id, @usuario, '2026-12-04T00:00:00.000Z', '2026-12-04T01:00:00.000Z', '127.0.0.1', 'QA', 'EXITO', @huella);
                """,
                new
                {
                    id = sesionCerradaId.ToString("D"),
                    usuario = admin.UsuarioId.ToString("D"),
                    huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                });
        }

        var rConSesion = await ejecutor.EjecutarParaServicio<int>(
            Guid.CreateVersion7(),
            "ProcesosProgramados.PruebaTriggerConSesion",
            "aud_bitacora_auditoria",
            async (tx, token) =>
            {
                var prev = await tx.Conexion.ExecuteScalarAsync<string>(
                    new CommandDefinition("SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1;", transaction: tx.Transaccion, cancellationToken: token));
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO aud_bitacora_auditoria (
                        sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id,
                        accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual
                    ) VALUES (
                        @sesion, '01920000-0000-7000-8000-0000000000b1', '2026-12-05T00:00:00.000Z',
                        'aud_rol', 'x', 'INSERT', NULL, '{}', @prev,
                        sha256(@prev || '|2026-12-05T00:00:00.000Z|aud_rol|x|INSERT||{}')
                    );
                    """,
                    new { sesion = sesionCerradaId, prev },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<int>("1", 1);
            },
            ct: ct);

        // 4. trg_aud_sello_bitacora__archivo_inmutable -> E-AUD-007
        var rArchivoInmutable = await ejecutor.EjecutarParaServicio<int>(
            Guid.CreateVersion7(),
            "ProcesosProgramados.PruebaTriggerArchivoInmutable",
            "aud_sello_bitacora",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "UPDATE aud_sello_bitacora SET archivo_id = NULL WHERE sello_id = @id;",
                    new { id = selloId },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<int>("1", 1);
            },
            ct: ct);

        VerificarRechazo(rSelloUnico, "E-AUD-009", "aud_bitacora_auditoria");
        VerificarRechazo(rCadena, "E-AUD-008", "aud_bitacora_auditoria");
        VerificarRechazo(rConSesion, "E-AUD-014", "aud_bitacora_auditoria");
        VerificarRechazo(rArchivoInmutable, "E-AUD-007", "aud_sello_bitacora");
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-3")]
    [Trait("Criterio", "SCRUM-61/CA-4")]
    public async Task SellarDia_MismoComandoRepetido_DevuelveOriginalYSinDuplicarYConflictoSiCambiaCarga()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = SembrarUsuario(RolAdminId, concederPermiso: true, "1710006103", "admin.idem");
        var servicio = CrearServicio(new FakeTimeProvider(InstanteEmision));
        var comando = new SellarBitacoraComando(Guid.CreateVersion7(), FechaSemilla);

        using var sesion = Establecer(admin, ["ADMINISTRADOR_SISTEMA"]);
        var original = await servicio.SellarDia(comando, ct);
        var repetido = await servicio.SellarDia(comando, ct);

        Assert.True(original.Exito, original.Error?.Mensaje);
        Assert.True(repetido.Exito, repetido.Error?.Mensaje);
        Assert.Equal(original.Datos, repetido.Datos);

        var conflicto = await servicio.SellarDia(comando with { EventoDesde = 1, EventoHasta = 10 }, ct);
        VerificarRechazo(conflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_sello_bitacora;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-1")]
    [Trait("Criterio", "SCRUM-61/CA-3")]
    public async Task SellarDia_AutorizacionYPermisos_ControlaAccesoYReintentoTrasRevocacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var sinPermiso = SembrarUsuario(RolAdminId, concederPermiso: false, "1710006104", "admin.sinpermiso");
        var auditor = SembrarUsuario(RolAuditorId, concederPermiso: false, "1710006105", "auditor.d15");
        var servicio = CrearServicio(new FakeTimeProvider(InstanteEmision));
        var comando = new SellarBitacoraComando(Guid.CreateVersion7(), FechaSemilla);

        // Sin sesión
        VerificarRechazo(await servicio.SellarDia(comando, ct), "E-SEG-SESION");
        VerificarRechazo(await servicio.ConsultarSellos(FechaSemilla, ct), "E-SEG-SESION");

        // Usuario sin permiso d15.sellar_bitacora
        using (Establecer(sinPermiso, ["ADMINISTRADOR_SISTEMA"]))
        {
            VerificarRechazo(await servicio.SellarDia(comando, ct), "E-SEG-PERMISO-DENEGADO");
            VerificarRechazo(await servicio.ConsultarSellos(FechaSemilla, ct), "E-SEG-PERMISO-DENEGADO");
        }

        // Auditor: solo lectura evaluadora (Auditor=P)
        using (Establecer(auditor, ["AUDITOR"]))
        {
            VerificarRechazo(await servicio.SellarDia(comando, ct), "E-SEG-PERMISO-DENEGADO");
            var consultaAuditor = await servicio.ConsultarSellos(FechaSemilla, ct);
            Assert.True(consultaAuditor.Exito, consultaAuditor.Error?.Mensaje);
            Assert.Empty(consultaAuditor.Datos!);
        }

        // Concede permiso al admin, sella, luego revoca permiso y reintenta mismo comando -> rechazado
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            cn.Execute(
                "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
                new { rol = RolAdminId, permiso = ServicioSellarBitacora.PermisoSellarBitacora });
        }

        using (Establecer(sinPermiso, ["ADMINISTRADOR_SISTEMA"]))
        {
            Assert.True((await servicio.SellarDia(comando, ct)).Exito);

            using (var cn = AbrirConexion())
            {
                SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
                cn.Execute(
                    "UPDATE aud_rol_permiso SET permiso = 'd15.consultar_fixture' WHERE rol_id = @rol AND permiso = @permiso;",
                    new { rol = RolAdminId, permiso = ServicioSellarBitacora.PermisoSellarBitacora });
            }

            VerificarRechazo(await servicio.SellarDia(comando, ct), "E-SEG-PERMISO-DENEGADO");
        }

        using (Establecer(auditor, ["AUDITOR"]))
        {
            var consultaAuditor = await servicio.ConsultarSellos(FechaSemilla, ct);
            Assert.True(consultaAuditor.Exito);
            Assert.Single(consultaAuditor.Datos!);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-61/CA-1")]
    [Trait("Criterio", "SCRUM-61/CA-2")]
    [Trait("Criterio", "SCRUM-61/CA-3")]
    [Trait("Criterio", "SCRUM-61/CA-4")]
    public async Task GrpcYModulo_AutoRegistroMapeaRutasYTraduceSellarYConsultar()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = SembrarUsuario(RolAdminId, concederPermiso: true, "1710006106", "admin.grpc");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AlmacenArchivos:Directorio"] = CarpetaArchivos(),
        });
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabrica());
        builder.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(InstanteEmision));
        await using var app = builder.Build();
        RegistroServicios.Mapear(app, modulos);

        Assert.Contains(modulos, m => m is ModuloProcesosProgramados);
        var rutas = ((IEndpointRouteBuilder)app).DataSources.SelectMany(f => f.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.procesos_programados.v1.ServicioProcesosProgramados/SellarBitacora");
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.procesos_programados.v1.ServicioProcesosProgramados/ConsultarSellosBitacora");

        await using var scope = app.Services.CreateAsyncScope();
        var grpc = ActivatorUtilities.CreateInstance<ProcesosProgramadosGrpc>(scope.ServiceProvider);
        var metodoSellar = typeof(ProcesosProgramadosGrpc).GetMethod(nameof(ProcesosProgramadosGrpc.SellarBitacora))!;
        var metodoConsultar = typeof(ProcesosProgramadosGrpc).GetMethod(nameof(ProcesosProgramadosGrpc.ConsultarSellosBitacora))!;
        var callCtx = new ContextoGrpc(ct);

        using var sesion = Establecer(admin, ["ADMINISTRADOR_SISTEMA"]);

        var cmdId = Guid.CreateVersion7().ToString("D");
        var solicitud = CrearContrato(
            "ProcesosProgramados.SellarBitacoraSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", cmdId))),
            ("fecha", FechaSemillaTexto));

        int eventosEsperados;
        using (var cnConteo = AbrirConexion())
        {
            eventosEsperados = cnConteo.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE substr(fecha_hora_utc, 1, 10) = @fecha;",
                new { fecha = FechaSemillaTexto });
        }

        dynamic tareaSellar = metodoSellar.Invoke(grpc, [solicitud, callCtx])!;
        var respSellar = (IMessage)await tareaSellar;
        Assert.True(LeerCampo<bool>(respSellar, "exito"));
        var selloProto = LeerCampo<IMessage>(respSellar, "sello");
        Assert.Equal(FechaSemillaTexto, LeerCampo<string>(selloProto, "fecha"));
        Assert.Equal(eventosEsperados, LeerCampo<int>(selloProto, "cantidad_eventos"));
        Assert.Equal(64, LeerCampo<string>(selloProto, "hash_raiz").Length);

        // Fecha malformada -> E-AUD-SELLO-FECHA
        var solicitudFechaMala = CrearContrato(
            "ProcesosProgramados.SellarBitacoraSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("fecha", "04/12/2026"));
        dynamic tareaMala = metodoSellar.Invoke(grpc, [solicitudFechaMala, callCtx])!;
        var respMala = (IMessage)await tareaMala;
        Assert.False(LeerCampo<bool>(respMala, "exito"));
        Assert.Equal("E-AUD-SELLO-FECHA", LeerCampo<string>(LeerCampo<IMessage>(respMala, "error"), "codigo"));

        // Consulta gRPC
        var solConsulta = CrearContrato("ProcesosProgramados.ConsultarSellosBitacoraSolicitud", ("fecha", FechaSemillaTexto));
        dynamic tareaConsulta = metodoConsultar.Invoke(grpc, [solConsulta, callCtx])!;
        var respConsulta = (IMessage)await tareaConsulta;
        Assert.True(LeerCampo<bool>(respConsulta, "exito"));
        var lista = respConsulta.Descriptor.FindFieldByName("sellos").Accessor.GetValue(respConsulta) as System.Collections.IList;
        Assert.NotNull(lista);
        Assert.Single(lista);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioSellarBitacora CrearServicio(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        return new ServicioSellarBitacora(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new EventoBitacoraRepositorio(),
            new SelloBitacoraRepositorio(new ConsultaSql(fabrica)),
            new ArchivoDigitalRepositorio(),
            reloj,
            new AlmacenArchivoDigitalLocal(CarpetaArchivos()));
    }

    private EjecutorComandoIdempotente CrearEjecutor()
    {
        var traductor = new TraductorErrores();
        return new EjecutorComandoIdempotente(
            new UnidadDeTrabajo(CrearFabrica(), traductor, TimeProvider.System),
            traductor);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private string CarpetaArchivos() => Path.Combine(CarpetaTemporal, "archivos_digitales");

    private UsuarioPrueba SembrarUsuario(string rolId, bool concederPermiso, string identificacion, string nombreUsuario)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombreUsuario);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Persona', 'Auditoria',
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-04T00:00:00Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-04T00:00:00Z', '127.0.0.1', 'QA', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                usuarioId = usuario.UsuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (concederPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId, permiso = ServicioSellarBitacora.PermisoSellarBitacora },
                tx);
        }

        tx.Commit();
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.Nombre, usuario.SesionId, roles);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigo, string? textoSqlProhibido = null)
    {
        Assert.True(respuesta.EsFallo, $"Se esperaba rechazo {codigo}.");
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(codigo, respuesta.Error.Codigo);
        if (!string.IsNullOrEmpty(textoSqlProhibido))
        {
            Assert.DoesNotContain(textoSqlProhibido, respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed record UsuarioPrueba(Guid UsuarioId, Guid SesionId, string Nombre);

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.procesos_programados.v1.ServicioProcesosProgramados/SellarBitacora";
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
}
