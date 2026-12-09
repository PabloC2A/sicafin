using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D4;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-108")]
public sealed class ServicioMultarSocioPruebas : BaseDePrueba
{
    private static readonly Guid IdRolSecretario = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdPoliticaContableDigital = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly Guid IdUsuarioTecnico = Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1");

    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaBase = new(2026, 11, 26);

    public ServicioMultarSocioPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-108/CA-1")]
    [Trait("Criterio", "SCRUM-108/CA-3")]
    public async Task Multar_ConSesionYConceptoAprobado_CreaCargoPendientePorSocioYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cx = AbrirConexion();
        var escenario = PrepararEscenarioBase(cx);
        var servicio = CrearServicio();

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioSecretarioId,
            "secretario.multas",
            escenario.SesionSecretarioId,
            ["SECRETARIO"]);

        var resultado = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoFijoId,
                [escenario.SocioActivo1Id, escenario.SocioActivo2Id],
                Causal: "INASISTENCIA",
                Observacion: "Inasistencia injustificada a sesión ordinaria."),
            ct);

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(escenario.SesionOrganoId, resultado.Valor.SesionId);
        Assert.Equal(escenario.ConceptoFijoId, resultado.Valor.ConceptoId);
        Assert.Equal("MULTA_INASIST", resultado.Valor.CodigoConcepto);
        Assert.Equal("INASISTENCIA", resultado.Valor.Causal);
        Assert.Equal(FechaOperativaBase, resultado.Valor.Fecha);
        Assert.Equal(1000L, resultado.Valor.TotalCargosCentavos);
        Assert.Equal(2, resultado.Valor.Cargos.Count);
        Assert.All(resultado.Valor.Cargos, c =>
        {
            Assert.Equal(500L, c.ValorCentavos);
            Assert.Equal(0L, c.PagadoCentavos);
            Assert.Equal("PENDIENTE", c.Estado);
            Assert.Equal(escenario.SesionOrganoId, c.SesionId);
            Assert.Equal(escenario.ConceptoFijoId, c.ConceptoId);
        });

        var persistidos = cx.ExecuteScalar<long>(
            "SELECT count(*) FROM per_cargo_socio WHERE sesion_id = @sesionId AND concepto_id = @conceptoId AND estado = 'PENDIENTE';",
            new { sesionId = escenario.SesionOrganoId.ToString("D"), conceptoId = escenario.ConceptoFijoId.ToString("D") });
        Assert.Equal(2L, persistidos);
        Assert.Equal(0L, cx.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-108/CA-1")]
    public async Task Multar_ConceptoPorcentualYValidacionesDeNegocioYRbac()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cx = AbrirConexion();
        var escenario = PrepararEscenarioBase(cx);
        var servicio = CrearServicio();

        // RBAC: Auditor rechazado (solo lectura)
        using (SesionActual.Establecer(escenario.UsuarioAuditorId, "auditor.multas", escenario.SesionAuditorId, ["AUDITOR"]))
        {
            var resAuditor = await servicio.Multar(
                new MultarSocioComando(Guid.CreateVersion7(), escenario.SesionOrganoId, escenario.ConceptoFijoId, [escenario.SocioActivo1Id]),
                ct);
            Assert.True(resAuditor.EsFallo);
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", resAuditor.Error.Codigo);
        }

        // RBAC: Cajero rechazado
        using (SesionActual.Establecer(escenario.UsuarioCajeroId, "cajero.multas", escenario.SesionCajeroId, ["CAJERO"]))
        {
            var resCajero = await servicio.Multar(
                new MultarSocioComando(Guid.CreateVersion7(), escenario.SesionOrganoId, escenario.ConceptoFijoId, [escenario.SocioActivo1Id]),
                ct);
            Assert.True(resCajero.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", resCajero.Error.Codigo);
        }

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioSecretarioId,
            "secretario.multas",
            escenario.SesionSecretarioId,
            ["SECRETARIO"]);

        // Concepto porcentual (5 % sobre $100.00 = $5.00 = 500 centavos)
        var resPct = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoPorcentualId,
                [escenario.SocioActivo1Id],
                Causal: "OTRA_FALTA_ESTATUTO",
                MontoBaseCentavos: 10_000),
            ct);
        Assert.True(resPct.EsExito, resPct.EsFallo ? resPct.Error.Mensaje : string.Empty);
        Assert.Equal(500L, resPct.Valor.TotalCargosCentavos);

        // Rechazo por multa duplicada en misma sesión y concepto
        var resDuplicada = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoPorcentualId,
                [escenario.SocioActivo1Id],
                Causal: "OTRA_FALTA_ESTATUTO",
                MontoBaseCentavos: 10_000),
            ct);
        Assert.True(resDuplicada.EsFallo);
        Assert.Equal("E-GOB-MULTA-DUPLICADA", resDuplicada.Error.Codigo);

        // Rechazo por socio inactivo
        var resInactivo = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoFijoId,
                [escenario.SocioRetiradoId]),
            ct);
        Assert.True(resInactivo.EsFallo);
        Assert.Equal("E-GOB-SOCIO-INACTIVO", resInactivo.Error.Codigo);

        // Rechazo por concepto no vigente
        var resNoVigente = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoExpiradoId,
                [escenario.SocioActivo2Id]),
            ct);
        Assert.True(resNoVigente.EsFallo);
        Assert.Equal("E-GOB-CONCEPTO-NO-VIGENTE", resNoVigente.Error.Codigo);

        // Rechazo por tope normativo TOPE_MULTA_SOCIO en reg_parametro_normativo
        var articuloId = cx.ExecuteScalar<string>("SELECT articulo_id FROM reg_articulo_norma LIMIT 1;");
        cx.Execute(
            """
            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
            ) VALUES (
                @id, @articuloId, 'TOPE_MULTA_SOCIO', 300, 'USD_CENTAVOS', '2026-01-01', NULL, '2026-11-26T00:00:00Z'
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), articuloId });

        var resTope = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoFijoId,
                [escenario.SocioActivo2Id]),
            ct);
        Assert.True(resTope.EsFallo);
        Assert.Equal("E-GOB-MULTA-EXCEDE-TOPE", resTope.Error.Codigo);
        Assert.Equal(0L, cx.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-108/CA-2")]
    public async Task Multar_ComandoRepetidoEsIdempotenteYDetectaConflictoDePayload()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cx = AbrirConexion();
        var escenario = PrepararEscenarioBase(cx);
        var servicio = CrearServicio();

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioSecretarioId,
            "secretario.multas",
            escenario.SesionSecretarioId,
            ["SECRETARIO"]);

        var comandoId = Guid.CreateVersion7();
        var comando = new MultarSocioComando(
            comandoId,
            escenario.SesionOrganoId,
            escenario.ConceptoFijoId,
            [escenario.SocioActivo1Id],
            Causal: "INASISTENCIA",
            Observacion: "Primera invocación");

        var primero = await servicio.Multar(comando, ct);
        Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);

        var repetido = await servicio.Multar(comando, ct);
        Assert.True(repetido.EsExito, repetido.EsFallo ? repetido.Error.Mensaje : string.Empty);
        Assert.Equal(primero.Valor.Cargos[0].CargoSocioId, repetido.Valor.Cargos[0].CargoSocioId);
        Assert.Equal(primero.Valor.TotalCargosCentavos, repetido.Valor.TotalCargosCentavos);

        var cantidadEnBd = cx.ExecuteScalar<long>(
            "SELECT count(*) FROM per_cargo_socio WHERE sesion_id = @sesionId;",
            new { sesionId = escenario.SesionOrganoId.ToString("D") });
        Assert.Equal(1L, cantidadEnBd);

        var conflicto = await servicio.Multar(
            comando with { SociosIds = [escenario.SocioActivo2Id] },
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
        Assert.Equal(0L, cx.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-108/CA-3")]
    public async Task Multar_DisparadoresProtegenSinBorradoYBitacoraEncadenada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cx = AbrirConexion();
        var escenario = PrepararEscenarioBase(cx);
        var servicio = CrearServicio();

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioSecretarioId,
            "secretario.multas",
            escenario.SesionSecretarioId,
            ["SECRETARIO"]);

        var res = await servicio.Multar(
            new MultarSocioComando(
                Guid.CreateVersion7(),
                escenario.SesionOrganoId,
                escenario.ConceptoFijoId,
                [escenario.SocioActivo1Id]),
            ct);
        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);

        var cargoId = res.Valor.Cargos[0].CargoSocioId.ToString("D");
        var exDelete = Assert.Throws<SqliteException>(() =>
            cx.Execute("DELETE FROM per_cargo_socio WHERE cargo_socio_id = @id;", new { id = cargoId }));
        var traducido = new TraductorErrores().Traducir(exDelete);
        Assert.StartsWith("E-", traducido.Codigo, StringComparison.Ordinal);

        Assert.Equal(1L, cx.ExecuteScalar<long>("SELECT count(*) FROM per_cargo_socio WHERE cargo_socio_id = @id;", new { id = cargoId }));
        Assert.Equal(0L, cx.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioMultarSocio CrearServicio()
    {
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);

        return new ServicioMultarSocio(
            ejecutor,
            new SesionRepositorio(),
            new MultaSocioRepositorio(),
            new SocioRepositorio(),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private static EscenarioMultas PrepararEscenarioBase(SqliteConnection cx)
    {
        var usuarioSecretarioId = Guid.CreateVersion7();
        var usuarioAuditorId = Guid.CreateVersion7();
        var usuarioCajeroId = Guid.CreateVersion7();
        var sesionSecretarioId = Guid.CreateVersion7();
        var sesionAuditorId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();

        void CrearUsuarioConRol(Guid usuarioId, Guid sesionId, string nombre, string identificacion, string nombreUsuario, Guid rolId)
        {
            var personaId = Guid.CreateVersion7();
            cx.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @identificacion, @nombre, 'Gobierno',
                    '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T00:00:00Z'
                );
                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesionId, @usuarioId, @inicio, '127.0.0.1', 'Caja-Test', 'EXITO', @huellaToken);
                """,
                new
                {
                    personaId = personaId.ToString("D"),
                    identificacion,
                    nombre,
                    usuarioId = usuarioId.ToString("D"),
                    nombreUsuario,
                    rolId = rolId.ToString("D"),
                    asignadoPor = IdUsuarioTecnico.ToString("D"),
                    sesionId = sesionId.ToString("D"),
                    inicio = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                });
        }

        CrearUsuarioConRol(usuarioSecretarioId, sesionSecretarioId, "Secretario", "1708000001", "secretario.multas", IdRolSecretario);
        CrearUsuarioConRol(usuarioAuditorId, sesionAuditorId, "Auditor", "1708000002", "auditor.multas", IdRolAuditor);
        CrearUsuarioConRol(usuarioCajeroId, sesionCajeroId, "Cajero", "1708000003", "cajero.multas", IdRolCajero);

        cx.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            INSERT OR IGNORE INTO reg_fecha_operativa (fecha_negocio, estado, abierta_en, abierta_por)
            VALUES (@fecha, 'ABIERTA', @abiertaEn, @abiertaPor);
            """,
            new
            {
                rolId = IdRolSecretario.ToString("D"),
                permiso = ServicioMultarSocio.PermisoMultarSocio,
                fecha = FechaOperativaBase.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                abiertaEn = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                abiertaPor = IdUsuarioTecnico.ToString("D"),
            });

        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var archivoActaId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var conceptoFijoId = Guid.CreateVersion7();
        var conceptoPctId = Guid.CreateVersion7();
        var conceptoExpiradoId = Guid.CreateVersion7();

        cx.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionOrganoId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-11-26T14:00:00Z', '2026-11-26T15:30:00Z', 10, 8, 1, 1
            );
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_en, registrado_por, politica_retencion_id, conservar_hasta
            ) VALUES (
                @archivoActaId, 'acta-multas.pdf', 'ACTA', 'INTERNA', @huella, 256,
                '2026-11-26T15:35:00Z', @subidoPor, @politicaId, '2036-11-26'
            );
            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones,
                voto_secreto, archivo_id
            ) VALUES (
                @resolucionId, @sesionOrganoId, 'RES-MULTAS-2026-001', 'REGLAMENTO',
                'Aprueba conceptos de multa estatutaria vigentes.', 7, 1, 0, 0, @archivoActaId
            );
            INSERT INTO per_concepto_cargo (
                concepto_id, codigo, tipo_valor, valor, vigente_desde, vigente_hasta, resolucion_id
            ) VALUES
                (@conceptoFijoId, 'MULTA_INASIST', 'FIJO', 500, '2026-01-01', '2027-12-31', @resolucionId),
                (@conceptoPctId, 'MULTA_PCT', 'PORCENTAJE', 50000, '2026-01-01', NULL, @resolucionId),
                (@conceptoExpiradoId, 'MULTA_VENCIDA', 'FIJO', 400, '2025-01-01', '2025-12-31', @resolucionId);
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionOrganoId = sesionOrganoId.ToString("D"),
                archivoActaId = archivoActaId.ToString("D"),
                huella = new string('a', 64),
                subidoPor = IdUsuarioTecnico.ToString("D"),
                politicaId = IdPoliticaContableDigital.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                conceptoFijoId = conceptoFijoId.ToString("D"),
                conceptoPctId = conceptoPctId.ToString("D"),
                conceptoExpiradoId = conceptoExpiradoId.ToString("D"),
            });

        Guid CrearSocio(string identificacion, string numeroSocio, string estado, string? fechaSalida = null)
        {
            var personaId = Guid.CreateVersion7();
            var socioId = Guid.CreateVersion7();
            cx.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @identificacion, @numeroSocio, 'Multas',
                    '1988-03-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00Z'
                );
                INSERT INTO per_socio (
                    socio_id, persona_id, numero_socio, fecha_ingreso, fecha_salida, estado, es_fundador
                ) VALUES (
                    @socioId, @personaId, @numeroSocio, '2026-01-01', @fechaSalida, @estado, 1
                );
                """,
                new
                {
                    personaId = personaId.ToString("D"),
                    identificacion,
                    numeroSocio,
                    socioId = socioId.ToString("D"),
                    fechaSalida,
                    estado,
                });
            return socioId;
        }

        var socioActivo1Id = CrearSocio("1709000001", "SOC-108-001", "ACTIVO");
        var socioActivo2Id = CrearSocio("1709000002", "SOC-108-002", "ACTIVO");
        var socioRetiradoId = CrearSocio("1709000003", "SOC-108-003", "RETIRADO", "2026-06-01");

        return new EscenarioMultas(
            usuarioSecretarioId,
            usuarioAuditorId,
            usuarioCajeroId,
            sesionSecretarioId,
            sesionAuditorId,
            sesionCajeroId,
            sesionOrganoId,
            conceptoFijoId,
            conceptoPctId,
            conceptoExpiradoId,
            socioActivo1Id,
            socioActivo2Id,
            socioRetiradoId);
    }

    private sealed record EscenarioMultas(
        Guid UsuarioSecretarioId,
        Guid UsuarioAuditorId,
        Guid UsuarioCajeroId,
        Guid SesionSecretarioId,
        Guid SesionAuditorId,
        Guid SesionCajeroId,
        Guid SesionOrganoId,
        Guid ConceptoFijoId,
        Guid ConceptoPorcentualId,
        Guid ConceptoExpiradoId,
        Guid SocioActivo1Id,
        Guid SocioActivo2Id,
        Guid SocioRetiradoId);
}
