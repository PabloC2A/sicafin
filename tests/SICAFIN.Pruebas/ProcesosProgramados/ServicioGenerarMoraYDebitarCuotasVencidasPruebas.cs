using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Historia", "SCRUM-75")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class ServicioGenerarMoraYDebitarCuotasVencidasPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-75/CA-2")]
    [Trait("Criterio", "SCRUM-75/CA-3")]
    public void MotorMora_EjemploNormativo46680Al16PorCiento35Dias_Da791Centavos()
    {
        var recargos = new RecargosMoraVigentes(500, 700, 900, 1000);
        var res = MotorMora.CalcularMoraAcumulada(
            Dinero.DeCentavos(46_680),
            Tasa.DeMillonesimas(160_000),
            diasRetraso: 35,
            baseDiasAnio: 360,
            recargos);

        Assert.True(res.EsExito);
        Assert.Equal(900L, res.Valor.RecargoAplicadoCentesimas);
        Assert.Equal(791L, res.Valor.MoraAcumulada.Centavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-75/CA-1")]
    [Trait("Criterio", "SCRUM-75/CA-4")]
    [Trait("Criterio", "SCRUM-75/CA-5")]
    [Trait("Criterio", "SCRUM-75/CA-6")]
    [Trait("Criterio", "SCRUM-75/CA-7")]
    [Trait("Criterio", "SCRUM-75/CA-10")]
    [Trait("Criterio", "SCRUM-75/CA-11")]
    [Trait("Criterio", "SCRUM-75/CA-12")]
    public async Task FlujoPrincipal_GeneraMoraSinDuplicarPasaNoDevengaYDebitaCuandoHayDisponible()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var esc = SembrarCreditoVencidoYAhorro(saldoAhorroCentavos: 100_000);
        var servicio = CrearServicio();
        var fechaCorte = new DateOnly(2026, 11, 26); // 15 días desde 2026-11-11 (tramo 1-15, 5% -> 327 centavos)

        // 1. Primera corrida sin débito: marca VENCIDA, genera mora 327 centavos y pasa crédito a NO_DEVENGA
        var r1 = await servicio.ProcesarVencidas(
            new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fechaCorte),
            TestContext.Current.CancellationToken);
        Assert.False(r1.EsFallo, r1.EsFallo ? r1.Error?.Mensaje : null);
        Assert.Equal(1, r1.Datos!.CuotasVencidasProcesadas);
        Assert.Equal(327L, r1.Datos.MoraGeneradaDeltaCentavos);

        // Correr el mismo día de nuevo no duplica la mora
        var r2 = await servicio.ProcesarVencidas(
            new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fechaCorte),
            TestContext.Current.CancellationToken);
        Assert.False(r2.EsFallo);
        Assert.Equal(0L, r2.Datos!.MoraGeneradaDeltaCentavos);

        using (var cn = AbrirConexion())
        {
            Assert.Equal("NO_DEVENGA", cn.ExecuteScalar<string>("SELECT estado_cartera FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId }));
            Assert.Equal(327L, cn.ExecuteScalar<long>("SELECT valor FROM cre_cargo_credito WHERE cuota_id = @q;", new { q = esc.CuotaId }));
        }

        // 2. Corrida con débito autorizado: debita mora (327) + interés (2000) + capital (46680) = 49007 centavos
        var cmdDebito = Guid.CreateVersion7();
        var r3 = await servicio.ProcesarVencidas(
            new GenerarMoraYDebitarCuotasComando(cmdDebito, fechaCorte, new HashSet<Guid> { esc.CreditoId }),
            TestContext.Current.CancellationToken);
        Assert.False(r3.EsFallo, r3.EsFallo ? r3.Error?.Mensaje : null);
        Assert.Equal(1, r3.Datos!.CuotasDebitadas);
        Assert.Equal(49_007L, r3.Datos.TotalDebitadoCentavos);

        using (var cn = AbrirConexion())
        {
            Assert.Equal("PAGADA", cn.ExecuteScalar<string>("SELECT estado FROM cre_cuota_credito WHERE cuota_id = @q;", new { q = esc.CuotaId }));
            Assert.Equal(50_993L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @c;", new { c = esc.CuentaId }));
            Assert.Equal(49_007L, cn.ExecuteScalar<long>("SELECT SUM(valor) FROM cre_pago_detalle;"));
            Assert.Equal(3L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_detalle;"));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DebitoAutomatico_ImputaCadaCargoIncluidoElCreadoElMismoDia(bool moraPrevia)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarCreditoVencidoYAhorro(100_000);
        var servicio = CrearServicio();
        var fecha = new DateOnly(2026, 11, 26);
        if (moraPrevia)
        {
            var previa = await servicio.ProcesarVencidas(
                new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fecha.AddDays(-1)), ct);
            Assert.True(previa.Exito);
        }

        var orden = new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fecha, new HashSet<Guid> { esc.CreditoId });
        var cobro = await servicio.ProcesarVencidas(orden, ct);
        Assert.True(cobro.Exito, cobro.Error?.Mensaje);
        Assert.True((await servicio.ProcesarVencidas(orden, ct)).Exito);
        using var cn = AbrirConexion();
        Assert.Equal(49_007L, cn.ExecuteScalar<long>("SELECT SUM(valor) FROM cre_pago_detalle;"));
        Assert.Equal(327L, cn.ExecuteScalar<long>("SELECT SUM(pagado) FROM cre_cargo_credito;"));
        Assert.Equal(moraPrevia ? 2L : 1L, cn.ExecuteScalar<long>("""
            SELECT COUNT(*) FROM cre_cargo_credito c JOIN cre_pago_detalle d USING(cargo_id)
            WHERE d.componente = 'MORA' AND d.valor = c.pagado AND c.pagado = c.valor;
            """));
        Assert.Equal(50_993L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-75/CA-8")]
    [Trait("Criterio", "SCRUM-75/CA-9")]
    public async Task DebitoAutomatico_BloqueoVigenteImpideDebitoYDisparadorSeTraduceSinSql()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var esc = SembrarCreditoVencidoYAhorro(saldoAhorroCentavos: 100_000);
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO aho_bloqueo_ahorro(bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor, desde, estado)
                VALUES(@id, @cuentaId, 'ENCAJE_CREDITO', @creditoId, 80000, '2026-11-01', 'VIGENTE');
                """,
                new { id = Guid.CreateVersion7(), cuentaId = esc.CuentaId, creditoId = esc.CreditoId });
        }

        var servicio = CrearServicio();
        var fechaCorte = new DateOnly(2026, 11, 26);

        // saldo contable 100000 - bloqueo vigente 80000 = disponible 20000 (< cuota 49007) -> no se debita
        var res = await servicio.ProcesarVencidas(
            new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fechaCorte, new HashSet<Guid> { esc.CreditoId }),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(0, res.Datos!.CuotasDebitadas);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(100_000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @c;", new { c = esc.CuentaId }));

            // rechazo de disparador SQLite se traduce a código funcional sin texto SQL
            var ex = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() =>
                cn.Execute("DELETE FROM aud_evento_bitacora;"));
            var traducido = new TraductorErrores().Traducir(ex);
            Assert.StartsWith("E-", traducido.Codigo, StringComparison.Ordinal);
            Assert.DoesNotContain("SQLite", traducido.Mensaje, StringComparison.OrdinalIgnoreCase);
        }
    }

    private ServicioGenerarMoraYDebitarCuotasVencidas CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));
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
        return new ServicioGenerarMoraYDebitarCuotasVencidas(
            ejecutor,
            sesion,
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new CuentaAhorroRepositorio(),
            new ProcesosFinancierosRepositorio(),
            new SICAFIN.Infraestructura.Datos.Repositorios.Credito.PagoCreditoRepositorio(),
            contab);
    }

    private (Guid CreditoId, Guid CuotaId, Guid CuentaId) SembrarCreditoVencidoYAhorro(long saldoAhorroCentavos)
    {
        using var cn = AbrirConexion();
        var p = Guid.CreateVersion7();
        var s = Guid.CreateVersion7();
        var cuenta = Guid.CreateVersion7();
        var prodAho = Guid.CreateVersion7();
        var comp = Guid.CreateVersion7();
        var prodCre = Guid.CreateVersion7();
        var sol = Guid.CreateVersion7();
        var cre = Guid.CreateVersion7();
        var cuota = Guid.CreateVersion7();
        var ej = Guid.CreateVersion7();
        var per = Guid.CreateVersion7();
        var tipoPago = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'TRANSF_AHO' LIMIT 1;");
        var tipoDep = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'NOTA_CREDITO' LIMIT 1;");
        var segId = cn.ExecuteScalar<Guid>("SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'MICRO_MINORISTA' LIMIT 1;");
        var tasaMax = cn.ExecuteScalar<long>("SELECT tasa_efectiva_maxima FROM cre_tasa_maxima WHERE segmento_id = @segId ORDER BY vigente_desde DESC LIMIT 1;", new { segId });
        var org = Guid.CreateVersion7();
        var ses = Guid.CreateVersion7();
        var res = Guid.CreateVersion7();
        var man = Guid.CreateVersion7();
        var vman = Guid.CreateVersion7();
        var asIni = Guid.CreateVersion7();
        var txIni = Guid.CreateVersion7();
        var movIni = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-75','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-75','PRV-75','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-75','CAN-75','Centro','URBANA');

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@ses,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@ses,'RES-D153-001','OTRA','Aprobación manual crédito',5,0,0,0);
            INSERT INTO pla_manual_interno(manual_id,tipo) VALUES(@man,'CREDITO');
            INSERT INTO pla_version_manual(version_manual_id,manual_id,version,resolucion_aprobacion_id,vigente_desde)
            VALUES(@vman,@man,1,@res,'2026-01-05');

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p,'N','C','1770750001','Pedro','Mora','1988-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s,@p,'SOC-D153-1','2025-01-10','ACTIVO',1);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mat,@tipoPago,@ctaDebe,@ctaHaber,'2026-01-01');

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,vigente_desde)
            VALUES(@prodAho,'AHORRO','AHO-V-75','Ahorro Vista','EN_EVALUACION','2025-01-01'),
                  (@prodCre,'CREDITO','CRE-M-75','Microcredito','EN_EVALUACION','2025-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prodAho,@prodAho,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prodAho WHERE producto_id=@prodAho;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@comp,@prodAho,'VISTA',1,1,0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,estado)
            VALUES(@cuenta,@s,'CTA-D153-001','V','DA','2025-01-10',@saldo,'ACTIVA');

            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asIni,'ASI-75-0001',@per,'2026-11-01','DIARIO','AUTOMATICO','Saldo inicial ahorro',@saldo,@saldo,'BORRADOR',@sys,'0000000000000000000000000000000000000000000000000000000000000001');
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
            VALUES(@d1,@asIni,@ctaDebe,@saldo,0),
                  (@d2,@asIni,@ctaHaber,0,@saldo);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asIni;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txIni,'CMP-75-0001',@tipoDep,@s,'2026-11-01','2026-11-01T10:00:00.000Z',@saldo,'V',@sys,@asIni,'0000000000000000000000000000000000000000000000000000000000000002');
            INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuenta, @comp);
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movIni,@txIni,@cuenta,@comp,'C',@saldo,@saldo,'2026-11-01',1);

            INSERT INTO cre_producto_credito(producto_id,segmento_id,nombre,metodo,tasa_nominal_anual,monto_maximo,plazo_max_meses,pct_encaje,garantes_requeridos)
            VALUES(@prodCre,@segId,'Microcredito','FRANCES',160000,500000,36,0,0);
            INSERT INTO cre_solicitud_credito(solicitud_id,socio_id,producto_id,version_manual_id,monto,plazo_meses,destino,capacidad_pago,pct_sobre_activos,socio_es_dignatario,estado)
            VALUES(@sol,@s,@prodCre,@vman,46680,1,'CAPITAL_TRABAJO',100000,10000,0,'APROBADA');
            INSERT INTO cre_credito(credito_id,numero_operacion,solicitud_id,socio_id,producto_id,monto,numero_cuotas,periodicidad_pago,
                tipo_origen,origen_operacion,tipo_operacion,destino_financiero,actividad_destino,parroquia_destino_id,
                fecha_concesion,fecha_vencimiento,tasa_nominal_anual,tasa_efectiva_anual,fecha_desembolso,tasa_maxima_aplicada,
                saldo_capital,estado_cartera,estado)
            VALUES(@cre,'CRE-D153-001',@sol,@s,@prodCre,46680,1,'MENSUAL','NUEVA','PROPIA','NORMAL','COMERCIO','VENTAS','PAR-75',
                '2026-11-01','2026-11-11',160000,172271,'2026-11-01',@tasaMax,46680,'POR_VENCER','VIGENTE');
            INSERT INTO cre_cuota_credito(cuota_id,credito_id,numero,vencimiento,capital,interes,capital_pagado,interes_pagado,estado)
            VALUES(@cuota,@cre,1,'2026-11-11',46680,2000,0,0,'PENDIENTE');
            """,
            new
            {
                org,
                ses,
                res,
                man,
                vman,
                segId,
                tasaMax,
                p,
                s,
                cuenta,
                prodAho,
                comp,
                prodCre,
                sol,
                cre,
                cuota,
                ej,
                per,
                fop = Guid.CreateVersion7(),
                saldo = saldoAhorroCentavos,
                mat = Guid.CreateVersion7(),
                tipoPago,
                tipoDep,
                asIni,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                txIni,
                movIni,
                sys = SesionActual.UsuarioSistemaId,
                ctaDebe = SemillaContablePrueba.CuentaEfectivo110105,
                ctaHaber = SemillaContablePrueba.CuentaBancos110310,
            });

        return (cre, cuota, cuenta);
    }
}
