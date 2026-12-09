using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-149")]
public sealed class ServicioRegistrarNotaDeDebitoODeCreditoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-149/CA-1")]
    [Trait("Criterio", "SCRUM-149/CA-5")]
    [Trait("Criterio", "SCRUM-149/CA-9")]
    [Trait("Criterio", "SCRUM-149/CA-10")]
    [Trait("Criterio", "SCRUM-149/CA-11")]
    public async Task FlujoPrincipal_NotaDebitoYNotaCredito_SinTurnoConSoporteYIdempotente()
    {
        var esc = SembrarEscenario(saldoInicialCentavos: 200_000, requiereDobleFirma: false);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]);

        var cmdDebito = new RegistrarNotaContableComando(
            Guid.CreateVersion7(),
            esc.CuentaId,
            null,
            "DEBITO",
            40_000,
            "Ajuste por comisión bancaria",
            "MEMO-CONT-2026-001");

        var deb = await servicio.RegistrarNota(cmdDebito, TestContext.Current.CancellationToken);
        Assert.False(deb.EsFallo, deb.EsFallo ? deb.Error?.Mensaje : null);
        Assert.Equal(160_000, deb.Datos!.SaldoResultanteCentavos);
        Assert.Equal("MEMO-CONT-2026-001", deb.Datos.DocumentoSoporte);

        var repetido = await servicio.RegistrarNota(cmdDebito, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(deb.Datos.TransaccionId, repetido.Datos!.TransaccionId);

        var cred = await servicio.RegistrarNota(
            new RegistrarNotaContableComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                "CREDITO",
                25_000,
                "Devolución de cargo",
                "MEMO-CONT-2026-002"),
            TestContext.Current.CancellationToken);
        Assert.False(cred.EsFallo, cred.EsFallo ? cred.Error?.Mensaje : null);
        Assert.Equal(185_000, cred.Datos!.SaldoResultanteCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-149/CA-2")]
    [Trait("Criterio", "SCRUM-149/CA-7")]
    public async Task NotaDebitoSuperaDisponibleYNuevoCreditoAlcanzaResu_RechazaYGeneraAlertaPla()
    {
        var esc = SembrarEscenario(saldoInicialCentavos: 950_000, requiereDobleFirma: false, bloqueoCentavos: 900_000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]);

        var deb = await servicio.RegistrarNota(
            new RegistrarNotaContableComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                "DEBITO",
                80_000,
                "Ajuste mayor al disponible",
                "MEMO-003"),
            TestContext.Current.CancellationToken);
        Assert.True(deb.EsFallo);
        Assert.Equal("E-AHO-SALDO-INSUFICIENTE", deb.Error?.Codigo);

        var cred = await servicio.RegistrarNota(
            new RegistrarNotaContableComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                "CREDITO",
                100_000,
                "Crédito que alcanza umbral RESU",
                "MEMO-004"),
            TestContext.Current.CancellationToken);
        Assert.True(cred.EsFallo);
        using var cn = AbrirConexion();
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-149/CA-3")]
    [Trait("Criterio", "SCRUM-149/CA-8")]
    public async Task DobleFirmaExigida_CreaSolicitudPendienteYConfirmaTrasAprobacion()
    {
        var esc = SembrarEscenario(saldoInicialCentavos: 200_000, requiereDobleFirma: true);
        var servicio = CrearServicio();
        var dobleFirma = CrearServicioDobleFirma();

        Guid solId;
        using (SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]))
        {
            var pend = await servicio.RegistrarNota(
                new RegistrarNotaContableComando(
                    Guid.CreateVersion7(),
                    esc.CuentaId,
                    null,
                    "DEBITO",
                    30_000,
                    "Ajuste con doble firma",
                    "MEMO-DF-001"),
                TestContext.Current.CancellationToken);
            Assert.False(pend.EsFallo, pend.EsFallo ? pend.Error?.Mensaje : null);
            Assert.True(pend.Datos!.PendienteDobleFirma);
            solId = pend.Datos.SolicitudAprobacionId!.Value;
        }

        using (SesionActual.Establecer(esc.SupervisorId, "sup.d89", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var aprob = await dobleFirma.Aprobar(Guid.CreateVersion7(), solId, TestContext.Current.CancellationToken);
            Assert.True(aprob.EsExito, aprob.EsFallo ? aprob.Error.Mensaje : null);
        }

        using (SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]))
        {
            var ok = await servicio.RegistrarNota(
                new RegistrarNotaContableComando(
                    Guid.CreateVersion7(),
                    esc.CuentaId,
                    null,
                    "DEBITO",
                    30_000,
                    "Ajuste con doble firma",
                    "MEMO-DF-001",
                    SolicitudAprobacionId: solId),
                TestContext.Current.CancellationToken);
            Assert.False(ok.EsFallo, ok.EsFallo ? ok.Error?.Mensaje : null);
            Assert.False(ok.Datos!.PendienteDobleFirma);
            Assert.Equal(170_000, ok.Datos.SaldoResultanteCentavos);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-149/CA-4")]
    [Trait("Criterio", "SCRUM-149/CA-6")]
    public async Task Flujo5a_PeriodoCerrado_RechazaConCodigoFuncionalSinTextoSqlYNoGrabaNada()
    {
        var esc = SembrarEscenario(saldoInicialCentavos: 200_000, requiereDobleFirma: false);
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]);

        var res = await servicio.RegistrarNota(
            new RegistrarNotaContableComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                "DEBITO",
                20_000,
                "Nota en período cerrado",
                "MEMO-CERRADO"),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.StartsWith("E-", res.Error!.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cnVerif = AbrirConexion();
        Assert.Equal(200_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaId }));
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-149/CA-12")]
    public async Task CambioParametroNormativoVigente_CambiaUmbralResuSinTocarCodigo()
    {
        var esc = SembrarEscenario(saldoInicialCentavos: 180_000, requiereDobleFirma: false);
        using (var cn = AbrirConexion())
        {
            var artId = cn.ExecuteScalar<string>("SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'UMBRAL_RESU' LIMIT 1;");
            var unidad = cn.ExecuteScalar<string>("SELECT unidad FROM reg_parametro_normativo WHERE codigo = 'UMBRAL_RESU' LIMIT 1;");
            cn.Execute("UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = 'UMBRAL_RESU' AND vigente_hasta IS NULL;");
            cn.Execute(
                """
                INSERT INTO reg_parametro_normativo(
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta)
                VALUES(
                    @id, @artId, 'UMBRAL_RESU', 200000, @unidad, '2026-11-26', NULL);
                """,
                new { id = Guid.CreateVersion7().ToString("D"), artId, unidad });
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.ContadorId, "cont.d89", esc.SesionContadorId, ["CONTADOR"]);

        var cred = await servicio.RegistrarNota(
            new RegistrarNotaContableComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                "CREDITO",
                30_000,
                "Crédito que supera nuevo umbral RESU",
                "MEMO-CA12"),
            TestContext.Current.CancellationToken);

        Assert.True(cred.EsFallo);
        using var cnVerif = AbrirConexion();
        Assert.True(cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
    }

    private ServicioRegistrarNotaDeDebitoODeCredito CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 10, 5, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        return new ServicioRegistrarNotaDeDebitoODeCredito(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new SocioRepositorio(),
            new CuentaAhorroRepositorio(),
            new Contabilizar(uow, sesion, traductor, reloj, new AsientoContableRepositorio(), new TransaccionRepositorio()),
            new VerificarLimites(uow, new ParametrosVigentes(consultaSql), new LimitesNormativosRepositorio(), traductor),
            reloj);
    }

    private ServicioAprobarOperacionConDobleFirma CrearServicioDobleFirma()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 10, 5, 0, TimeSpan.Zero));
        return new ServicioAprobarOperacionConDobleFirma(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new SolicitudAprobacionRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj);
    }

    private EscenarioD89 SembrarEscenario(long saldoInicialCentavos, bool requiereDobleFirma, long bloqueoCentavos = 0)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var contadorId = Guid.CreateVersion7();
        var sesionContadorId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesionSupervisorId = Guid.CreateVersion7();
        var rolContador = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;");
        var rolSupervisor = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;");

        for (var i = 0; i < 2; i++)
        {
            var u = i == 0 ? contadorId : supervisorId;
            var s = i == 0 ? sesionContadorId : sesionSupervisorId;
            var rol = i == 0 ? rolContador : rolSupervisor;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@p,'N','C',@id,'Usuario','D89','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@u,@p,@nom,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@s,@u,'2026-11-26T10:00:00.000Z','127.0.0.1','Cont-1','EXITO',@h);
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@rol,'2026-01-01',@sys);
                """,
                new
                {
                    p = Guid.CreateVersion7(),
                    u,
                    s,
                    rol,
                    sys = SesionActual.UsuarioSistemaId,
                    id = $"177000000{i + 1}",
                    nom = $"usr_d89_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        var orgId = Guid.CreateVersion7();
        var sesOrgId = Guid.CreateVersion7();
        var resId = Guid.CreateVersion7();
        var ejId = Guid.CreateVersion7();
        var perId = Guid.CreateVersion7();
        var prodId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var compId = Guid.CreateVersion7();
        var pSoc = Guid.CreateVersion7();
        var sSoc = Guid.CreateVersion7();
        var ctaId = Guid.CreateVersion7();
        var asientoIni = Guid.CreateVersion7();
        var txIni = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES(@rolCont,@permNota,999999999999999),
                  (@rolSup,@permAprob,999999999999999);

            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @reqDf, monto_doble_firma = 0
            WHERE tipo_id IN (@tipoDeb, @tipoCred);

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesOrg,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@sesOrg,'RES-D89-001','OTRA','Aprobación D89',5,0,0,0);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pOf,'N','C','1770000099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',120000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D89-01','2026-01-05','UAFE-D89',40);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,componente,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mDeb,@tipoDeb,'CAPITAL',@ctaAho,@ctaBan,'2026-01-01'),
                  (@mCred,@tipoCred,'CAPITAL',@ctaBan,@ctaAho,'2026-01-01');

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,resolucion_id,vigente_desde)
            VALUES(@prod,'AHORRO','AHO-D89','Ahorro Vista','EN_EVALUACION',0,@res,'2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,resolucion_id,fecha)
            VALUES(@eval,@prod,'Liquidez','BAJO','Control',@res,'2026-01-05');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@eval WHERE producto_id=@prod;
            INSERT INTO aho_componente_ahorro(componente_id,producto_id,codigo,activo,retirable,resolucion_id,saldo_minimo)
            VALUES(@comp,@prod,'CAPITAL',1,1,@res,0);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pSoc,'N','C','1771000001','Marta','Socia','1988-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','COMERCIO',150000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@sSoc,@pSoc,'SOC-D89-01','2024-01-01','ACTIVO',0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cta,@sSoc,'AHO-D89-001','V','DA','2025-01-01',@saldo,@bloq,'ACTIVA');

            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,estado,total_debe,total_haber,elaborado_por,aprobado_por,hash_registro)
            VALUES(@asientoIni,'AS-INI-D89',@per,'2026-11-26','DIARIO','AUTOMATICO','Saldo inicial','BORRADOR',@saldo,@saldo,@sys,NULL,@h);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d1,@asientoIni,@ctaEf,NULL,@saldo,0,'Ini'),(@d2,@asientoIni,@ctaAho,@sSoc,0,@saldo,'Ini');
            UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id=@asientoIni;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txIni,'CMP-INI-D89',NULL,@tipoCap,@sSoc,'2026-11-26','2026-11-26T09:00:00.000Z',@saldo,'V',@sys,@asientoIni,@h);
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,componente_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@mov,@txIni,@cta,@comp,'C',@saldo,@saldo,'2026-11-26',1);
            INSERT INTO aho_saldo_componente(cuenta_ahorro_id,componente_id,saldo) VALUES(@cta,@comp,@saldo);
            """,
            new
            {
                rolCont = rolContador,
                rolSup = rolSupervisor,
                permNota = ServicioRegistrarNotaDeDebitoODeCredito.PermisoRegistrarNota,
                permAprob = ServicioAprobarOperacionConDobleFirma.Permiso,
                reqDf = requiereDobleFirma ? 1 : 0,
                tipoDeb = SemillaContablePrueba.TipoNotaDebito,
                tipoCred = SemillaContablePrueba.TipoNotaCredito,
                tipoCap = SemillaContablePrueba.TipoCapitalizacion,
                org = orgId,
                sesOrg = sesOrgId,
                res = resId,
                pOf = Guid.CreateVersion7(),
                cpOf = Guid.CreateVersion7(),
                ofId = Guid.CreateVersion7(),
                ej = ejId,
                per = perId,
                mDeb = Guid.CreateVersion7(),
                mCred = Guid.CreateVersion7(),
                ctaAho = SemillaContablePrueba.CuentaDepositosAhorro210135,
                ctaBan = SemillaContablePrueba.CuentaBancos110310,
                ctaEf = SemillaContablePrueba.CuentaEfectivo110105,
                prod = prodId,
                eval = evalId,
                comp = compId,
                pSoc,
                sSoc,
                cta = ctaId,
                saldo = saldoInicialCentavos,
                bloq = bloqueoCentavos,
                asientoIni,
                txIni,
                sys = SesionActual.UsuarioSistemaId,
                h = new string('a', 64),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                mov = Guid.CreateVersion7(),
            });

        if (bloqueoCentavos > 0)
        {
            cn.Execute(
                "INSERT INTO aho_bloqueo_ahorro(bloqueo_id,cuenta_ahorro_id,tipo,valor,desde,estado,orden_numero,orden_autoridad,orden_recibida_en) VALUES(@bid,@cta,'JUDICIAL',@val,'2026-11-01','VIGENTE','ORD-D89-01','Juzgado Civil','2026-11-01T10:00:00.000Z');",
                new { bid = Guid.CreateVersion7(), cta = ctaId, val = bloqueoCentavos });
        }

        return new EscenarioD89(contadorId, sesionContadorId, supervisorId, sesionSupervisorId, ctaId);
    }

    private sealed record EscenarioD89(
        Guid ContadorId,
        Guid SesionContadorId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid CuentaId);
}
