using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.CajaOperativa;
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

namespace SICAFIN.Pruebas.D1;

[Trait("Historia", "SCRUM-148")]
public sealed class ServicioTransferirEntreCuentasPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-148/CA-1")]
    [Trait("Criterio", "SCRUM-148/CA-5")]
    [Trait("Criterio", "SCRUM-148/CA-9")]
    [Trait("Criterio", "SCRUM-148/CA-10")]
    [Trait("Criterio", "SCRUM-148/CA-11")]
    public async Task FlujoPrincipal_TransferirSinTurno_DebitaOrigenAcreditaDestinoYEsIdempotente()
    {
        var esc = SembrarEscenario(saldoOrigenCentavos: 200_000, saldoDestinoCentavos: 50_000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]);

        var consulta = await servicio.ConsultarCuenta(
            new ConsultarCuentaTransferenciaConsulta(esc.CuentaOrigenId),
            TestContext.Current.CancellationToken);
        Assert.False(consulta.EsFallo, consulta.EsFallo ? consulta.Error?.Mensaje : null);
        Assert.Equal(200_000, consulta.Datos!.SaldoDisponibleVistaCentavos);

        var cmdId = Guid.CreateVersion7();
        var cmd = new TransferirEntreCuentasComando(
            cmdId,
            esc.CuentaOrigenId,
            null,
            esc.CuentaDestinoId,
            null,
            MontoCentavos: 75_000,
            DocumentoSoporte: "AUT-TITULAR-001");

        var res = await servicio.Transferir(cmd, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.False(res.Datos!.PendienteDobleFirma);
        Assert.Equal(125_000, res.Datos.SaldoOrigenResultanteCentavos);
        Assert.Equal(125_000, res.Datos.SaldoDestinoResultanteCentavos);
        Assert.NotNull(res.Datos.TransaccionId);
        Assert.NotNull(res.Datos.AsientoId);

        var repetido = await servicio.Transferir(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(res.Datos.TransaccionId, repetido.Datos!.TransaccionId);

        using var cn = AbrirConexion();
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-148/CA-2")]
    [Trait("Criterio", "SCRUM-148/CA-7")]
    public async Task MontoSuperaDisponibleConBloqueo_RechazaAntesDePersistir()
    {
        var esc = SembrarEscenario(saldoOrigenCentavos: 100_000, saldoDestinoCentavos: 10_000, bloqueoOrigenCentavos: 60_000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.Transferir(
            new TransferirEntreCuentasComando(
                Guid.CreateVersion7(),
                esc.CuentaOrigenId,
                null,
                esc.CuentaDestinoId,
                null,
                MontoCentavos: 50_000),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-AHO-SALDO-INSUFICIENTE", res.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-148/CA-3")]
    [Trait("Criterio", "SCRUM-148/CA-12")]
    public async Task Flujo4b_AlcanzaUmbralResuEnDestino_RechazaYGeneraAlertaPla()
    {
        var esc = SembrarEscenario(saldoOrigenCentavos: 2_000_000, saldoDestinoCentavos: 950_000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.Transferir(
            new TransferirEntreCuentasComando(
                Guid.CreateVersion7(),
                esc.CuentaOrigenId,
                null,
                esc.CuentaDestinoId,
                null,
                MontoCentavos: 100_000),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        using var cn = AbrirConexion();
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-148/CA-8")]
    public async Task DobleFirmaConfigurada_CreaSolicitudPendienteYPermiteEjecutarTrasAprobacion()
    {
        var esc = SembrarEscenario(saldoOrigenCentavos: 200_000, saldoDestinoCentavos: 50_000, requiereDobleFirma: true);
        var servicio = CrearServicio();
        var servicioDobleFirma = CrearServicioDobleFirma();

        Guid solicitudId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]))
        {
            var pend = await servicio.Transferir(
                new TransferirEntreCuentasComando(
                    Guid.CreateVersion7(),
                    esc.CuentaOrigenId,
                    null,
                    esc.CuentaDestinoId,
                    null,
                    MontoCentavos: 50_000),
                TestContext.Current.CancellationToken);
            Assert.False(pend.EsFallo, pend.EsFallo ? pend.Error?.Mensaje : null);
            Assert.True(pend.Datos!.PendienteDobleFirma);
            Assert.NotNull(pend.Datos.SolicitudAprobacionId);
            solicitudId = pend.Datos.SolicitudAprobacionId.Value;
        }

        using (SesionActual.Establecer(esc.SupervisorId, "sup.d19", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var aprob = await servicioDobleFirma.Aprobar(Guid.CreateVersion7(), solicitudId, TestContext.Current.CancellationToken);
            Assert.True(aprob.EsExito, aprob.EsFallo ? aprob.Error.Mensaje : null);
        }

        using (SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]))
        {
            var final = await servicio.Transferir(
                new TransferirEntreCuentasComando(
                    Guid.CreateVersion7(),
                    esc.CuentaOrigenId,
                    null,
                    esc.CuentaDestinoId,
                    null,
                    MontoCentavos: 50_000,
                    SolicitudAprobacionId: solicitudId),
                TestContext.Current.CancellationToken);
            Assert.False(final.EsFallo, final.EsFallo ? final.Error?.Mensaje : null);
            Assert.False(final.Datos!.PendienteDobleFirma);
            Assert.Equal(150_000, final.Datos.SaldoOrigenResultanteCentavos);
            Assert.Equal(100_000, final.Datos.SaldoDestinoResultanteCentavos);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-148/CA-4")]
    [Trait("Criterio", "SCRUM-148/CA-6")]
    public async Task Flujo7a_PeriodoContableCerrado_RechazaConCodigoFuncionalSinTextoSqlYNoGrabaNada()
    {
        var esc = SembrarEscenario(saldoOrigenCentavos: 200_000, saldoDestinoCentavos: 50_000);
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d19", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.Transferir(
            new TransferirEntreCuentasComando(
                Guid.CreateVersion7(),
                esc.CuentaOrigenId,
                null,
                esc.CuentaDestinoId,
                null,
                MontoCentavos: 25_000),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.StartsWith("E-", res.Error!.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cnVerif = AbrirConexion();
        Assert.Equal(200_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaOrigenId }));
        Assert.Equal(50_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaDestinoId }));
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    private ServicioTransferirEntreCuentas CrearServicio()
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
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());
        var verificarLimites = new VerificarLimites(
            uow,
            new ParametrosVigentes(consultaSql),
            new LimitesNormativosRepositorio(),
            traductor);

        return new ServicioTransferirEntreCuentas(
            new EjecutorComandoIdempotente(uow, traductor),
            uow,
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new SocioRepositorio(),
            new CuentaAhorroRepositorio(),
            contabilizar,
            verificarLimites,
            traductor,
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
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        return new ServicioAprobarOperacionConDobleFirma(
            uow,
            new SolicitudAprobacionRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj);
    }

    private EscenarioD19 SembrarEscenario(
        long saldoOrigenCentavos,
        long saldoDestinoCentavos,
        long bloqueoOrigenCentavos = 0,
        bool requiereDobleFirma = false)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesionSupervisorId = Guid.CreateVersion7();
        var oficialPlaId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var rolCajero = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO' LIMIT 1;");
        var rolSupervisor = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;");

        for (var i = 0; i < 2; i++)
        {
            var u = i == 0 ? cajeroId : supervisorId;
            var s = i == 0 ? sesionCajeroId : sesionSupervisorId;
            var rol = i == 0 ? rolCajero : rolSupervisor;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@p,'N','C',@id,'Usuario','D19','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@u,@p,@nom,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@s,@u,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-1','EXITO',@h);
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@rol,'2026-01-01',@sys);
                """,
                new
                {
                    p = Guid.CreateVersion7(),
                    u,
                    s,
                    rol,
                    sys = SesionActual.UsuarioSistemaId,
                    id = $"176000000{i + 1}",
                    nom = $"usr_d19_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var prodAhoId = Guid.CreateVersion7();
        var evalAhoId = Guid.CreateVersion7();
        var compId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var pOrig = Guid.CreateVersion7();
        var sOrig = Guid.CreateVersion7();
        var ctaOrig = Guid.CreateVersion7();
        var pDest = Guid.CreateVersion7();
        var sDest = Guid.CreateVersion7();
        var ctaDest = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES(@rolCaj,@permTransf,999999999999999),
                  (@rolSup,@permAprob,999999999999999);

            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @reqDf, monto_doble_firma = @montoDf
            WHERE tipo_id = @tipoTransf;

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesOrg,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@sesOrg,'RES-D19-001','OTRA','Aprobación D19',5,0,0,0);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pOf,'N','C','1760000099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',120000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D19-01','2026-01-05','UAFE-D19',40);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,componente,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mat,@tipoTransf,'CAPITAL',@ctaAho,@ctaBan,'2026-01-01');

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,resolucion_id,vigente_desde)
            VALUES(@prod,'AHORRO','AHO-D19','Ahorro Vista','EN_EVALUACION',0,@res,'2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,resolucion_id,fecha)
            VALUES(@eval,@prod,'Liquidez','BAJO','Control',@res,'2026-01-05');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@eval WHERE producto_id=@prod;
            INSERT INTO aho_componente_ahorro(componente_id,producto_id,codigo,activo,retirable,resolucion_id,saldo_minimo)
            VALUES(@comp,@prod,'CAPITAL',1,1,@res,0);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pOrig,'N','C','1761000001','Carlos','Origen','1988-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','COMERCIO',150000,0,'2026-01-01T00:00:00.000Z'),
                  (@pDest,'N','C','1761000002','Elena','Destino','1989-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','COMERCIO',150000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@sOrig,@pOrig,'SOC-D19-01','2024-01-01','ACTIVO',0),
                  (@sDest,@pDest,'SOC-D19-02','2024-01-01','ACTIVO',0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@ctaOrig,@sOrig,'AHO-D19-001','V','DA','2025-01-01',@saldoOrig,@bloqOrig,'ACTIVA'),
                  (@ctaDest,@sDest,'AHO-D19-002','V','DA','2025-01-01',@saldoDest,0,'ACTIVA');
            """,
            new
            {
                rolCaj = rolCajero,
                rolSup = rolSupervisor,
                permTransf = ServicioTransferirEntreCuentas.PermisoTransferirEntreCuentas,
                permAprob = ServicioAprobarOperacionConDobleFirma.Permiso,
                reqDf = requiereDobleFirma ? 1 : 0,
                montoDf = requiereDobleFirma ? 10_000L : 0L,
                tipoTransf = SemillaContablePrueba.TipoTransferenciaAhorro,
                org = organoId,
                sesOrg = sesionOrgId,
                res = resolucionId,
                pOf = personaOficialId,
                cpOf = Guid.CreateVersion7(),
                ofId = oficialPlaId,
                ej = ejercicioId,
                per = periodoId,
                mat = Guid.CreateVersion7(),
                ctaAho = SemillaContablePrueba.CuentaDepositosAhorro210135,
                ctaBan = SemillaContablePrueba.CuentaBancos110310,
                prod = prodAhoId,
                eval = evalAhoId,
                comp = compId,
                pOrig,
                pDest,
                sOrig,
                sDest,
                ctaOrig,
                ctaDest,
                saldoOrig = saldoOrigenCentavos,
                saldoDest = saldoDestinoCentavos,
                bloqOrig = bloqueoOrigenCentavos,
            });

        SembrarSaldoComponente(cn, periodoId, sOrig, ctaOrig, compId, saldoOrigenCentavos, "ORIG");
        SembrarSaldoComponente(cn, periodoId, sDest, ctaDest, compId, saldoDestinoCentavos, "DEST");

        if (bloqueoOrigenCentavos > 0)
        {
            cn.Execute(
                """
                INSERT INTO aho_bloqueo_ahorro(bloqueo_id,cuenta_ahorro_id,tipo,valor,desde,estado,orden_numero,orden_autoridad,orden_recibida_en)
                VALUES(@bid,@cta,'JUDICIAL',@val,'2026-11-01','VIGENTE','ORD-D19-01','Juzgado Civil','2026-11-01T10:00:00.000Z');
                """,
                new { bid = Guid.CreateVersion7(), cta = ctaOrig, val = bloqueoOrigenCentavos });
        }

        return new EscenarioD19(cajeroId, sesionCajeroId, supervisorId, sesionSupervisorId, ctaOrig, ctaDest);
    }

    private static void SembrarSaldoComponente(
        Microsoft.Data.Sqlite.SqliteConnection cn,
        Guid periodoId,
        Guid socioId,
        Guid cuentaId,
        Guid componenteId,
        long saldo,
        string sufijo)
    {
        if (saldo <= 0)
        {
            return;
        }

        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,estado,total_debe,total_haber,elaborado_por,aprobado_por,hash_registro)
            VALUES(@asiento,@num,@per,'2026-11-26','DIARIO','AUTOMATICO','Saldo inicial','BORRADOR',@val,@val,@sys,NULL,@h);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d1,@asiento,@c1,NULL,@val,0,'Inicial'),(@d2,@asiento,@c2,@soc,0,@val,'Inicial');
            UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id=@asiento;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@tx,@comp,NULL,@tipo,@soc,'2026-11-26','2026-11-26T09:00:00.000Z',@val,'V',@sys,@asiento,@h);
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,componente_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@mov,@tx,@cta,@compId,'C',@val,@val,'2026-11-26',1);
            INSERT INTO aho_saldo_componente(cuenta_ahorro_id,componente_id,saldo) VALUES(@cta,@compId,@val);
            """,
            new
            {
                asiento = asientoId,
                num = $"AS-INI-{sufijo}",
                per = periodoId,
                val = saldo,
                sys = SesionActual.UsuarioSistemaId,
                h = new string('a', 64),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = SemillaContablePrueba.CuentaEfectivo110105,
                c2 = SemillaContablePrueba.CuentaDepositosAhorro210135,
                soc = socioId,
                tx = txId,
                comp = $"CMP-INI-{sufijo}",
                tipo = SemillaContablePrueba.TipoCapitalizacion,
                mov = Guid.CreateVersion7(),
                cta = cuentaId,
                compId = componenteId,
            });
    }

    private sealed record EscenarioD19(
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid CuentaOrigenId,
        Guid CuentaDestinoId);
}
