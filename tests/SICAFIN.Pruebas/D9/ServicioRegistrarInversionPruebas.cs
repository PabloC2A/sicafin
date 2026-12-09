using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D9;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Inversiones;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D9;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D9;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-122")]
public sealed class ServicioRegistrarInversionPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid IdRolRepresentante = Guid.Parse("4c87f77b-deed-55a2-ac01-f70f80e03581");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid CuentaInversionDpf130105 = Guid.Parse("259f0066-bf49-5005-b2ee-f3532ab4be9c");
    private static readonly Guid CuentaBancos110310 = SemillaContablePrueba.CuentaBancos110310;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    public ServicioRegistrarInversionPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-4")]
    [Trait("Criterio", "SCRUM-122/CA-7")]
    public void Dominio_Inversion_CalculaRendimientoSimpleDevengoVencimientoLiquidacionYRenovacion()
    {
        var entidadId = Guid.CreateVersion7();
        var apertura = new DateOnly(2026, 11, 26);

        var dpf360Res = Inversion.ConstituirConPlazo(
            entidadId,
            Inversion.TipoPlazoFijo,
            Dinero.DeDolares(10_000m),
            Tasa.DePorcentaje(5m),
            apertura,
            plazoDias: 180,
            baseDias: 360,
            periodicidadPagoInteres: Inversion.PeriodicidadTrimestral);

        Assert.True(dpf360Res.EsExito);
        var dpf360 = dpf360Res.Valor;
        Assert.Equal(180, dpf360.PlazoDias);
        Assert.Equal(25_000L, dpf360.CalcularRendimientoTotal().Centavos);

        var cronograma = dpf360.GenerarCronogramaRendimiento();
        Assert.Equal(2, cronograma.Count);
        Assert.Equal(180, cronograma.Sum(static c => c.DiasPeriodo));

        var dpf365Res = Inversion.ConstituirConPlazo(
            entidadId,
            Inversion.TipoPlazoFijo,
            Dinero.DeDolares(10_000m),
            Tasa.DePorcentaje(5m),
            apertura,
            plazoDias: 180,
            baseDias: 365);

        Assert.True(dpf365Res.EsExito);
        Assert.Equal(24_658L, dpf365Res.Valor.CalcularRendimientoTotal().Centavos);

        var devengoRes = dpf360.DevengarInteres(90, Tasa.DePorcentaje(2m));
        Assert.True(devengoRes.EsExito);
        Assert.Equal(12_500L, devengoRes.Valor.InteresDevengado.Centavos);
        Assert.Equal(250L, devengoRes.Valor.RetencionIr.Centavos);

        var vencidaAntesRes = devengoRes.Valor.MarcarVencida(apertura.AddDays(30));
        Assert.True(vencidaAntesRes.EsFallo);

        var vencidaRes = devengoRes.Valor.MarcarVencida(dpf360.Vencimiento);
        Assert.True(vencidaRes.EsExito);
        Assert.Equal(Inversion.EstadoVencida, vencidaRes.Valor.Estado);

        var liquidacionRes = vencidaRes.Valor.Liquidar(Dinero.DeCentavos(25_000L), Dinero.DeCentavos(500L));
        Assert.True(liquidacionRes.EsExito);
        Assert.Equal(Inversion.EstadoCancelada, liquidacionRes.Valor.InversionCancelada.Estado);
        Assert.Equal(1_024_500L, liquidacionRes.Valor.ValorNetoLiquidacion.Centavos);

        var renovacionRes = vencidaRes.Valor.Renovar(
            dpf360.Vencimiento,
            dpf360.Vencimiento.AddDays(90),
            Tasa.DePorcentaje(5.5m),
            365);
        Assert.True(renovacionRes.EsExito);
        Assert.Equal(Inversion.EstadoRenovada, renovacionRes.Valor.InversionAnteriorRenovada.Estado);
        Assert.Equal(Inversion.EstadoVigente, renovacionRes.Valor.NuevaInversion.Estado);
        Assert.Equal(365, renovacionRes.Valor.NuevaInversion.BaseDias);

        var limiteExcedido = Inversion.ValidarLimitesPrudenciales(
            Dinero.DeDolares(150_000m),
            Dinero.DeDolares(300_000m),
            topeActivos: Dinero.DeDolares(400_000m));
        Assert.True(limiteExcedido.EsFallo);
        Assert.Equal(Inversion.CodigoErrorLimitesPrudenciales, limiteExcedido.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-1")]
    [Trait("Criterio", "SCRUM-122/CA-3")]
    [Trait("Criterio", "SCRUM-122/CA-4")]
    [Trait("Criterio", "SCRUM-122/CA-6")]
    public async Task FlujoPrincipal_InversionAutorizada_RegistraContabilizaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var esc = await PrepararEscenarioAsync(cn, ct);
        var solicitudId = await CrearSolicitudAprobadaAsync(cn, esc.Contador, esc.Supervisor, ct);

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioRegistrarInversion.RolContador]);

        var comando = new RegistrarInversionComando(
            ComandoId: Guid.CreateVersion7(),
            EntidadSfnId: esc.EntidadSfnId,
            Tipo: Inversion.TipoPlazoFijo,
            MontoCentavos: 1_000_000L,
            TasaMillonesimas: 50_000L,
            PlazoDias: 180,
            PeriodicidadPagoInteres: Inversion.PeriodicidadTrimestral,
            CuentaContableId: CuentaInversionDpf130105,
            ResolucionId: esc.ResolucionDirectivoId,
            SolicitudAprobacionId: solicitudId,
            DocumentoSoporte: "DPF-2026-0001");

        var res = await servicio.RegistrarInversion(comando, ct);
        Assert.True(res.Exito);
        Assert.NotNull(res.Datos);

        var dto = res.Datos;
        Assert.Equal(esc.EntidadSfnId, dto.EntidadSfnId);
        Assert.Equal(360, dto.BaseDias);
        Assert.Equal(180, dto.PlazoDias);
        Assert.Equal(FechaOperativaSemilla, dto.Apertura);
        Assert.Equal(FechaOperativaSemilla.AddDays(180), dto.Vencimiento);
        Assert.Equal(Inversion.EstadoVigente, dto.Estado);
        Assert.Equal(25_000L, dto.RendimientoProyectadoCentavos);
        Assert.Equal(2, dto.Cronograma.Count);
        Assert.Equal(CuentaInversionDpf130105, dto.CuentaContableId);
        Assert.Equal(esc.ResolucionDirectivoId, dto.ResolucionId);
        Assert.NotNull(dto.AsientoId);
        Assert.NotNull(dto.TransaccionId);
        Assert.False(string.IsNullOrWhiteSpace(dto.Comprobante));
        Assert.False(string.IsNullOrWhiteSpace(dto.NumeroAsiento));

        var consultaRes = await servicio.ConsultarInversion(dto.InversionId, ct);
        Assert.True(consultaRes.Exito);
        Assert.NotNull(consultaRes.Datos);
        Assert.Equal(dto.InversionId, consultaRes.Datos.InversionId);
        Assert.Equal(25_000L, consultaRes.Datos.RendimientoProyectadoCentavos);

        Assert.Equal(
            1L,
            cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM tes_inversion WHERE inversion_id = @id AND asiento_id = @asientoId AND cuenta_contable_id = @cuentaId;",
                new
                {
                    id = dto.InversionId.ToString("D"),
                    asientoId = dto.AsientoId!.Value.ToString("D"),
                    cuentaId = CuentaInversionDpf130105.ToString("D"),
                }));
        Assert.Equal(
            1L,
            cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM con_asiento_contable WHERE asiento_id = @asientoId AND estado = 'APROBADO';",
                new { asientoId = dto.AsientoId!.Value.ToString("D") }));

        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-2")]
    public async Task Rechazos_EntidadNoAutorizadaPermisoDobleFirmaYLimitePrudencial_RechazaSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var esc = await PrepararEscenarioAsync(cn, ct);
        var servicio = CrearServicio();

        using (EstablecerSesion(esc.Cajero, ["CAJERO"]))
        {
            var sinPermiso = await servicio.RegistrarInversion(
                new RegistrarInversionComando(
                    Guid.CreateVersion7(),
                    esc.EntidadSfnId,
                    Inversion.TipoPlazoFijo,
                    100_000L,
                    50_000L,
                    PlazoDias: 90),
                ct);
            Assert.True(sinPermiso.EsFallo);
            Assert.Equal(ServicioRegistrarInversion.CodigoErrorPermiso, sinPermiso.Error.Codigo);
        }

        using (EstablecerSesion(esc.Contador, [ServicioRegistrarInversion.RolContador]))
        {
            var entidadInexistente = await servicio.RegistrarInversion(
                new RegistrarInversionComando(
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    Inversion.TipoPlazoFijo,
                    100_000L,
                    50_000L,
                    PlazoDias: 90),
                ct);
            Assert.True(entidadInexistente.EsFallo);
            Assert.Equal(ServicioRegistrarInversion.CodigoErrorEntidadNoAutorizada, entidadInexistente.Error.Codigo);

            var sinDobleFirma = await servicio.RegistrarInversion(
                new RegistrarInversionComando(
                    Guid.CreateVersion7(),
                    esc.EntidadSfnId,
                    Inversion.TipoPlazoFijo,
                    100_000L,
                    50_000L,
                    PlazoDias: 90,
                    CuentaContableId: CuentaInversionDpf130105),
                ct);
            Assert.True(sinDobleFirma.EsFallo);
            Assert.Equal(CodigosError.Tes013, sinDobleFirma.Error.Codigo);

            var solicitudExcedeTope = await CrearSolicitudAprobadaAsync(cn, esc.Contador, esc.Supervisor, ct);
            var excedeTope = await servicio.RegistrarInversion(
                new RegistrarInversionComando(
                    Guid.CreateVersion7(),
                    esc.EntidadSfnId,
                    Inversion.TipoPlazoFijo,
                    45_000_000L,
                    50_000L,
                    PlazoDias: 90,
                    CuentaContableId: CuentaInversionDpf130105,
                    SolicitudAprobacionId: solicitudExcedeTope),
                ct);
            Assert.True(excedeTope.EsFallo);
            Assert.Equal(Inversion.CodigoErrorLimitesPrudenciales, excedeTope.Error.Codigo);
        }

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_inversion;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-5")]
    public async Task Idempotencia_MismoComandoYConflictoDeParametros_NoDuplicaYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var esc = await PrepararEscenarioAsync(cn, ct);
        var solicitudId = await CrearSolicitudAprobadaAsync(cn, esc.Contador, esc.Supervisor, ct);

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioRegistrarInversion.RolContador]);

        var comandoId = Guid.CreateVersion7();
        var comando = new RegistrarInversionComando(
            comandoId,
            esc.EntidadSfnId,
            Inversion.TipoPlazoFijo,
            500_000L,
            60_000L,
            PlazoDias: 90,
            CuentaContableId: CuentaInversionDpf130105,
            ResolucionId: esc.ResolucionDirectivoId,
            SolicitudAprobacionId: solicitudId);

        var primero = await servicio.RegistrarInversion(comando, ct);
        Assert.True(primero.Exito);

        var repetido = await servicio.RegistrarInversion(comando, ct);
        Assert.True(repetido.Exito);
        Assert.Equal(primero.Datos!.InversionId, repetido.Datos!.InversionId);
        Assert.Equal(primero.Datos.AsientoId, repetido.Datos.AsientoId);

        var conflicto = await servicio.RegistrarInversion(comando with { MontoCentavos = 600_000L }, ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioRegistrarInversion.CodigoErrorIdempotenciaConflicto, conflicto.Error.Codigo);

        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_inversion;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-7")]
    public async Task Parametrizacion_CambiarBaseDiasAnioOExplícita_ModificaRendimientoSinCambiarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var esc = await PrepararEscenarioAsync(cn, ct);

        await cn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE reg_parametro_normativo
            SET vigente_hasta = '2026-11-25'
            WHERE codigo = 'BASE_DIAS_ANIO' AND vigente_hasta IS NULL;

            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta
            ) VALUES (
                @id, '210ba2bb-2e90-5622-82ac-24c5be48350e', 'BASE_DIAS_ANIO', 365, 'DIAS', '2026-11-26', NULL
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D") },
            cancellationToken: ct));

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioRegistrarInversion.RolContador]);

        var sol1 = await CrearSolicitudAprobadaAsync(cn, esc.Contador, esc.Supervisor, ct);
        var conParametro365 = await servicio.RegistrarInversion(
            new RegistrarInversionComando(
                Guid.CreateVersion7(),
                esc.EntidadSfnId,
                Inversion.TipoPlazoFijo,
                1_000_000L,
                50_000L,
                PlazoDias: 180,
                CuentaContableId: CuentaInversionDpf130105,
                SolicitudAprobacionId: sol1),
            ct);

        Assert.True(conParametro365.Exito);
        Assert.Equal(365, conParametro365.Datos!.BaseDias);
        Assert.Equal(24_658L, conParametro365.Datos.RendimientoProyectadoCentavos);

        var sol2 = await CrearSolicitudAprobadaAsync(cn, esc.Contador, esc.Supervisor, ct);
        var pactada360 = await servicio.RegistrarInversion(
            new RegistrarInversionComando(
                Guid.CreateVersion7(),
                esc.EntidadSfnId,
                Inversion.TipoPlazoFijo,
                1_000_000L,
                50_000L,
                PlazoDias: 180,
                BaseDias: 360,
                CuentaContableId: CuentaInversionDpf130105,
                SolicitudAprobacionId: sol2),
            ct);

        Assert.True(pactada360.Exito);
        Assert.Equal(360, pactada360.Datos!.BaseDias);
        Assert.Equal(25_000L, pactada360.Datos.RendimientoProyectadoCentavos);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-122/CA-1")]
    public void ModuloDi_RegistraServicioYControladorGrpc()
    {
        var servicios = new ServiceCollection();
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();

        servicios.AddSingleton<IConfiguration>(configuracion);
        new ModuloTesoreriaEInversiones().RegistrarServicios(servicios, configuracion);

        Assert.Contains(servicios, d => d.ServiceType == typeof(IInversionRepositorio));
        Assert.Contains(servicios, d => d.ServiceType == typeof(ServicioRegistrarInversion));
    }

    private ServicioRegistrarInversion CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        fabrica.VerificarArranque();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var consultas = new ConsultaSql(fabrica);
        var parametros = new ParametrosVigentes(consultas);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();
        var asientos = new AsientoContableRepositorio();
        var transacciones = new TransaccionRepositorio();
        var contabilizar = new Contabilizar(uow, sesion, traductor, TimeProvider.System, asientos, transacciones);

        return new ServicioRegistrarInversion(
            ejecutor,
            uow,
            new EntidadSfnRepositorio(),
            new InversionRepositorio(),
            parametros,
            contabilizar,
            new SesionUsuarioRepositorio(),
            sesion,
            asientos);
    }

    private static async Task<EscenarioSembrado> PrepararEscenarioAsync(SqliteConnection cn, CancellationToken ct)
    {
        using var tx = cn.BeginTransaction(deferred: false);

        SemillaContablePrueba.AsegurarReglaMatrizContable(
            cn,
            ServicioRegistrarInversion.TipoTransaccionInversionId,
            CuentaInversionDpf130105,
            CuentaBancos110310,
            SemillaContablePrueba.FechaVigenciaBase,
            transaccion: tx);

        await AsegurarEjercicioYPeriodoAbiertoAsync(cn, tx, FechaOperativaSemilla, ct);

        var contador = SembrarUsuario(
            cn,
            tx,
            "1720001221",
            "contador.d92",
            IdRolContador,
            ServicioRegistrarInversion.PermisoRegistrarInversion);

        var supervisor = SembrarUsuario(
            cn,
            tx,
            "1720001222",
            "supervisor.d92",
            IdRolRepresentante,
            permiso: null);

        var cajero = SembrarUsuario(
            cn,
            tx,
            "1720001223",
            "cajero.d92",
            IdRolCajero,
            permiso: null);

        var personaBancoId = Guid.CreateVersion7();
        var entidadSfnId = Guid.CreateVersion7();

        await cn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'J', 'R', '1790099887001', 'Banco', 'Nacional', 'Banco Pichincha C.A.',
                '1980-01-01', 'NO_APLICA', 'NO_APLICA', 'ECU', 'ECU', 'NO_APLICA',
                'FINANCIERA', 'BANCA', 0, 0, '2026-11-01T08:00:00.000Z'
            );

            INSERT INTO tes_entidad_sfn (entidad_sfn_id, persona_id, tipo, codigo_entidad)
            VALUES (@entidadId, @personaId, 'BANCO', 'BP-01');
            """,
            new
            {
                personaId = personaBancoId.ToString("D"),
                entidadId = entidadSfnId.ToString("D"),
            },
            tx,
            cancellationToken: ct));

        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();

        await cn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionOrganoId, @organoId, 'ORDINARIA', 'PRESENCIAL',
                '2026-11-20T14:00:00.000Z', '2026-11-20T15:00:00.000Z',
                25, 20, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id
            ) VALUES (
                @resolucionId, @sesionOrganoId, 'RES-DIR-2026-122', 'OTRA',
                'Autorización de colocación de certificado de depósito a plazo fijo institucional.',
                18, 0, 2, 0, NULL
            );
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionOrganoId = sesionOrganoId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
            },
            tx,
            cancellationToken: ct));

        tx.Commit();
        return new EscenarioSembrado(contador, supervisor, cajero, entidadSfnId, resolucionId);
    }

    private static async Task AsegurarEjercicioYPeriodoAbiertoAsync(
        SqliteConnection cn,
        SqliteTransaction tx,
        DateOnly fecha,
        CancellationToken ct)
    {
        var ejercicioId = await cn.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio LIMIT 1;",
            new { anio = fecha.Year },
            tx,
            cancellationToken: ct));

        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            await cn.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, @anio, 'ABIERTO');",
                new { id = ejercicioId, anio = fecha.Year },
                tx,
                cancellationToken: ct));
        }

        var periodoId = await cn.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes LIMIT 1;",
            new { ejercicioId, mes = fecha.Month },
            tx,
            cancellationToken: ct));

        if (periodoId is null)
        {
            await cn.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, @mes, 'ABIERTO');",
                new { id = Guid.CreateVersion7().ToString("D"), ejercicioId, mes = fecha.Month },
                tx,
                cancellationToken: ct));
        }
    }

    private async Task<Guid> CrearSolicitudAprobadaAsync(
        SqliteConnection cn,
        UsuarioSembrado solicitante,
        UsuarioSembrado supervisor,
        CancellationToken ct)
    {
        var solicitudId = Guid.CreateVersion7();
        var sesionAnterior = SesionDePrueba;
        try
        {
            SesionDePrueba = solicitante.SesionId;
            using var cnSolicitante = AbrirConexion();
            await cnSolicitante.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO aud_solicitud_aprobacion (
                    solicitud_aprobacion_id, operacion, tabla, registro_id,
                    solicitante_id, aprobador_id, estado, fecha_solicitud, fecha_resolucion
                ) VALUES (
                    @id, 'D9.RegistrarInversion', 'tes_inversion', @regId,
                    @solicitante, NULL, 'PENDIENTE', '2026-11-26T10:00:00.000Z', NULL
                );
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    regId = Guid.CreateVersion7().ToString("D"),
                    solicitante = solicitante.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));

            SesionDePrueba = supervisor.SesionId;
            using var cnSupervisor = AbrirConexion();
            await cnSupervisor.ExecuteAsync(new CommandDefinition(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA',
                    aprobador_id = @aprobador,
                    fecha_resolucion = '2026-11-26T10:30:00.000Z'
                WHERE solicitud_aprobacion_id = @id;
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    aprobador = supervisor.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));
        }
        finally
        {
            SesionDePrueba = sesionAnterior;
        }

        return solicitudId;
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        string? permiso)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba', NULL,
                '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                rolId = rolId.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (!string.IsNullOrWhiteSpace(permiso))
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolId, @permiso, 0);
                """,
                new { rolId = rolId.ToString("D"), permiso },
                tx);
        }

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado Contador,
        UsuarioSembrado Supervisor,
        UsuarioSembrado Cajero,
        Guid EntidadSfnId,
        Guid ResolucionDirectivoId);
}
