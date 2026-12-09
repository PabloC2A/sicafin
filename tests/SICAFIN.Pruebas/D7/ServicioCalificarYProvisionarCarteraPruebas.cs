using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoYProvisiones;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D7;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-97")]
public sealed class ServicioCalificarYProvisionarCarteraPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid SegmentoConsumoId = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateOnly FechaCorteQ4 = new(2026, 12, 31);

    public ServicioCalificarYProvisionarCarteraPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-97/CA-2")]
    [Trait("Criterio", "SCRUM-97/CA-3")]
    public void Dominio_CalculadorProvisionYMotorCalificacion_CalculaEjemploExactoCA3()
    {
        // Ejemplo normativo SCRUM-97 CA-3: saldo USD 9.233,20 sin garantía autoliquidable, banda 20 % → USD 1.846,64.
        var saldo = Dinero.DeDolares(9_233.20m);
        var baseRes = CalculadorProvision.Base(saldo, Dinero.Cero);
        Assert.True(baseRes.EsExito);
        Assert.Equal(923_320L, baseRes.Valor.Centavos);

        var reqRes = CalculadorProvision.Requerida(baseRes.Valor, 20_000_000L);
        Assert.True(reqRes.EsExito);
        Assert.Equal(184_664L, reqRes.Valor.Centavos);

        // Con garantía autoliquidable de USD 1.000,00 → base USD 8.233,20 × 20 % = USD 1.646,64.
        var baseConGarantia = CalculadorProvision.Base(saldo, Dinero.DeDolares(1_000m));
        Assert.True(baseConGarantia.EsExito);
        var reqConGarantia = CalculadorProvision.Requerida(baseConGarantia.Valor, 20_000_000L);
        Assert.True(reqConGarantia.EsExito);
        Assert.Equal(164_664L, reqConGarantia.Valor.Centavos);

        var motor = new MotorCalificacion();
        var bandaC1 = new BandaProvisionVigente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MotorCalificacion.TipoActivoCartera,
            SegmentoConsumoId,
            "C1",
            MotorCalificacion.MetodoDiasMora,
            91,
            120,
            20_000_000L,
            39_990_000L,
            20_000_000L,
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1),
            null);

        var calRes = motor.CalificarCredito(
            new EntradaCalificacionCredito(
                Guid.CreateVersion7(),
                SegmentoConsumoId,
                FechaCorteQ4,
                DiasMora: 100,
                PorVencer: Dinero.DeDolares(5_000m),
                NoDevenga: Dinero.Cero,
                Vencido: Dinero.DeDolares(4_233.20m),
                CoberturaAutoliquidable: Dinero.Cero,
                CoberturaHipotecaria: Dinero.Cero,
                ProvisionPrevia: Dinero.Cero),
            [bandaC1]);

        Assert.True(calRes.EsExito);
        Assert.Equal("C1", calRes.Valor.Categoria);
        Assert.Equal(923_320L, calRes.Valor.BaseProvision.Centavos);
        Assert.Equal(184_664L, calRes.Valor.ProvisionRequerida.Centavos);
        Assert.True(calRes.Valor.PoliticaAprobadaPorDirectivo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-97/CA-1")]
    [Trait("Criterio", "SCRUM-97/CA-5")]
    [Trait("Criterio", "SCRUM-97/CA-6")]
    public async Task CalificarCartera_ConPoliticaAprobada_CongelaCorteContabilizaYEsIdempotente()
    {
        var escenario = SembrarEscenario(aprobarPoliticas: true, diasMora: 100, saldoCentavos: 923_320L);
        var servicio = CrearServicio();
        var comandoId = Guid.CreateVersion7();

        var ct = TestContext.Current.CancellationToken;
        using var ambito = EstablecerSesion(escenario.Contador);
        var res = await servicio.CalificarCartera(new CalificarCarteraComando(comandoId, FechaCorteQ4), ct);

        Assert.True(res.Exito, res.Error?.Mensaje);
        Assert.NotNull(res.Datos);
        Assert.Equal(1, res.Datos.TotalCreditosCalificados);
        Assert.Equal(923_320L, res.Datos.BaseProvisionTotalCentavos);
        Assert.True(res.Datos.ProvisionRequeridaTotalCentavos > 0);
        Assert.True(res.Datos.ContabilizadoConAprobacionDirectivo);
        Assert.NotNull(res.Datos.AsientoId);

        // CA-5: Reintento idempotente con el mismo ComandoId devuelve el resultado original sin duplicar.
        var reintento = await servicio.CalificarCartera(new CalificarCarteraComando(comandoId, FechaCorteQ4), ct);
        Assert.True(reintento.Exito, reintento.Error?.Mensaje);
        Assert.Equal(res.Datos.AsientoId, reintento.Datos!.AsientoId);

        using var cn = AbrirConexion();
        var totalCortes = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_corte_credito WHERE fecha_corte = '2026-12-31';");
        Assert.Equal(1L, totalCortes);

        var estadoAsiento = cn.ExecuteScalar<string>(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
            new { id = res.Datos.AsientoId!.Value.ToString("D") });
        Assert.Equal("APROBADO", estadoAsiento);

        // CA-6: bitácora íntegra.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-97/CA-4")]
    public async Task CalificarCartera_SinPeriodoAbierto_RechazaConErrorFuncionalCon008()
    {
        var escenario = SembrarEscenario(aprobarPoliticas: true, diasMora: 10, saldoCentavos: 100_000L, cerrarPeriodo: true);
        var servicio = CrearServicio();

        using var ambito = EstablecerSesion(escenario.Contador);
        var res = await servicio.CalificarCartera(
            new CalificarCarteraComando(Guid.CreateVersion7(), FechaCorteQ4),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CodigosError.Con008, res.Error!.Codigo);
    }

    private ServicioCalificarYProvisionarCartera CrearServicio()
    {
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId ?? SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);

        return new ServicioCalificarYProvisionarCartera(
            ejecutor,
            new RiesgoYProvisionesRepositorio(),
            new AsientoContableRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion);
    }

    private EscenarioSembrado SembrarEscenario(
        bool aprobarPoliticas,
        int diasMora,
        long saldoCentavos,
        bool cerrarPeriodo = false)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var contador = SembrarUsuarioContador(cn, tx);
        AsegurarPeriodo(cn, tx, FechaCorteQ4, cerrarPeriodo ? "CERRADO" : "ABIERTO");

        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var prodId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();
        var suf = Guid.CreateVersion7().ToString("N")[^6..];

        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES (@prv, 'Pichincha');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@can, @prv, 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@par, @can, 'Centro', 'URBANA');

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-11-20T10:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionOrgId, @numRes, 'OTRA', 'Aprobación política de provisiones D7.1', 10, 0, 0, 0);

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
            VALUES (@prodId, 'CREDITO', @codProd, 'Consumo D7', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo crédito', 'MEDIO', 'Control', @resolucionId, '2026-01-05');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodId, @segId, 'Consumo D7', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucionId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', @idSocio, 'Carlos', 'Vera',
                '1985-05-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 200000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, @numSocio, '2024-01-01', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solicitudId, @socioId, @prodId, @versionManualId, @saldo, 12,
                'Consumo personal', 200000, 10000, 0, @resolucionId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, saldo_capital, capital_vencido, dias_mora, estado_cartera, estado
            ) VALUES (
                @creditoId, @numOp, @solicitudId, @socioId, @prodId, @saldo, 12,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', @par, 'GQ',
                '2026-11-10', '2027-11-10', 12000000, 12000000,
                '2026-11-10', 16770000, @saldo, @saldo, @diasMora, 'VENCIDA', 'VIGENTE'
            );
            """,
            new
            {
                prv = $"PRV-{suf}",
                can = $"CAN-{suf}",
                par = $"PAR-{suf}",
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrgId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numRes = $"RES-D71-{suf}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                prodId = prodId.ToString("D"),
                codProd = $"CRE-D71-{suf}",
                evalId = evalId.ToString("D"),
                segId = SegmentoConsumoId.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                idSocio = "1797000001",
                socioId = socioId.ToString("D"),
                numSocio = $"SOC-D71-{suf}",
                solicitudId = solicitudId.ToString("D"),
                creditoId = creditoId.ToString("D"),
                numOp = $"OP-D71-{suf}",
                saldo = saldoCentavos,
                diasMora,
            },
            tx);

        if (aprobarPoliticas)
        {
            var politicas = cn.Query<(string PoliticaId, string MatrizId, long Pct)>(
                """
                SELECT p.politica_provision_id, p.matriz_calificacion_id, p.pct_provision
                FROM cre_politica_provision p
                JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
                WHERE m.tipo_activo = 'CARTERA'
                  AND m.segmento_id = @segId
                  AND p.vigente_hasta IS NULL;
                """,
                new { segId = SegmentoConsumoId.ToString("D") },
                tx).ToArray();

            foreach (var pol in politicas)
            {
                cn.Execute(
                    "UPDATE cre_politica_provision SET vigente_hasta = '2026-11-30' WHERE politica_provision_id = @id;",
                    new { id = pol.PoliticaId },
                    tx);

                cn.Execute(
                    """
                    INSERT INTO cre_politica_provision (politica_provision_id, matriz_calificacion_id, pct_provision, resolucion_id, vigente_desde)
                    VALUES (@nuevoId, @matrizId, @pct, @resolucionId, '2026-12-01');
                    """,
                    new
                    {
                        nuevoId = Guid.CreateVersion7().ToString("D"),
                        matrizId = pol.MatrizId,
                        pct = pol.Pct,
                        resolucionId = resolucionId.ToString("D"),
                    },
                    tx);
            }
        }

        tx.Commit();
        return new EscenarioSembrado(contador, creditoId, resolucionId);
    }

    private static UsuarioSembrado SembrarUsuarioContador(SqliteConnection cn, SqliteTransaction tx)
    {
        var suf = Guid.CreateVersion7().ToString("N")[^6..];
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Contador', 'D7',
                '1989-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-31T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion = "1797000002",
                usuarioId = usuarioId.ToString("D"),
                nombre = $"contador.d71.{suf}",
                rolId = IdRolContador.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                permiso = ServicioCalificarYProvisionarCartera.PermisoCalificarCartera,
            },
            tx);

        return new UsuarioSembrado(usuarioId, sesionId, $"contador.d71.{suf}");
    }

    private static void AsegurarPeriodo(SqliteConnection cn, SqliteTransaction tx, DateOnly fecha, string estado)
    {
        var ejercicioId = cn.QuerySingleOrDefault<string?>(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio LIMIT 1;",
            new { anio = fecha.Year },
            tx);

        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, @anio, 'ABIERTO');",
                new { id = ejercicioId, anio = fecha.Year },
                tx);
        }

        var periodoId = cn.QuerySingleOrDefault<string?>(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes LIMIT 1;",
            new { ejercicioId, mes = fecha.Month },
            tx);

        if (periodoId is null)
        {
            cn.Execute(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, @mes, @estado);",
                new { id = Guid.CreateVersion7().ToString("D"), ejercicioId, mes = fecha.Month, estado },
                tx);
        }
        else if (!string.Equals(estado, "ABIERTO", StringComparison.Ordinal))
        {
            cn.Execute(
                "UPDATE con_periodo_contable SET estado = @estado WHERE periodo_contable_id = @periodoId;",
                new { periodoId, estado },
                tx);
        }
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [ServicioCalificarYProvisionarCartera.RolContador]);

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);
    private sealed record EscenarioSembrado(UsuarioSembrado Contador, Guid CreditoId, Guid ResolucionId);
}
