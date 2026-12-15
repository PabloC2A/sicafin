using System.Globalization;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class RemediacionOla1AhorroEInteresesPruebas : BaseDePrueba
{
    [Fact]
    public async Task DevengarDia_ActualizaInteresAcumuladoYContabiliza410115A250105()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var ct = TestContext.Current.CancellationToken;

        var (cuentaId, _) = SembrarEscenarioAhorroYPeriodo(
            saldoCentavos: 50_000,
            estado: "ACTIVA",
            fechaUltimoMovimiento: new DateOnly(2026, 10, 15));

        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);

        var servicioDevengo = new ServicioDevengarInteresDiario(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new ProcesosFinancierosRepositorio(),
            new AsientoContableRepositorio());

        var inicio = new DateOnly(2026, 11, 1);
        for (var i = 0; i < 30; i++)
        {
            var res = await servicioDevengo.DevengarDia(
                new DevengarInteresDiarioComando(Guid.CreateVersion7(), inicio.AddDays(i)),
                ct);
            Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        }

        using var cn = AbrirConexion();
        var interesAcumulado = cn.ExecuteScalar<long>(
            "SELECT interes_acumulado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cuentaId;",
            new { cuentaId });
        Assert.Equal(167L, interesAcumulado);

        var debe410115 = cn.ExecuteScalar<long>(
            """
            SELECT COALESCE(SUM(d.debe), 0)
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE a.estado = 'APROBADO'
              AND p.codigo = '410115'
              AND d.referencia LIKE 'DEVENGO-%';
            """);
        var haber250105 = cn.ExecuteScalar<long>(
            """
            SELECT COALESCE(SUM(d.haber), 0)
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE a.estado = 'APROBADO'
              AND p.codigo = '250105'
              AND d.referencia LIKE 'DEVENGO-%';
            """);

        Assert.Equal(167L, debe410115);
        Assert.Equal(167L, haber250105);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    public async Task CapitalizarMes_PreservaFechaUltimoMovimientoYEstadoInactivaYSinResetearAntiguedad()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var ct = TestContext.Current.CancellationToken;

        var fechaUltActiva = new DateOnly(2026, 9, 15);
        var fechaUltInactiva = new DateOnly(2025, 6, 1);

        var compDominioId = Guid.CreateVersion7();
        var cuentaDominioActiva = CuentaAhorro.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "CTA-DOM-ACT",
            "V",
            "DA",
            new DateOnly(2025, 1, 1),
            Dinero.DeDolares(100m),
            Dinero.Cero,
            Dinero.DeCentavos(167),
            Dinero.DeDolares(100m),
            fechaUltActiva,
            EstadoCuentaAhorro.Activa,
            null,
            null,
            Guid.CreateVersion7(),
            compDominioId,
            1);
        var resDom = cuentaDominioActiva.CapitalizarInteres(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            compDominioId,
            Dinero.DeCentavos(167),
            new DateOnly(2026, 11, 30));
        Assert.True(resDom.EsExito);
        Assert.Equal(fechaUltActiva, cuentaDominioActiva.FechaUltimoMovimiento);

        var (ctaActivaId, compId) = SembrarEscenarioAhorroYPeriodo(
            saldoCentavos: 50_000,
            estado: "ACTIVA",
            fechaUltimoMovimiento: fechaUltActiva,
            numeroCuenta: "CTA-CAP-ACT",
            identificacionSocio: "1770700001");
        var ctaInactivaId = SembrarCuentaAdicionalEnEscenario(
            compId,
            saldoCentavos: 50_000,
            estado: "INACTIVA",
            fechaUltimoMovimiento: fechaUltInactiva,
            numeroCuenta: "CTA-CAP-INA",
            identificacionSocio: "1770700002",
            numeroSocio: "SOC-CAP-2");

        Sembrar30Devengos(ctaActivaId);
        Sembrar30Devengos(ctaInactivaId);

        using (var cnPrep = AbrirConexion())
        {
            cnPrep.Execute(
                """
                UPDATE aho_cuenta_ahorro SET interes_acumulado = 167 WHERE cuenta_ahorro_id IN (@ctaActivaId, @ctaInactivaId);
                UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE fecha_negocio = '2026-11-26';
                UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z' WHERE fecha_negocio = '2026-11-26';
                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (@fopId, '2026-11-30', 'ABIERTA', '2026-11-30T08:00:00.000Z', @sys);
                """,
                new { ctaActivaId, ctaInactivaId, fopId = Guid.CreateVersion7(), sys = SesionActual.UsuarioSistemaId });
        }

        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);
        var sesionActual = new SesionActual();
        var contab = new Contabilizar(
            uow,
            sesionActual,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        var servicioCap = new ServicioCapitalizarIntereses(
            ejecutor,
            sesionActual,
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new CuentaAhorroRepositorio(),
            new ProcesosFinancierosRepositorio(),
            new AlertaLavadoRepositorio(),
            contab);

        var capRes = await servicioCap.CapitalizarMes(
            new CapitalizarInteresesComando(Guid.CreateVersion7(), new DateOnly(2026, 11, 30)),
            ct);
        Assert.False(capRes.EsFallo, capRes.EsFallo ? capRes.Error?.Mensaje : null);
        Assert.Equal(2, capRes.Datos!.CuentasCapitalizadas);

        using var cn = AbrirConexion();
        var filaActiva = cn.QuerySingle<(string Estado, string? FechaUltMov, long Saldo, long InteresAcum)>(
            "SELECT estado, fecha_ultimo_movimiento, saldo_contable, interes_acumulado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @ctaActivaId;",
            new { ctaActivaId });
        Assert.Equal("ACTIVA", filaActiva.Estado);
        Assert.Equal("2026-09-15", filaActiva.FechaUltMov);
        Assert.Equal(50_167L, filaActiva.Saldo);
        Assert.Equal(0L, filaActiva.InteresAcum);

        var filaInactiva = cn.QuerySingle<(string Estado, string? FechaUltMov, long Saldo, long InteresAcum)>(
            "SELECT estado, fecha_ultimo_movimiento, saldo_contable, interes_acumulado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @ctaInactivaId;",
            new { ctaInactivaId });
        Assert.Equal("INACTIVA", filaInactiva.Estado);
        Assert.Equal("2025-06-01", filaInactiva.FechaUltMov);
        Assert.Equal(50_167L, filaInactiva.Saldo);
        Assert.Equal(0L, filaInactiva.InteresAcum);

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    public async Task ServicioSegundoPlano_EnFechaAbierta_NoMarcaDevengoNiCapitalizacionAntesDelCierreDiario()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ct = TestContext.Current.CancellationToken;
        var finDeMes = new DateOnly(2026, 11, 30);

        using (var cnPrep = AbrirConexion())
        {
            cnPrep.Execute(
                """
                UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE fecha_negocio = '2026-11-26';
                UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z' WHERE fecha_negocio = '2026-11-26';
                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (@fopId, '2026-11-30', 'ABIERTA', '2026-11-30T08:00:00.000Z', @sys);
                """,
                new { fopId = Guid.CreateVersion7(), sys = SesionActual.UsuarioSistemaId });
        }

        using var proveedor = CrearProveedorIntegrado(new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero));
        var bg = new ServicioSegundoPlanoProcesos(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            proveedor.GetRequiredService<TimeProvider>(),
            NullLogger<ServicioSegundoPlanoProcesos>.Instance);

        await bg.EjecutarCicloSeguroAsync(ct);

        using var cn = AbrirConexion();
        var codigosIntradia = (await cn.QueryAsync<string>(
            """
            SELECT proceso_codigo
            FROM aud_ejecucion_proceso
            WHERE fecha_negocio = @fecha
            ORDER BY proceso_codigo;
            """,
            new { fecha = finDeMes.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })).ToArray();

        Assert.DoesNotContain("COB_DEVENGO_INTERES_DIARIO", codigosIntradia);
        Assert.DoesNotContain("COB_CAPITALIZACION_MENSUAL", codigosIntradia);
        Assert.Equal("ABIERTA", cn.ExecuteScalar<string>("SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = '2026-11-30';"));

        using var ambito = proveedor.CreateScope();
        using var sesionSys = new SesionActual().AmbitoSistema();
        var orquestador = ambito.ServiceProvider.GetRequiredService<IOrquestadorCicloProcesosProgramados>();

        var cierreRes = await orquestador.EjecutarCierreDiarioAsync(
            finDeMes,
            _ => Task.FromResult(Resultado.Exito()),
            ct);

        Assert.True(cierreRes.EsExito, cierreRes.EsFallo ? cierreRes.Error.Mensaje : string.Empty);

        var codigosAlCierre = (await cn.QueryAsync<string>(
            """
            SELECT proceso_codigo
            FROM aud_ejecucion_proceso
            WHERE fecha_negocio = @fecha AND estado = 'COMPLETADO'
            ORDER BY proceso_codigo;
            """,
            new { fecha = finDeMes.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })).ToArray();

        Assert.Contains("COB_DEVENGO_INTERES_DIARIO", codigosAlCierre);
        Assert.Contains("COB_CAPITALIZACION_MENSUAL", codigosAlCierre);
        Assert.Equal("CERRADA", cn.ExecuteScalar<string>("SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = '2026-11-30';"));
        Assert.Equal("ABIERTA", cn.ExecuteScalar<string>("SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = '2026-12-01';"));
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServiceProvider CrearProveedorIntegrado(DateTimeOffset ahoraUtc)
    {
        var fabrica = CrearFabrica();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.RemoveAll<FabricaConexiones>();
        servicios.AddSingleton(fabrica);
        servicios.RemoveAll<TimeProvider>();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(ahoraUtc));
        return servicios.BuildServiceProvider();
    }

    private (Guid CuentaId, Guid VersionProductoId) SembrarEscenarioAhorroYPeriodo(
        long saldoCentavos,
        string estado,
        DateOnly fechaUltimoMovimiento,
        string numeroCuenta = "CTA-OLA1-001",
        string identificacionSocio = "1770700001")
    {
        using var cn = AbrirConexion();
        var p = Guid.CreateVersion7();
        var s = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var prod = Guid.CreateVersion7();
        var comp = Guid.CreateVersion7();
        var tasa = Guid.CreateVersion7();
        var ej = Guid.CreateVersion7();
        var per = Guid.CreateVersion7();
        var tipoNota = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'NOTA_CREDITO' LIMIT 1;");
        var sys = SesionActual.UsuarioSistemaId;
        var asIni = Guid.CreateVersion7();
        var txIni = Guid.CreateVersion7();
        var movIni = Guid.CreateVersion7();
        var d1 = Guid.CreateVersion7();
        var d2 = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p,'N','C',@identificacionSocio,'Ahorrista','Prueba','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s,@p,'SOC-OLA1-1','2025-01-10','ACTIVO',1);
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,vigente_desde)
            VALUES(@prod,'AHORRO','AHO-OLA1','Ahorro Ola 1','EN_EVALUACION','2025-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prod,@prod,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prod WHERE producto_id=@prod;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@comp,@prod,'VISTA',1,1,0);
            INSERT INTO aho_tasa_ahorro(tasa_id,version_producto_id,tasa_nominal_anual,vigente_desde)
            VALUES(@tasa,@comp,40000,'2025-01-01');
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,fecha_ultimo_movimiento,estado)
            VALUES(@c,@s,@numeroCuenta,'V','DA','2025-01-10',@saldo,@fechaUltMov,@estado);
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES (@c,@comp);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asIni,'ASI-INI-S3',@per,'2026-11-01','DIARIO','AUTOMATICO','Saldo inicial',@saldo,@saldo,'BORRADOR',@sys,'0000000000000000000000000000000000000000000000000000000000000011');
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
            VALUES(@d1,@asIni,@ctaDebe,@saldo,0),
                  (@d2,@asIni,@ctaHaber,0,@saldo);
            UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id=@asIni;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txIni,'CMP-INI-S3',@tipoNota,@s,'2026-11-01','2026-11-01T10:00:00.000Z',@saldo,'V',@sys,@asIni,'0000000000000000000000000000000000000000000000000000000000000012');
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movIni,@txIni,@c,@comp,'C',@saldo,@saldo,'2026-11-01',1);
            """,
            new
            {
                p,
                identificacionSocio,
                s,
                prod,
                comp,
                tasa,
                c,
                numeroCuenta,
                saldo = saldoCentavos,
                fechaUltMov = fechaUltimoMovimiento,
                estado,
                ej,
                per,
                asIni,
                sys,
                d1,
                d2,
                ctaDebe = SemillaContablePrueba.CuentaBancos110310,
                ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135,
                txIni,
                tipoNota,
                movIni,
            });
        return (c, comp);
    }

    private Guid SembrarCuentaAdicionalEnEscenario(
        Guid versionProductoId,
        long saldoCentavos,
        string estado,
        DateOnly fechaUltimoMovimiento,
        string numeroCuenta,
        string identificacionSocio,
        string numeroSocio)
    {
        using var cn = AbrirConexion();
        var p = Guid.CreateVersion7();
        var s = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var tipoNota = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'NOTA_CREDITO' LIMIT 1;");
        var per = cn.ExecuteScalar<Guid>("SELECT p.periodo_contable_id FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id=p.ejercicio_id WHERE e.anio=2026 AND p.mes=11 LIMIT 1;");
        var sys = SesionActual.UsuarioSistemaId;
        var asIni = Guid.CreateVersion7();
        var txIni = Guid.CreateVersion7();
        var movIni = Guid.CreateVersion7();
        var d1 = Guid.CreateVersion7();
        var d2 = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p,'N','C',@identificacionSocio,'Ahorrista','Extra','1990-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s,@p,@numeroSocio,'2025-01-10','ACTIVO',1);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,fecha_ultimo_movimiento,estado)
            VALUES(@c,@s,@numeroCuenta,'V','DA','2025-01-10',@saldo,@fechaUltMov,@estado);
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES (@c,@versionProductoId);

            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asIni,'ASI-INI-S3B',@per,'2026-11-01','DIARIO','AUTOMATICO','Saldo inicial extra',@saldo,@saldo,'BORRADOR',@sys,'0000000000000000000000000000000000000000000000000000000000000021');
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
            VALUES(@d1,@asIni,@ctaDebe,@saldo,0),
                  (@d2,@asIni,@ctaHaber,0,@saldo);
            UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id=@asIni;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txIni,'CMP-INI-S3B',@tipoNota,@s,'2026-11-01','2026-11-01T10:00:00.000Z',@saldo,'V',@sys,@asIni,'0000000000000000000000000000000000000000000000000000000000000022');
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movIni,@txIni,@c,@versionProductoId,'C',@saldo,@saldo,'2026-11-01',1);
            """,
            new
            {
                p,
                identificacionSocio,
                s,
                numeroSocio,
                c,
                numeroCuenta,
                saldo = saldoCentavos,
                fechaUltMov = fechaUltimoMovimiento,
                estado,
                versionProductoId,
                asIni,
                per,
                sys,
                d1,
                d2,
                ctaDebe = SemillaContablePrueba.CuentaBancos110310,
                ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135,
                txIni,
                tipoNota,
                movIni,
            });
        return c;
    }

    private void Sembrar30Devengos(Guid cuentaId)
    {
        using var cn = AbrirConexion();
        var inicio = new DateOnly(2026, 11, 1);
        for (var i = 0; i < 30; i++)
        {
            cn.Execute(
                """
                INSERT INTO aho_interes_ahorro_diario(devengo_id,cuenta_ahorro_id,fecha,saldo_base,tasa,base_dias,interes)
                VALUES(@id,@c,@f,50000,40000,360,5555556);
                """,
                new { id = Guid.CreateVersion7(), c = cuentaId, f = inicio.AddDays(i) });
        }
    }
}
