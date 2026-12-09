using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D5;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D5;

[Trait("Historia", "SCRUM-69")]
public sealed class ServicioAnalizarCapacidadDePagoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdTipoRelacionConsanguinidad = Guid.Parse("cd17c017-2625-5d75-9294-f089ebd6c72b");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-1")]
    [Trait("Criterio", "SCRUM-69/CA-7")]
    public async Task FlujoPrincipal_ExpedienteCompleto_RegistraAnalisisPasaAEnAnalisisYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new AnalizarCapacidadPagoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            IngresosCentavos: 120_000,
            GastosCentavos: 40_000,
            DeudasMensualesCentavos: 10_000,
            PuntajeCaracter: 85,
            PuntajeCapacidad: 80,
            PuntajeCapital: 78,
            PuntajeColateral: 82,
            PuntajeCondiciones: 80);

        var respuesta = await servicio.AnalizarParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);

        var dto = Assert.IsType<AnalisisCapacidadPagoDto>(respuesta.Datos);
        Assert.Equal(7, dto.AnalisisId.Version);
        Assert.Equal(escenario.SolicitudId, dto.SolicitudId);
        Assert.Equal(70_000L, dto.CapacidadPagoCentavos);
        Assert.Equal(18_052L, dto.CuotaPropuestaCentavos);
        Assert.Equal(233_767L, dto.RatioEndeudamientoMillonesimas);
        Assert.False(dto.Sobreendeudado);
        Assert.Equal("APROBAR", dto.Recomendacion);
        Assert.False(dto.SocioVinculado);
        Assert.False(dto.RequiereAprobacionVinculados);
        Assert.Equal("EN_ANALISIS", dto.EstadoSolicitud);
        Assert.Equal(escenario.OficialCredito.Id, dto.AnalistaId);
        Assert.Null(dto.ConsultaBuro);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_analisis_credito WHERE analisis_id = @id;",
            new { id = dto.AnalisisId.ToString("D") }));
        Assert.Equal("EN_ANALISIS", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_analisis_credito' AND accion = 'INSERT' AND registro_id = @id;",
            new { id = dto.AnalisisId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-1")]
    public async Task ExpedienteIncompleto_RechazaAnalisisSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = CrearComandoBase(escenario.SolicitudId);
        var respuesta = await servicio.AnalizarParaServicio(comando, ct);

        VerificarRechazo(respuesta, "E-CRE-EXPEDIENTE-INCOMPLETO");

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_analisis_credito;"));
        Assert.Equal("INGRESADA", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-2")]
    public async Task SocioVinculadoPorParentescoConEmpleado_MarcaVinculacionYExigeNivelVinculados()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, vincularConEmpleado: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Verifica también la operación de dominio Persona.EsVinculadaA directamente.
        var personaId = Guid.CreateVersion7();
        var empleadoPersonaId = Guid.CreateVersion7();
        var relacion = new VinculoPersonaEvaluacion(personaId, empleadoPersonaId, "PARIENTE_CONSANGUINIDAD", 2, 4);
        Assert.True(Persona.EsVinculadaA(personaId, new HashSet<Guid> { empleadoPersonaId }, [relacion]));
        Assert.False(Persona.EsVinculadaA(
            personaId,
            new HashSet<Guid> { empleadoPersonaId },
            [new VinculoPersonaEvaluacion(personaId, empleadoPersonaId, "PARIENTE_CONSANGUINIDAD", 5, 4)]));

        var resultado = await servicio.Analizar(CrearComandoBase(escenario.SolicitudId), ct);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);

        var dto = resultado.Valor;
        Assert.True(dto.SocioVinculado);
        Assert.True(dto.RequiereAprobacionVinculados);
        Assert.Equal("APROBAR_CON_CONDICIONES", dto.Recomendacion);
        Assert.Equal("EN_ANALISIS", dto.EstadoSolicitud);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-3")]
    public async Task BuroManual_ConConsentimientoVigenteRegistraYSinConsentimientoRechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var buroEntrada = new ConsultaBuroEntrada(
            Buro: "Equifax Ecuador (consulta manual)",
            FechaUtc: AhoraBaseUtc.AddHours(-1),
            Puntaje: 845,
            DeudaSistemaCentavos: 50_000,
            MaxDiasMora: 0);

        // Sin consentimiento previo del socio -> rechaza.
        var sinConsentimiento = await servicio.AnalizarParaServicio(
            CrearComandoBase(escenario.SolicitudId, buroEntrada),
            ct);
        VerificarRechazo(sinConsentimiento, "E-CRE-BURO-SIN-CONSENTIMIENTO");

        // Otorga consentimiento en per_consentimiento_datos y reintenta con nuevo ComandoId.
        var consentimientoId = Guid.CreateVersion7();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO per_consentimiento_datos (consentimiento_id, persona_id, finalidad, otorgado, fecha)
                VALUES (@id, @personaId, 'Consulta de buró crediticio para originación de crédito', 1, @fecha);
                """,
                new
                {
                    id = consentimientoId.ToString("D"),
                    personaId = escenario.PersonaSocioId.ToString("D"),
                    fecha = AhoraBaseUtc.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                });
        }

        var conConsentimiento = await servicio.AnalizarParaServicio(
            CrearComandoBase(escenario.SolicitudId, buroEntrada with { ConsentimientoId = consentimientoId }),
            ct);
        Assert.True(conConsentimiento.Exito, conConsentimiento.Error?.Mensaje);

        var dto = Assert.IsType<AnalisisCapacidadPagoDto>(conConsentimiento.Datos);
        Assert.NotNull(dto.ConsultaBuro);
        Assert.Equal("Equifax Ecuador (consulta manual)", dto.ConsultaBuro.Buro);
        Assert.Equal(845, dto.ConsultaBuro.Puntaje);
        Assert.Equal(consentimientoId, dto.ConsultaBuro.ConsentimientoId);

        using var cnVerif = AbrirConexion();
        Assert.Equal(1L, cnVerif.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_consulta_buro WHERE analisis_id = @id;",
            new { id = dto.AnalisisId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-4")]
    public async Task DesistirSolicitud_AntesYDuranteAnalisis_TransicionaADesistida()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Rechaza desistimiento sin motivo.
        var sinMotivo = await servicio.DesistirParaServicio(
            new DesistirSolicitudComando(Guid.CreateVersion7(), escenario.SolicitudId, "   "),
            ct);
        VerificarRechazo(sinMotivo, "E-CRE-MOTIVO-DESISTIMIENTO");

        // Desiste antes del análisis (estado INGRESADA).
        var desistirAntes = await servicio.Desistir(
            new DesistirSolicitudComando(Guid.CreateVersion7(), escenario.SolicitudId, "El socio pospone la inversión"),
            ct);
        Assert.True(desistirAntes.EsExito, desistirAntes.EsFallo ? desistirAntes.Error.Mensaje : string.Empty);
        Assert.Equal("DESISTIDA", desistirAntes.Valor.EstadoSolicitud);

        // No permite volver a desistir una solicitud ya DESISTIDA.
        var repetidoEstado = await servicio.DesistirParaServicio(
            new DesistirSolicitudComando(Guid.CreateVersion7(), escenario.SolicitudId, "Otro motivo"),
            ct);
        VerificarRechazo(repetidoEstado, "E-CRE-SOLICITUD-ESTADO");

        // También permite desistir después de pasar a EN_ANALISIS (flujo sobre segunda solicitud).
        var escenarioEnAnalisis = PrepararEscenario(expedienteCompleto: true, sufijo: "B");
        using var sesion2 = Establecer(escenarioEnAnalisis.OficialCredito);
        Assert.True((await servicio.AnalizarParaServicio(CrearComandoBase(escenarioEnAnalisis.SolicitudId), ct)).Exito);

        var desistirEnAnalisis = await servicio.DesistirParaServicio(
            new DesistirSolicitudComando(Guid.CreateVersion7(), escenarioEnAnalisis.SolicitudId, "Socio obtuvo financiamiento alterno"),
            ct);
        Assert.True(desistirEnAnalisis.Exito, desistirEnAnalisis.Error?.Mensaje);
        Assert.Equal("DESISTIDA", desistirEnAnalisis.Datos!.EstadoSolicitud);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-5")]
    public async Task EvaluacionNoUsaGenero_ResultadosIdenticosParaDistintosGeneros()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenarioF = PrepararEscenario(expedienteCompleto: true, generoSocio: "F", sufijo: "F");
        var escenarioM = PrepararEscenario(expedienteCompleto: true, generoSocio: "M", sufijo: "M");
        var servicio = CrearServicio();

        AnalisisCapacidadPagoDto dtoF;
        using (Establecer(escenarioF.OficialCredito))
        {
            var resF = await servicio.AnalizarParaServicio(CrearComandoBase(escenarioF.SolicitudId), ct);
            Assert.True(resF.Exito, resF.Error?.Mensaje);
            dtoF = resF.Datos!;
        }

        AnalisisCapacidadPagoDto dtoM;
        using (Establecer(escenarioM.OficialCredito))
        {
            var resM = await servicio.AnalizarParaServicio(CrearComandoBase(escenarioM.SolicitudId), ct);
            Assert.True(resM.Exito, resM.Error?.Mensaje);
            dtoM = resM.Datos!;
        }

        Assert.Equal(dtoF.CapacidadPagoCentavos, dtoM.CapacidadPagoCentavos);
        Assert.Equal(dtoF.CuotaPropuestaCentavos, dtoM.CuotaPropuestaCentavos);
        Assert.Equal(dtoF.RatioEndeudamientoMillonesimas, dtoM.RatioEndeudamientoMillonesimas);
        Assert.Equal(dtoF.Sobreendeudado, dtoM.Sobreendeudado);
        Assert.Equal(dtoF.Recomendacion, dtoM.Recomendacion);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-6")]
    public async Task Idempotencia_MismoComandoDevuelveOriginalYConflictoConParametrosDistintos()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = CrearComandoBase(escenario.SolicitudId);
        var primero = await servicio.AnalizarParaServicio(comando, ct);
        Assert.True(primero.Exito, primero.Error?.Mensaje);

        var repetido = await servicio.AnalizarParaServicio(comando, ct);
        Assert.True(repetido.Exito, repetido.Error?.Mensaje);
        Assert.Equal(primero.Datos!.AnalisisId, repetido.Datos!.AnalisisId);

        var conflicto = await servicio.AnalizarParaServicio(
            comando with { IngresosCentavos = comando.IngresosCentavos + 10_000 },
            ct);
        VerificarRechazo(conflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_analisis_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-69/CA-7")]
    [Trait("Criterio", "SCRUM-69/CA-1")]
    [Trait("Criterio", "SCRUM-69/CA-4")]
    public async Task DisparadoresRbacYGrpc_ProtegenInmutabilidadNoBorradoActorYAdaptador()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true);
        var servicio = CrearServicio();

        // RBAC: Auditor y Cajero rechazados.
        using (Establecer(escenario.Auditor))
        {
            VerificarRechazo(
                await servicio.AnalizarParaServicio(CrearComandoBase(escenario.SolicitudId), ct),
                "E-SEG-AUDITOR-SOLO-LECTURA");
        }

        using (Establecer(escenario.Cajero))
        {
            VerificarRechazo(
                await servicio.AnalizarParaServicio(CrearComandoBase(escenario.SolicitudId), ct),
                "E-SEG-PERMISO-DENEGADO");
        }

        // Adaptador gRPC vía reflexión (sin using SICAFIN.Contratos) + DI en ModuloCredito.
        var serviciosDi = new ServiceCollection();
        var modulo = new ModuloCredito();
        modulo.RegistrarServicios(serviciosDi, new ConfigurationBuilder().Build());
        Assert.Contains(serviciosDi, d => d.ServiceType == typeof(ServicioAnalizarCapacidadDePago));

        var grpc = new CreditoGrpc(
            CrearServicioExpediente(),
            servicioRecibirSolicitud: null,
            servicioAnalizarCapacidad: servicio);

        string analisisIdTexto;
        using (Establecer(escenario.OficialCredito))
        {
            var req = CrearContrato(
                "D5.AnalizarCapacidadPagoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_id", escenario.SolicitudId.ToString("D")),
                ("ingresos_centavos", 120_000L),
                ("gastos_centavos", 40_000L),
                ("deudas_mensuales_centavos", 10_000L),
                ("puntaje_caracter", 85),
                ("puntaje_capacidad", 80),
                ("puntaje_capital", 78),
                ("puntaje_colateral", 82),
                ("puntaje_condiciones", 80));

            var resp = await InvocarGrpcAsync(grpc, "AnalizarCapacidadPago", req, new ContextoGrpc(ct));
            Assert.True(LeerCampo<bool>(resp, "exito"));
            var analisisMsg = LeerCampo<IMessage>(resp, "analisis");
            analisisIdTexto = LeerCampo<string>(analisisMsg, "analisis_id");
            Assert.False(string.IsNullOrWhiteSpace(analisisIdTexto));

            var reqDesistir = CrearContrato(
                "D5.DesistirSolicitudCreditoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_id", escenario.SolicitudId.ToString("D")),
                ("motivo", "Desistimiento vía gRPC"));

            var respDesistir = await InvocarGrpcAsync(grpc, "DesistirSolicitudCredito", reqDesistir, new ContextoGrpc(ct));
            Assert.True(LeerCampo<bool>(respDesistir, "exito"));
        }

        // Disparadores de SQLite que protegen cre_analisis_credito: E-DAT-002, E-DAT-001, E-SEG-001.
        SesionDePrueba = escenario.OficialCredito.SesionId;
        using (Establecer(escenario.OficialCredito))
        using (var cn = AbrirConexion())
        {
            var exUpdate = Assert.Throws<SqliteException>(() =>
                cn.Execute("UPDATE cre_analisis_credito SET ingresos = 999999 WHERE analisis_id = @id;", new { id = analisisIdTexto }));
            Assert.Contains("E-DAT-002", exUpdate.Message, StringComparison.Ordinal);

            var exDelete = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM cre_analisis_credito WHERE analisis_id = @id;", new { id = analisisIdTexto }));
            Assert.Contains("E-DAT-001", exDelete.Message, StringComparison.Ordinal);

            var exActor = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO cre_analisis_credito (
                        analisis_id, solicitud_id, ingresos, gastos, capacidad_pago, cuota_propuesta,
                        ratio_endeudamiento, sobreendeudado, puntaje_caracter, puntaje_capacidad,
                        puntaje_capital, puntaje_colateral, puntaje_condiciones, recomendacion, analista_id
                    ) VALUES (
                        @id, @solId, 100000, 30000, 70000, 15000, 150000, 0, 80, 80, 80, 80, 80, 'APROBAR', @otroActor
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        solId = escenario.SolicitudId.ToString("D"),
                        otroActor = escenario.Cajero.Id.ToString("D"),
                    }));
            Assert.Contains("E-SEG-001", exActor.Message, StringComparison.Ordinal);

            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }
    }

    private ServicioAnalizarCapacidadDePago CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var docRepo = new DocumentoCreditoRepositorio();

        return new ServicioAnalizarCapacidadDePago(
            ejecutor,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(docRepo),
            new AnalisisCreditoRepositorio(),
            new ProductoCreditoRepositorio(),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private ServicioCompletarExpedienteDeCredito CrearServicioExpediente()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var docRepo = new DocumentoCreditoRepositorio();

        return new ServicioCompletarExpedienteDeCredito(
            ejecutor,
            uow,
            traductor,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(docRepo),
            docRepo,
            new ArchivoDigitalRepositorio(),
            almacen: null,
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj);
    }

    private EscenarioD53 PrepararEscenario(
        bool expedienteCompleto,
        bool vincularConEmpleado = false,
        string generoSocio = "F",
        string sufijo = "A")
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var sufijoNum = sufijo switch
        {
            "A" => "1",
            "B" => "2",
            "F" => "3",
            "M" => "4",
            _ => "9",
        };

        var oficial = SembrarUsuario(cn, tx, $"oficial.d53.{sufijo}", $"1760000{sufijoNum}01", IdRolOficialCredito, "OFICIAL_CREDITO");
        var auditor = SembrarUsuario(cn, tx, $"auditor.d53.{sufijo}", $"1760000{sufijoNum}02", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, $"cajero.d53.{sufijo}", $"1760000{sufijoNum}03", IdRolCajero, "CAJERO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new
            {
                rol = IdRolOficialCredito.ToString("D"),
                permiso = ServicioAnalizarCapacidadDePago.PermisoAnalizarCapacidadDePago,
            },
            tx);

        var organoId = Guid.CreateVersion7();
        var sesionGobId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var expedienteId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionGobId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionGobId, @numRes, 'REGLAMENTO', 'Aprueba manual y producto de crédito', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-05');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', @codigoProd, 'Crédito de Consumo D53', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito de Consumo D53', 'FRANCES', 150000, 1000000, 36, 0, 0, @resolucionId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', @identSocio, 'Ana', 'Montalvo',
                '1988-05-20', @generoSocio, 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 120000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, @numSocio, '2024-01-15', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, 200000, 12,
                'Capital de trabajo para comercio local', 70000, 15000, 0, 'INGRESADA'
            );

            INSERT INTO cre_expediente_credito (expediente_credito_id, solicitud_id, ubicacion_fisica, estado, fecha_cierre)
            VALUES (@expedienteId, @solicitudId, 'Archivador Crédito D53', @estadoExpediente, @fechaCierre);
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionGobId = sesionGobId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numRes = $"RES-D53-{sufijo}",
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                productoId = productoId.ToString("D"),
                codigoProd = $"CRED-D53-{sufijo}",
                segmentoId = IdSegmentoConsumo.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                identSocio = $"1770000{sufijoNum}01",
                generoSocio,
                socioId = socioId.ToString("D"),
                numSocio = $"SOC-D53-{sufijo}",
                solicitudId = solicitudId.ToString("D"),
                expedienteId = expedienteId.ToString("D"),
                estadoExpediente = expedienteCompleto ? "COMPLETO" : "INCOMPLETO",
                fechaCierre = expedienteCompleto ? "2026-11-26" : null,
            },
            tx);

        if (vincularConEmpleado)
        {
            var personaEmpleadoId = Guid.CreateVersion7();
            var empleadoId = Guid.CreateVersion7();
            var relacionId = Guid.CreateVersion7();

            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaEmpleadoId, 'N', 'C', @identEmp, 'Carlos', 'Montalvo',
                    '1985-08-10', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 110000, 0, '2026-01-01T00:00:00.000Z'
                );

                INSERT INTO per_empleado (empleado_id, persona_id, cargo, sueldo_mensual, afiliado_iess, fecha_ingreso, fecha_salida)
                VALUES (@empleadoId, @personaEmpleadoId, 'Contador General', 110000, 1, '2024-01-01', NULL);

                INSERT INTO per_persona_relacion (
                    relacion_id, persona_origen_id, persona_destino_id, tipo_relacion_id, grado, porcentaje, vigente_desde, vigente_hasta
                ) VALUES (
                    @relacionId, @personaSocioId, @personaEmpleadoId, @tipoRelacionId, 2, NULL, '2024-01-01', NULL
                );
                """,
                new
                {
                    personaEmpleadoId = personaEmpleadoId.ToString("D"),
                    identEmp = $"1780000{sufijoNum}01",
                    empleadoId = empleadoId.ToString("D"),
                    relacionId = relacionId.ToString("D"),
                    personaSocioId = personaSocioId.ToString("D"),
                    tipoRelacionId = IdTipoRelacionConsanguinidad.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioD53(oficial, auditor, cajero, personaSocioId, socioId, solicitudId);
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Usuario',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.3', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static AnalizarCapacidadPagoComando CrearComandoBase(
        Guid solicitudId,
        ConsultaBuroEntrada? consultaBuro = null) =>
        new(
            Guid.CreateVersion7(),
            solicitudId,
            IngresosCentavos: 120_000,
            GastosCentavos: 40_000,
            DeudasMensualesCentavos: 10_000,
            PuntajeCaracter: 85,
            PuntajeCapacidad: 80,
            PuntajeCapital: 78,
            PuntajeColateral: 82,
            PuntajeCondiciones: 80,
            ConsultaBuro: consultaBuro);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Equal(default, respuesta.Datos);
        Assert.False(respuesta.Error!.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private static IMessage CrearContrato(string nombreRelativo, params (string Campo, object Valor)[] campos)
    {
        var tipo = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType($"SICAFIN.Contratos.{nombreRelativo}"))
            .First(t => t is not null)!;

        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static async Task<IMessage> InvocarGrpcAsync(
        object grpc,
        string nombreMetodo,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = grpc.GetType().GetMethod(nombreMetodo, [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.d5.v1.ServicioCredito/AnalizarCapacidadPago";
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

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD53(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid PersonaSocioId,
        Guid SocioId,
        Guid SolicitudId);
}
