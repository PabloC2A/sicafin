using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Garantias;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D6;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D6;

[Trait("Historia", "SCRUM-71")]
public sealed class ServicioRegistrarGarantiaPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
    private static int _secuencia;

    [Fact]
    [Trait("Categoria", "Unidad")]
    [Trait("Criterio", "SCRUM-71/CA-1")]
    [Trait("Criterio", "SCRUM-71/CA-2")]
    public void Dominio_GarantiaRealAutoliquidableYRevaluacion_AplicaInvariantesEnCentavos()
    {
        var propietarioId = Guid.CreateVersion7();
        var hipotecariaRes = GarantiaReal.Crear(
            Guid.CreateVersion7(),
            TipoGarantiaReal.Hipotecaria,
            "REG-HIP-001",
            propietarioId,
            "Lote urbano inscrito en Registro de la Propiedad",
            Dinero.DeCentavos(2_500_000L),
            Dinero.DeCentavos(2_000_000L),
            FechaOperativaSemilla,
            "Perito Avalúos S.A.");
        Assert.True(hipotecariaRes.EsExito);
        Assert.Equal("A13", hipotecariaRes.Valor.TipoComoTexto());

        var autoliquidableRes = GarantiaReal.Crear(
            Guid.CreateVersion7(),
            TipoGarantiaReal.Autoliquidable,
            "CDP-2026-01",
            propietarioId,
            "Certificado de depósito a plazo pignorado",
            Dinero.DeCentavos(500_000L),
            Dinero.DeCentavos(500_000L),
            FechaOperativaSemilla);
        Assert.True(autoliquidableRes.EsExito);
        Assert.Equal("A22", autoliquidableRes.Valor.TipoComoTexto());

        var realizacionMayorQueAvaluo = GarantiaReal.Crear(
            Guid.CreateVersion7(),
            TipoGarantiaReal.Prendaria,
            "PREN-01",
            propietarioId,
            "Vehículo utilitario",
            Dinero.DeCentavos(100_000L),
            Dinero.DeCentavos(120_000L),
            FechaOperativaSemilla);
        Assert.True(realizacionMayorQueAvaluo.EsFallo);

        var revaluoRes = hipotecariaRes.Valor.Revaluar(
            Dinero.DeCentavos(2_800_000L),
            Dinero.DeCentavos(2_240_000L),
            FechaOperativaSemilla.AddDays(30),
            "Ing. Carlos Paredes");
        Assert.True(revaluoRes.EsExito);
        Assert.Equal(2_800_000L, hipotecariaRes.Valor.ValorAvaluo.Centavos);
        Assert.Equal(2_240_000L, hipotecariaRes.Valor.ValorRealizacion.Centavos);

        var revaluoFechaAnterior = hipotecariaRes.Valor.Revaluar(
            Dinero.DeCentavos(2_900_000L),
            Dinero.DeCentavos(2_300_000L),
            FechaOperativaSemilla);
        Assert.True(revaluoFechaAnterior.EsFallo);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-71/CA-1")]
    [Trait("Criterio", "SCRUM-71/CA-4")]
    [Trait("Criterio", "SCRUM-71/CA-5")]
    public async Task FlujoPrincipal_RegistrarGarantiaRealAutoliquidableYGarante_BloqueaAhorroYLiberaAlCancelar()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCreditoCentavos: 200_000L, saldoGaranteCentavos: 120_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        // 1) Registrar garantía real hipotecaria (A13) + idempotencia (CA-4).
        var cmdReal = new RegistrarGarantiaRealComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            "A13",
            "REG-PROP-2026-101",
            esc.PersonaDeudorId,
            "Terreno agrícola sector norte",
            1_000_000L,
            800_000L,
            FechaOperativaSemilla,
            "Arq. Elena Mora",
            200_000L);

        var resReal = await servicio.RegistrarGarantiaRealParaServicio(cmdReal, ct);
        Assert.True(resReal.Exito);
        Assert.NotNull(resReal.Datos);
        Assert.Equal("A13", resReal.Datos.Tipo);
        Assert.Equal(200_000L, resReal.Datos.ValorCubiertoCentavos);

        var repetidoReal = await servicio.RegistrarGarantiaRealParaServicio(cmdReal, ct);
        Assert.True(repetidoReal.Exito);
        Assert.Equal(resReal.Datos.GarantiaId, repetidoReal.Datos!.GarantiaId);

        // 2) Registrar garantía autoliquidable (A22).
        var resAuto = await servicio.RegistrarGarantiaRealParaServicio(
            new RegistrarGarantiaRealComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "A22",
                "POL-AUT-2026-09",
                esc.PersonaDeudorId,
                "Depósito en garantía autoliquidable",
                150_000L,
                150_000L,
                FechaOperativaSemilla,
                null,
                100_000L),
            ct);
        Assert.True(resAuto.Exito);
        Assert.Equal("A22", resAuto.Datos!.Tipo);

        // 3) Registrar garante personal con 25 % de bloqueo (250_000 millonésimas sobre 200_000 = 50_000 centavos).
        var cmdGarante = new RegistrarGaranteCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            esc.SocioGaranteId,
            250_000L);

        var resGarante = await servicio.RegistrarGaranteParaServicio(cmdGarante, ct);
        Assert.True(resGarante.Exito, resGarante.EsFallo ? $"{resGarante.Error?.Codigo}: {resGarante.Error?.Mensaje}" : string.Empty);
        Assert.NotNull(resGarante.Datos);
        Assert.Equal(50_000L, resGarante.Datos.MontoBloqueadoCentavos);
        Assert.Equal(50_000L, resGarante.Datos.SaldoBloqueadoCuentaCentavos);
        Assert.Equal("VIGENTE", resGarante.Datos.EstadoBloqueo);

        // Repetición idempotente del garante (CA-4).
        var repetidoGarante = await servicio.RegistrarGaranteParaServicio(cmdGarante, ct);
        Assert.True(repetidoGarante.Exito);
        Assert.Equal(resGarante.Datos.GaranteId, repetidoGarante.Datos!.GaranteId);
        Assert.Equal(resGarante.Datos.BloqueoId, repetidoGarante.Datos.BloqueoId);

        // Conflicto de idempotencia con parámetros distintos (CA-4).
        var conflicto = await servicio.RegistrarGaranteParaServicio(
            cmdGarante with { PctBloqueoMillonesimas = 300_000L },
            ct);
        Assert.False(conflicto.Exito);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error!.Codigo);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(2L, cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM cre_credito_garantia WHERE credito_id = @cid;",
                new { cid = esc.CreditoId.ToString("D") }));
            Assert.Equal(1L, cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM cre_garante_credito WHERE credito_id = @cid;",
                new { cid = esc.CreditoId.ToString("D") }));
            Assert.Equal(50_000L, cn.ExecuteScalar<long>(
                "SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cta;",
                new { cta = esc.CuentaGaranteId.ToString("D") }));
            Assert.Equal(70_000L, cn.ExecuteScalar<long>(
                "SELECT saldo_disponible FROM v_aho_saldo_disponible WHERE cuenta_ahorro_id = @cta;",
                new { cta = esc.CuentaGaranteId.ToString("D") }));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }

        // 4) Cancelar crédito y liberar garantías reales y bloqueo de ahorro del garante.
        MarcarCreditoCancelado(esc.CreditoId);
        var liberacionRes = await servicio.LiberarGarantiasPorCancelacionParaServicio(
            new LiberarGarantiasCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);
        Assert.True(liberacionRes.Exito);
        Assert.Equal(2, liberacionRes.Datos!.GarantiasRealesLiberadas);
        Assert.Equal(1, liberacionRes.Datos.BloqueosGarantesLiberados);
        Assert.Equal(50_000L, liberacionRes.Datos.MontoBloqueosLiberadosCentavos);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(0L, cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM cre_credito_garantia WHERE credito_id = @cid AND hasta IS NULL;",
                new { cid = esc.CreditoId.ToString("D") }));
            Assert.Equal("LIBERADO", cn.ExecuteScalar<string>(
                "SELECT estado FROM aho_bloqueo_ahorro WHERE bloqueo_id = @bid;",
                new { bid = resGarante.Datos.BloqueoId.ToString("D") }));
            Assert.Equal(0L, cn.ExecuteScalar<long>(
                "SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cta;",
                new { cta = esc.CuentaGaranteId.ToString("D") }));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-71/CA-2")]
    [Trait("Criterio", "SCRUM-71/CA-5")]
    public async Task Flujo1a_RevaluarGarantiaReal_ActualizaAvaluoYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCreditoCentavos: 150_000L, saldoGaranteCentavos: 100_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        var regRes = await servicio.RegistrarGarantiaRealParaServicio(
            new RegistrarGarantiaRealComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "A12",
                "PRENDA-2026-44",
                esc.PersonaDeudorId,
                "Maquinaria agrícola",
                300_000L,
                240_000L,
                FechaOperativaSemilla,
                "Perito Inicial",
                150_000L),
            ct);
        Assert.True(regRes.Exito);

        var revalRes = await servicio.RevaluarGarantiaRealParaServicio(
            new RevaluarGarantiaRealComando(
                Guid.CreateVersion7(),
                regRes.Datos!.GarantiaId,
                350_000L,
                280_000L,
                FechaOperativaSemilla.AddDays(15),
                "Perito Actualizado"),
            ct);
        Assert.True(revalRes.Exito);
        Assert.Equal(350_000L, revalRes.Datos!.ValorAvaluoCentavos);
        Assert.Equal(280_000L, revalRes.Datos.ValorRealizacionCentavos);
        Assert.Equal("Perito Actualizado", revalRes.Datos.Perito);

        using var cn = AbrirConexion();
        var valorAvaluoBd = cn.ExecuteScalar<long>(
            "SELECT valor_avaluo FROM cre_garantia_real WHERE garantia_id = @gid;",
            new { gid = regRes.Datos.GarantiaId.ToString("D") });
        Assert.Equal(350_000L, valorAvaluoBd);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-71/CA-3")]
    public async Task DisparadoresBase_SolapeYNoDelete_LleganComoErrorFuncionalConCodigoSinSqlCrudo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCreditoCentavos: 200_000L, saldoGaranteCentavos: 100_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        var primero = await servicio.RegistrarGarantiaRealParaServicio(
            new RegistrarGarantiaRealComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "A13",
                "REG-SOLAPE-01",
                esc.PersonaDeudorId,
                "Inmueble comercial",
                600_000L,
                500_000L,
                FechaOperativaSemilla,
                null,
                100_000L),
            ct);
        Assert.True(primero.Exito);

        // Provoca trg_cre_credito_garantia__sin_solape (E-DAT-006) a través del servicio.
        var solape = await servicio.RegistrarGarantiaRealParaServicio(
            new RegistrarGarantiaRealComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "A13",
                "REG-SOLAPE-01",
                esc.PersonaDeudorId,
                "Inmueble comercial",
                600_000L,
                500_000L,
                FechaOperativaSemilla,
                null,
                100_000L,
                GarantiaExistenteId: primero.Datos!.GarantiaId),
            ct);
        Assert.False(solape.Exito);
        Assert.NotNull(solape.Error);
        Assert.Equal("E-DAT-006", solape.Error.Codigo);
        Assert.False(solape.Error.EsTecnico);
        Assert.DoesNotContain("cre_credito_garantia", solape.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SQLite", solape.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Provoca trg_cre_credito_garantia__no_delete (E-DAT-001) en la base y verifica su traducción funcional.
        using var cn = AbrirConexion();
        var traductor = new TraductorErrores();
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            "DELETE FROM cre_credito_garantia WHERE credito_id = @cid AND garantia_id = @gid;",
            new { cid = esc.CreditoId.ToString("D"), gid = primero.Datos.GarantiaId.ToString("D") }));
        var errorTraducido = traductor.Traducir(ex);
        Assert.Equal("E-DAT-001", errorTraducido.Codigo);
        Assert.Equal(TipoError.Funcional, errorTraducido.Tipo);
        Assert.DoesNotContain("cre_credito_garantia", errorTraducido.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-71/CA-1")]
    public void ModuloCobranzaYGarantias_RegistraServicioYAdaptadorGrpcEnContenedor()
    {
        var servicios = new ServiceCollection();
        var configuracion = new ConfigurationBuilder().Build();
        var opciones = new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true };

        servicios.AddSingleton(opciones);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton(_ => new FabricaConexiones(opciones, SesionActual.ObtenerSesionSql));
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddSingleton<ITraductorErrores>(new TraductorErrores());
        servicios.AddScoped<ConsultaSql>();
        servicios.AddScoped<ISesion, SesionActual>();

        var modulo = new ModuloCobranzaYGarantias();
        modulo.RegistrarServicios(servicios, configuracion);

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioRegistrarGarantia>());
        Assert.NotNull(ActivatorUtilities.CreateInstance<CobranzaYGarantiasGrpc>(alcance.ServiceProvider));
    }

    private ServicioRegistrarGarantia CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        fabrica.VerificarArranque();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);

        return new ServicioRegistrarGarantia(
            ejecutor,
            new GarantiaCreditoRepositorio(),
            new CreditoRepositorio(),
            new CuentaAhorroRepositorio(),
            new BloqueoAhorroRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private EscenarioD65 PrepararEscenario(long montoCreditoCentavos, long saldoGaranteCentavos)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var seq = Interlocked.Increment(ref _secuencia);
        var sufijo = $"{seq:D4}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var rolOficialId = cn.ExecuteScalar<Guid>(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'OFICIAL_CREDITO' LIMIT 1;",
            transaction: tx);

        var oficial = SembrarUsuario(cn, tx, $"oficial.d65.{sufijo}", $"191{seq:D7}", rolOficialId, "OFICIAL_CREDITO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new { rol = rolOficialId.ToString("D"), permiso = ServicioRegistrarGarantia.PermisoRegistrarGarantia },
            tx);

        var parroquiaId = $"PAR-D65-{sufijo}";
        var cantonId = $"CAN-D65-{sufijo}";
        var provinciaId = $"PRV-D65-{sufijo}";
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var segmentoId = cn.ExecuteScalar<Guid>("SELECT segmento_id FROM cre_segmento_credito LIMIT 1;", transaction: tx);
        var productoCreditoId = Guid.CreateVersion7();
        var evalCreId = Guid.CreateVersion7();
        var personaDeudorId = Guid.CreateVersion7();
        var socioDeudorId = Guid.CreateVersion7();
        var personaGaranteId = Guid.CreateVersion7();
        var socioGaranteId = Guid.CreateVersion7();
        var cuentaGaranteId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES (@provinciaId, 'Pichincha');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@cantonId, @provinciaId, 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@parroquiaId, @cantonId, 'Centro', 'URBANA');

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionOrgId, @numRes, 'CREDITO', 'Aprobación D6.5', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            SELECT @manualId, 'CREDITO'
            WHERE NOT EXISTS (SELECT 1 FROM pla_manual_interno WHERE tipo = 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (
                @versionManualId,
                (SELECT manual_id FROM pla_manual_interno WHERE tipo = 'CREDITO' LIMIT 1),
                COALESCE((SELECT MAX(version) + 1 FROM pla_version_manual), 1),
                @resolucionId,
                '2026-01-05'
            );

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodCreId, 'CREDITO', @codCre, 'Crédito D65', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');

            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalCreId, @prodCreId, 'Riesgo crediticio', 'MEDIO', 'Control', @resolucionId, '2026-01-05');

            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalCreId WHERE producto_id = @prodCreId;

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodCreId, @segId, 'Crédito D65', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucionId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pDeudorId, 'N', 'C', @idDeudor, 'Diego', 'Mendoza',
                '1988-03-11', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2026-01-01T00:00:00.000Z'
            ), (
                @pGaranteId, 'N', 'C', @idGarante, 'Lucía', 'Salazar',
                '1986-08-22', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 160000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioDeudorId, @pDeudorId, @numDeudor, '2024-01-15', 'ACTIVO', 0),
                   (@socioGaranteId, @pGaranteId, @numGarante, '2024-01-15', 'ACTIVO', 0);

            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, estado
            ) VALUES (
                @ctaGarId, @socioGaranteId, @numCtaGar, 'V', 'DA', '2025-01-15', @saldoGarante, 0, 'ACTIVA'
            );

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solId, @socioDeudorId, @prodCreId, @versionManualId, @monto, 12,
                'Capital de trabajo', 120000, 20000, 0, @resolucionId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, saldo_capital, estado_cartera, estado
            ) VALUES (
                @credId, @numOp, @solId, @socioDeudorId, @prodCreId, @monto, 12,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', @parroquiaId, 'GR',
                '2026-11-26', '2027-11-26', 120000, 120000,
                NULL, NULL, 0, 'POR_VENCER', 'CONCEDIDO'
            );

            INSERT INTO cre_titulo_credito (titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio)
            VALUES (@tituloId, @credId, 'PAGARE', @numPagare, '2026-11-26', 'Bóveda Central');
            """,
            new
            {
                provinciaId,
                cantonId,
                parroquiaId,
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrgId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numRes = $"RES-D65-{sufijo}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                prodCreId = productoCreditoId.ToString("D"),
                codCre = $"CRE-D65-{sufijo}",
                evalCreId = evalCreId.ToString("D"),
                segId = segmentoId.ToString("D"),
                pDeudorId = personaDeudorId.ToString("D"),
                pGaranteId = personaGaranteId.ToString("D"),
                idDeudor = $"192{seq:D7}",
                idGarante = $"193{seq:D7}",
                socioDeudorId = socioDeudorId.ToString("D"),
                socioGaranteId = socioGaranteId.ToString("D"),
                numDeudor = $"SOC-D65-{sufijo}",
                numGarante = $"GAR-D65-{sufijo}",
                ctaGarId = cuentaGaranteId.ToString("D"),
                numCtaGar = $"AHO-G65-{sufijo}",
                saldoGarante = saldoGaranteCentavos,
                solId = solicitudId.ToString("D"),
                monto = montoCreditoCentavos,
                credId = creditoId.ToString("D"),
                numOp = $"OP-D65-{sufijo}",
                tituloId = Guid.CreateVersion7().ToString("D"),
                numPagare = $"PAG-D65-{sufijo}",
            },
            tx);

        if (saldoGaranteCentavos > 0)
        {
            var prodAhoId = Guid.CreateVersion7().ToString("D");
            var evalAhoId = Guid.CreateVersion7().ToString("D");
            var componenteId = Guid.CreateVersion7().ToString("D");
            var tipoTxId = cn.QuerySingle<string>(
                "SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'CAPITALIZACION' LIMIT 1;",
                transaction: tx);
            var ejercicioId = cn.QuerySingleOrDefault<string>(
                "SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1;",
                transaction: tx);
            if (ejercicioId is null)
            {
                ejercicioId = Guid.CreateVersion7().ToString("D");
                cn.Execute(
                    "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicioId, 2026, 'ABIERTO');",
                    new { ejercicioId },
                    tx);
            }

            var periodoId = cn.QuerySingleOrDefault<string>(
                "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = 11 LIMIT 1;",
                new { ejercicioId },
                transaction: tx);
            if (periodoId is null)
            {
                periodoId = Guid.CreateVersion7().ToString("D");
                cn.Execute(
                    "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');",
                    new { periodoId, ejercicioId },
                    tx);
            }

            var cuentasMov = new[]
            {
                SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
            };
            var asientoId = Guid.CreateVersion7().ToString("D");
            var txSaldoId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                """
                INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
                VALUES (@prodAhoId, 'AHORRO', @codAho, 'Ahorro Vista D65', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');
                INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
                VALUES (@evalAhoId, @prodAhoId, 'Riesgo liquidez', 'BAJO', 'Control', @resolucionId, '2026-01-05');
                UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalAhoId WHERE producto_id = @prodAhoId;
                INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, resolucion_id, saldo_minimo)
                VALUES (@componenteId, @prodAhoId, @codComp, 1, 1, @resolucionId, 0);

                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, estado,
                    total_debe, total_haber, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @numAsiento, @periodoId, '2026-11-26', 'DIARIO', 'AUTOMATICO', 'Saldo inicial garante prueba', 'BORRADOR',
                    @saldoGarante, @saldoGarante, @actorSistema, NULL, @hashAsiento
                );
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
                VALUES (@det1, @asientoId, @cta1, NULL, @saldoGarante, 0, 'Saldo inicial garante'),
                       (@det2, @asientoId, @cta2, @socioGaranteId, 0, @saldoGarante, 'Saldo inicial garante');
                UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @actorSistema WHERE asiento_id = @asientoId;

                INSERT INTO tes_transaccion (
                    transaccion_id, comprobante, turno_id, tipo_id, socio_id, fecha_contable, fecha_hora_real,
                    valor, estado, registrado_por, asiento_id, hash_registro
                ) VALUES (
                    @txSaldoId, @comp, NULL, @tipoTxId, @socioGaranteId, '2026-11-26', '2026-11-26T10:00:00.000Z',
                    @saldoGarante, 'V', @actorSistema, @asientoId, @hashTx
                );
                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza,
                    valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movId, @txSaldoId, @ctaGarId, @componenteId, 'C',
                    @saldoGarante, @saldoGarante, '2026-11-26', 1
                );
                INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
                VALUES (@ctaGarId, @componenteId, @saldoGarante);
                """,
                new
                {
                    prodAhoId,
                    codAho = $"AHO-D65-{sufijo}",
                    evalAhoId,
                    resolucionId = resolucionId.ToString("D"),
                    codComp = $"CAP-G65-{sufijo}",
                    asientoId,
                    numAsiento = $"AS-G65-{sufijo}",
                    periodoId,
                    saldoGarante = saldoGaranteCentavos,
                    actorSistema = SesionActual.UsuarioSistemaId.ToString("D"),
                    hashAsiento = new string('a', 64),
                    det1 = Guid.CreateVersion7().ToString("D"),
                    det2 = Guid.CreateVersion7().ToString("D"),
                    cta1 = cuentasMov[0],
                    cta2 = cuentasMov[1],
                    socioGaranteId = socioGaranteId.ToString("D"),
                    txSaldoId,
                    comp = $"CAP-G65-{sufijo}",
                    tipoTxId,
                    hashTx = new string('b', 64),
                    movId = Guid.CreateVersion7().ToString("D"),
                    ctaGarId = cuentaGaranteId.ToString("D"),
                    componenteId,
                },
                tx);
        }

        tx.Commit();
        return new EscenarioD65(
            oficial,
            creditoId,
            personaDeudorId,
            socioGaranteId,
            cuentaGaranteId);
    }

    private void MarcarCreditoCancelado(Guid creditoId)
    {
        using var cn = AbrirConexion();
        cn.Execute(
            "UPDATE cre_credito SET estado = 'CANCELADO', saldo_capital = 0 WHERE credito_id = @cid;",
            new { cid = creditoId.ToString("D") });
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
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba',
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
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D6.5', 'EXITO', @huella);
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
                ahora = AhoraUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD65(
        UsuarioPrueba OficialCredito,
        Guid CreditoId,
        Guid PersonaDeudorId,
        Guid SocioGaranteId,
        Guid CuentaGaranteId);
}
