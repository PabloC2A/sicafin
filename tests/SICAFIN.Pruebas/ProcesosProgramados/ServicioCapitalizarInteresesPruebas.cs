using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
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
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Historia", "SCRUM-60")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class ServicioCapitalizarInteresesPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-60/CA-1")]
    [Trait("Criterio", "SCRUM-60/CA-2")]
    [Trait("Criterio", "SCRUM-60/CA-4")]
    [Trait("Criterio", "SCRUM-60/CA-6")]
    [Trait("Criterio", "SCRUM-60/CA-7")]
    [Trait("Criterio", "SCRUM-60/CA-8")]
    public async Task CapitalizarMes_AcreditaInteresContabilizaAtomicamenteYAplicaExcepcionResu()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        // Saldo cerca de UMBRAL_RESU ($10,000 = 1_000_000 centavos) para validar
        var cuentaId = SembrarEscenarioCapitalizacion(saldoInicialCentavos: 999_900);
        var servicio = CrearServicio();

        var cmdId = Guid.CreateVersion7();
        var res = await servicio.CapitalizarMes(
            new CapitalizarInteresesComando(cmdId, new DateOnly(2026, 11, 26)),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        if (res.Datos!.CuentasConError != 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(Environment.NewLine, res.Datos.Errores.Select(e => e.Mensaje)));
        }
        Assert.Equal(0, res.Datos.CuentasConError);
        Assert.Equal(1, res.Datos.CuentasCapitalizadas);
        Assert.Equal(167L, res.Datos.TotalInteresCapitalizadoCentavos);
        Assert.Equal(1, res.Datos.AlertasResuGeneradas);

        // Idempotencia
        var rep = await servicio.CapitalizarMes(
            new CapitalizarInteresesComando(cmdId, new DateOnly(2026, 11, 26)),
            TestContext.Current.CancellationToken);
        Assert.False(rep.EsFallo);
        Assert.Equal(167L, rep.Datos!.TotalInteresCapitalizadoCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(1_000_067L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cuentaId;", new { cuentaId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT interes_acumulado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cuentaId;", new { cuentaId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-60/CA-3")]
    [Trait("Criterio", "SCRUM-60/CA-5")]
    public async Task CapitalizarMes_CuentaConErrorSeRegistraEnInformeSinExponerSql()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        _ = SembrarEscenarioCapitalizacion(saldoInicialCentavos: 50_000);
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        var servicio = CrearServicio();
        var res = await servicio.CapitalizarMes(
            new CapitalizarInteresesComando(Guid.CreateVersion7(), new DateOnly(2026, 11, 26)),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(0, res.Datos!.CuentasCapitalizadas);
        Assert.Equal(1, res.Datos.CuentasConError);
        var error = Assert.Single(res.Datos.Errores);
        Assert.StartsWith("E-", error.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private ServicioCapitalizarIntereses CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var contab = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());
        return new ServicioCapitalizarIntereses(
            ejecutor,
            sesion,
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new CuentaAhorroRepositorio(),
            new ProcesosFinancierosRepositorio(),
            new AlertaLavadoRepositorio(),
            contab);
    }

    private Guid SembrarEscenarioCapitalizacion(long saldoInicialCentavos)
    {
        using var cn = AbrirConexion();
        var p = Guid.CreateVersion7();
        var s = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var prod = Guid.CreateVersion7();
        var comp = Guid.CreateVersion7();
        var ej = Guid.CreateVersion7();
        var per = Guid.CreateVersion7();
        var org = Guid.CreateVersion7();
        var ses = Guid.CreateVersion7();
        var res = Guid.CreateVersion7();
        var pOf = Guid.CreateVersion7();
        var cpOf = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var tipoCap = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'CAPITALIZACION' LIMIT 1;");
        var tipoDep = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'NOTA_CREDITO' LIMIT 1;");

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p,'N','C','1770600001','Maria','Capital','1990-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2025-01-01T00:00:00.000Z'),
                  (@pOf,'N','C','1770600099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s,@p,'SOC-D152-1','2025-01-10','ACTIVO',1);
            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@ses,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@ses,'RES-D152-001','OTRA','Designación oficial',5,0,0,0);
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D152','2026-01-05','UAFE-152',40);

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,vigente_desde)
            VALUES(@prod,'AHORRO','AHO-VISTA-60','Ahorro Vista','EN_EVALUACION','2025-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prod,@prod,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prod WHERE producto_id=@prod;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@comp,@prod,'VISTA',1,1,0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,interes_acumulado,estado)
            VALUES(@c,@s,'CTA-D152-001','V','DA','2025-01-10',@saldo,167,'ACTIVA');
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES (@c,@comp);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mat,@tipoCap,@ctaDebe,@ctaHaber,'2026-01-01');
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asIni,'ASI-INICIAL',@per,'2026-11-01','DIARIO','AUTOMATICO','Saldo inicial ahorro',@saldo,@saldo,'BORRADOR',@sys,'0000000000000000000000000000000000000000000000000000000000000001');
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
            VALUES(@d1,@asIni,@ctaDebe,@saldo,0),
                  (@d2,@asIni,@ctaHaber,0,@saldo);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asIni;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txIni,'CMP-INICIAL',@tipoDep,@s,'2026-11-01','2026-11-01T10:00:00.000Z',@saldo,'V',@sys,@asIni,'0000000000000000000000000000000000000000000000000000000000000002');
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movIni,@txIni,@c,@comp,'C',@saldo,@saldo,'2026-11-01',1);
            """,
            new
            {
                p,
                pOf,
                s,
                org,
                ses,
                res,
                cpOf,
                ofId,
                prod,
                comp,
                c,
                saldo = saldoInicialCentavos,
                ej,
                per,
                fop = Guid.CreateVersion7(),
                sys = SesionActual.UsuarioSistemaId,
                mat = Guid.CreateVersion7(),
                tipoDep,
                asIni = Guid.CreateVersion7(),
                txIni = Guid.CreateVersion7(),
                movIni = Guid.CreateVersion7(),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                tipoCap,
                ctaDebe = SemillaContablePrueba.CuentaBancos110310,
                ctaHaber = SemillaContablePrueba.CuentaEfectivo110105,
            });

        // 30 devengos diarios de 5_555_556 millonésimas de centavo = 167 centavos exactos
        var inicio = new DateOnly(2026, 11, 1);
        for (var i = 0; i < 30; i++)
        {
            cn.Execute(
                """
                INSERT INTO aho_interes_ahorro_diario(devengo_id,cuenta_ahorro_id,fecha,saldo_base,tasa,base_dias,interes)
                VALUES(@id,@c,@f,50000,40000,360,5555556);
                """,
                new { id = Guid.CreateVersion7(), c, f = inicio.AddDays(i) });
        }

        return c;
    }
}
