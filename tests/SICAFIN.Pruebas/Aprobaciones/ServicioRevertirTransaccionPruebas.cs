using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Supervision;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Aprobaciones;

[Trait("Historia", "SCRUM-51")]
public sealed class ServicioRevertirTransaccionPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-1")]
    [Trait("Criterio", "SCRUM-51/CA-8")]
    [Trait("Criterio", "SCRUM-51/CA-9")]
    [Trait("Criterio", "SCRUM-51/CA-10")]
    public async Task FlujoPrincipal_RevertirDepositoEnEfectivo_RegistraEspejoCompensaMarcaOriginalYEsIdempotente()
    {
        var esc = SembrarEscenario(turnoAbierto: true);
        var txDep = SembrarDepositoAhorro(esc, 10000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d22", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var cmd = new RevertirTransaccionComando(
            Guid.CreateVersion7(),
            txDep,
            "Error de digitación en monto de depósito.",
            TurnoId: esc.TurnoId);

        var res = await servicio.Revertir(cmd, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        var datos = res.Datos!;
        Assert.Equal(txDep, datos.TransaccionOriginalId);
        Assert.Equal("DEP_AHO", datos.CodigoTipo);
        Assert.Equal(10000L, datos.ValorCentavos);
        Assert.Equal("AHORRO", datos.TipoCompensacion);
        Assert.Equal(1, datos.MovimientosAhorroCompensados);
        Assert.Equal(esc.TurnoId, datos.TurnoId);

        // comando repetido devuelve el mismo resultado y no duplica nada.
        var repetido = await servicio.Revertir(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(datos.TransaccionReversoId, repetido.Datos!.TransaccionReversoId);
        Assert.Equal(datos.AsientoReversoId, repetido.Datos.AsientoReversoId);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal("R", cn.ExecuteScalar<string>("SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;", new { id = txDep }));
        Assert.Equal("V", cn.ExecuteScalar<string>("SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;", new { id = datos.TransaccionReversoId }));
        Assert.Equal("REVERSO", cn.ExecuteScalar<string>("SELECT tipo FROM con_asiento_contable WHERE asiento_id = @id;", new { id = datos.AsientoReversoId }));
        Assert.Equal("APROBADO", cn.ExecuteScalar<string>("SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;", new { id = datos.AsientoReversoId }));
        Assert.Equal(5000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAId }));
        Assert.Equal(40000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion WHERE reversa_de_id = @id;", new { id = txDep }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-2")]
    public async Task Flujo2a_TransaccionYaRevertida_RechazaOperacion()
    {
        var esc = SembrarEscenario(turnoAbierto: true);
        var txDep = SembrarDepositoAhorro(esc, 10000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d22", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var primero = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txDep, "Primer reverso", esc.TurnoId),
            TestContext.Current.CancellationToken);
        Assert.False(primero.EsFallo, primero.EsFallo ? primero.Error?.Mensaje : null);

        var segundo = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txDep, "Intento duplicado", esc.TurnoId),
            TestContext.Current.CancellationToken);
        Assert.True(segundo.EsFallo);
        Assert.Equal(CodigosError.Tes006, segundo.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-3")]
    public async Task Flujo2b_TransaccionDesembolso_RechazaIndicandoAnulacion()
    {
        var esc = SembrarEscenario(turnoAbierto: true);
        var txDesemb = SembrarTransaccionSimple(esc, "DESEMB", 50000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d22", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var res = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txDesemb, "Intento revertir desembolso"),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CompensarReverso.CodigoDesembolsoRequiereAnulacion, res.Error?.Codigo);
        Assert.Contains("anulación", res.Error?.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-6")]
    public async Task ReglaR01_EfectivoExigeTurnoAbierto_SinEfectivoNoExigeTurno()
    {
        var esc = SembrarEscenario(turnoAbierto: false);
        var txDep = SembrarDepositoAhorro(esc, 10000);
        var txTransf = SembrarTransferenciaAhorro(esc, 3000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d22", esc.SesionSupervisorId, ["SUPERVISOR"]);

        // Con efectivo y sin turno abierto -> rechaza E-TES-001.
        var resEfectivo = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txDep, "Reverso depósito sin turno"),
            TestContext.Current.CancellationToken);
        Assert.True(resEfectivo.EsFallo);
        Assert.Equal(CodigosError.Tes001, resEfectivo.Error?.Codigo);

        // Sin efectivo (TRANSF_AHO) y sin turno abierto -> procede.
        var resSinEfectivo = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txTransf, "Reverso transferencia sin turno"),
            TestContext.Current.CancellationToken);
        Assert.False(resSinEfectivo.EsFallo, resSinEfectivo.EsFallo ? resSinEfectivo.Error?.Mensaje : null);
        Assert.Null(resSinEfectivo.Datos!.TurnoId);
        Assert.Equal(2, resSinEfectivo.Datos.MovimientosAhorroCompensados);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-7")]
    public async Task ReglaR03_OperacionConDobleFirma_ExigeSolicitudAprobadaYLaConsume()
    {
        var esc = SembrarEscenario(turnoAbierto: true);
        var txRet = SembrarRetiroAhorro(esc, 4000);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d22", esc.SesionSupervisorId, ["SUPERVISOR"]);

        // RET_AHO exige doble firma: sin solicitud aprobada -> rechaza E-TES-013.
        var sinFirma = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txRet, "Reverso retiro sin doble firma", esc.TurnoId),
            TestContext.Current.CancellationToken);
        Assert.True(sinFirma.EsFallo);
        Assert.Equal(CodigosError.Tes013, sinFirma.Error?.Codigo);

        // Con solicitud aprobada por otro supervisor -> procede y consume la solicitud.
        var solicitudId = SembrarSolicitudAprobada(esc.SupervisorId, esc.SesionSupervisorId, esc.AprobadorId, esc.SesionAprobadorId, txRet);
        var conFirma = await servicio.Revertir(
            new RevertirTransaccionComando(Guid.CreateVersion7(), txRet, "Reverso retiro con doble firma", esc.TurnoId, solicitudId),
            TestContext.Current.CancellationToken);
        Assert.False(conFirma.EsFallo, conFirma.EsFallo ? conFirma.Error?.Mensaje : null);
        Assert.Equal(esc.AprobadorId, conFirma.Datos!.AprobadoPor);
        Assert.Equal(solicitudId, conFirma.Datos.SolicitudAprobacionId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-51/CA-4")]
    [Trait("Criterio", "SCRUM-51/CA-5")]
    public void DisparadoresBase_ReversoNoEspejoYEstadoTransaccion_LleganComoErrorFuncional()
    {
        var esc = SembrarEscenario(turnoAbierto: true);
        var txDep = SembrarDepositoAhorro(esc, 10000);
        var traductor = new TraductorErrores();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        // 1) trg_tes_transaccion__revertida (E-TES-004): marcar R sin reverso previo.
        var exRev = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE tes_transaccion SET estado = 'R' WHERE transaccion_id = @id;",
            new { id = txDep }));
        var errRev = traductor.Traducir(exRev);
        Assert.Equal(CodigosError.Tes004, errRev.Codigo);
        Assert.Equal(TipoError.Funcional, errRev.Tipo);
        Assert.DoesNotContain("SQL", errRev.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2) trg_con_asiento_contable__reverso_espejo (E-CON-004): asiento reverso sin invertir líneas.
        var asientoOrigId = cn.ExecuteScalar<Guid>("SELECT asiento_id FROM tes_transaccion WHERE transaccion_id = @id;", new { id = txDep });
        var asientoMaloId = Guid.CreateVersion7();
        var hashMalo = Convert.ToHexStringLower(SHA256.HashData(asientoMaloId.ToByteArray()));
        var sys = SesionActual.UsuarioSistemaId;

        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,revierte_asiento_id,motivo_reverso,elaborado_por,hash_registro)
            VALUES(@id,'ASI-MALO-01',@per,'2026-11-26','REVERSO','AUTOMATICO','Espejo malo',10000,10000,'BORRADOR',@orig,'Prueba',@sys,@hash);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d1,@id,@c1,@soc,10000,0);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d2,@id,@c2,@soc,0,10000);
            """,
            new
            {
                id = asientoMaloId,
                per = esc.PeriodoId,
                orig = asientoOrigId,
                sys,
                hash = hashMalo,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = esc.CuentaDebeId,
                c2 = esc.CuentaHaberId,
                soc = esc.SocioAId,
            });

        var exEsp = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @id;",
            new { sys, id = asientoMaloId }));
        var errEsp = traductor.Traducir(exEsp);
        Assert.Equal(CodigosError.Con004, errEsp.Codigo);
        Assert.Equal(TipoError.Funcional, errEsp.Tipo);
        Assert.DoesNotContain("SQL", errEsp.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private ServicioRevertirTransaccion CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var revRepo = new ReversoOperacionRepositorio();
        return new ServicioRevertirTransaccion(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new TurnoCajaRepositorio(),
            new AsientoContableRepositorio(),
            new TransaccionRepositorio(),
            revRepo,
            new CompensarReverso(revRepo, traductor),
            reloj);
    }

    private EscenarioD22 SembrarEscenario(bool turnoAbierto)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var supervisorId = Guid.CreateVersion7();
        var sesionSupervisorId = Guid.CreateVersion7();
        var aprobadorId = Guid.CreateVersion7();
        var sesionAprobadorId = Guid.CreateVersion7();
        var rolSupervisor = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;");

        for (var i = 0; i < 2; i++)
        {
            var u = i == 0 ? supervisorId : aprobadorId;
            var s = i == 0 ? sesionSupervisorId : sesionAprobadorId;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@p,'N','C',@id,'Supervisor','D22','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@u,@p,@nom,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@s,@u,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-D22','EXITO',@h);
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@rol,'2026-01-01',@sys);
                """,
                new
                {
                    p = Guid.CreateVersion7(),
                    u,
                    s,
                    rol = rolSupervisor,
                    sys = SesionActual.UsuarioSistemaId,
                    id = $"175200000{i + 1}",
                    nom = $"sup_d22_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite) VALUES(@rol,@permiso,999999999999999);",
            new { rol = rolSupervisor, permiso = ServicioRevertirTransaccion.PermisoRevertirTransaccion });

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id,anio,estado)
            SELECT @ej,2026,'ABIERTO' WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado)
            SELECT @per,(SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1),11,'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id WHERE e.anio = 2026 AND p.mes = 11);
            """,
            new { ej = Guid.CreateVersion7(), per = Guid.CreateVersion7() });

        var periodoId = cn.ExecuteScalar<Guid>(
            "SELECT p.periodo_contable_id FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id WHERE e.anio = 2026 AND p.mes = 11 LIMIT 1;");
        var cuentas = cn.Query<Guid>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE movimiento = 1 LIMIT 2;").ToArray();

        var instId = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var socioA = Guid.CreateVersion7();
        var socioB = Guid.CreateVersion7();
        var cuentaA = Guid.CreateVersion7();
        var cuentaB = Guid.CreateVersion7();
        var prodAho = Guid.CreateVersion7();
        var compId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-D22','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-D22','PRV-D22','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-D22','CAN-D22','Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            VALUES(@inst,'1790022222001','Caja D22','AHORRO','SEPS-D22','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','d22@prueba.ec');
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@of,@inst,'PAR-D22','OF-D22','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@caja,@of,'VENTANILLA',500000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turno,@caja,@cajero,'2026-11-26',50000,50000,@estadoTurno);
            """,
            new
            {
                inst = instId,
                of = ofId,
                caja = cajaId,
                turno = turnoId,
                cajero = supervisorId,
                estadoTurno = turnoAbierto ? "ABIERTO" : "CERRADO",
            });

        for (var i = 0; i < 2; i++)
        {
            var pId = Guid.CreateVersion7();
            var sId = i == 0 ? socioA : socioB;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@pId,'N','C',@ident,'Socio','D22','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
                VALUES(@sId,@pId,@num,'2025-01-01','ACTIVO',0);
                """,
                new { pId, sId, ident = $"175300000{i + 1}", num = $"SOC-D22-{i + 1}" });
        }

        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@prodAho,'AHORRO','AHO-D22','Ahorro D22','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prodAho,@prodAho,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prodAho WHERE producto_id=@prodAho;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@compId,@prodAho,'VISTA',1,1,0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cuentaA,@socioA,'CTA-D22-001','V','DA','2026-01-01',5000,0,'ACTIVA');
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cuentaB,@socioB,'CTA-D22-002','V','DA','2026-01-01',5000,0,'ACTIVA');
            """,
            new { prodAho, compId, cuentaA, socioA, cuentaB, socioB });

        var esc = new EscenarioD22(supervisorId, sesionSupervisorId, aprobadorId, sesionAprobadorId, turnoId, periodoId, cuentas[0], cuentas[1], socioA, socioB, cuentaA, cuentaB, compId);
        var txIniA = SembrarTransaccionSimple(esc, "DEP_AHO", 5000);
        InsertarMovimientoAhorro(cuentaA, compId, txIniA, "C", 5000, 5000, 1, actualizarCuenta: false);
        var txIniB = SembrarTransaccionSimple(esc, "DEP_AHO", 5000);
        InsertarMovimientoAhorro(cuentaB, compId, txIniB, "C", 5000, 5000, 1, actualizarCuenta: false);
        return esc;
    }

    private Guid SembrarDepositoAhorro(EscenarioD22 esc, long valor)
    {
        var txId = SembrarTransaccionSimple(esc, "DEP_AHO", valor);
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var sec = cn.ExecuteScalar<long>("SELECT COALESCE(MAX(secuencia_movimiento),0)+1 FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        var saldoAnt = cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txId, "C", valor, saldoAnt + valor, sec);
        return txId;
    }

    private Guid SembrarRetiroAhorro(EscenarioD22 esc, long valor)
    {
        var txId = SembrarTransaccionSimple(esc, "RET_AHO", valor);
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var sec = cn.ExecuteScalar<long>("SELECT COALESCE(MAX(secuencia_movimiento),0)+1 FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        var saldoAnt = cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txId, "D", valor, saldoAnt - valor, sec);
        return txId;
    }

    private Guid SembrarTransferenciaAhorro(EscenarioD22 esc, long valor)
    {
        var txId = SembrarTransaccionSimple(esc, "TRANSF_AHO", valor);
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var secA = cn.ExecuteScalar<long>("SELECT COALESCE(MAX(secuencia_movimiento),0)+1 FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        var saldoA = cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaAId });
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txId, "D", valor, saldoA - valor, secA);
        var secB = cn.ExecuteScalar<long>("SELECT COALESCE(MAX(secuencia_movimiento),0)+1 FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaBId });
        var saldoB = cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id=@c;", new { c = esc.CuentaBId });
        InsertarMovimientoAhorro(esc.CuentaBId, esc.VersionProductoId, txId, "C", valor, saldoB + valor, secB);
        return txId;
    }

    private Guid SembrarTransaccionSimple(EscenarioD22 esc, string codigoTipo, long valor)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var tipoId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = @codigoTipo LIMIT 1;", new { codigoTipo });
        var afectaEfectivo = cn.ExecuteScalar<long>("SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = @tipoId;", new { tipoId }) != 0;
        var turnoId = afectaEfectivo ? esc.TurnoId : (Guid?)null;
        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var sys = SesionActual.UsuarioSistemaId;
        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asientoId,@num,@per,'2026-11-26','DIARIO','AUTOMATICO','Asiento D22',@valor,@valor,'BORRADOR',@sys,@hA);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d1,@asientoId,@c1,@soc,@valor,0);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d2,@asientoId,@c2,@soc,0,@valor);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoId;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txId,@comp,@turnoId,@tipoId,@soc,'2026-11-26','2026-11-26T11:00:00.000Z',@valor,'V',@sys,@asientoId,@hT);
            """,
            new
            {
                asientoId,
                num = $"ASI-D22-{asientoId:N}",
                per = esc.PeriodoId,
                valor,
                sys,
                hA = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = esc.CuentaDebeId,
                c2 = esc.CuentaHaberId,
                soc = esc.SocioAId,
                txId,
                comp = $"CMP-D22-{txId:N}",
                turnoId,
                tipoId,
                hT = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
            });
        return txId;
    }

    private void InsertarMovimientoAhorro(
        Guid cuentaId,
        Guid versionProductoId,
        Guid txId,
        string naturaleza,
        long valor,
        long saldoResultante,
        long secuencia,
        bool actualizarCuenta = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        cn.Execute(
            """
            INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuentaId, @versionProductoId) ON CONFLICT(cuenta_ahorro_id) DO NOTHING;
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movId,@txId,@cuentaId,@versionProductoId,@naturaleza,@valor,@saldoResultante,'2026-11-26',@secuencia);
            """,
            new { movId = Guid.CreateVersion7(), txId, cuentaId, versionProductoId, naturaleza, valor, saldoResultante, secuencia });

        if (actualizarCuenta)
        {
            var delta = naturaleza == "C" ? valor : -valor;
            cn.Execute(
                "UPDATE aho_cuenta_ahorro SET saldo_contable = saldo_contable + @delta WHERE cuenta_ahorro_id = @cuentaId;",
                new { delta, cuentaId });
        }
    }

    private Guid SembrarSolicitudAprobada(
        Guid solicitanteId,
        Guid sesionSolicitanteId,
        Guid aprobadorId,
        Guid sesionAprobadorId,
        Guid registroId)
    {
        var solicitudId = Guid.CreateVersion7();

        SesionDePrueba = sesionSolicitanteId;
        using (var cn1 = AbrirConexion())
        {
            cn1.Execute(
                """
                INSERT INTO aud_solicitud_aprobacion(solicitud_aprobacion_id,operacion,tabla,registro_id,solicitante_id,estado,fecha_solicitud)
                VALUES(@solicitudId,'D2.RevertirTransaccion','tes_transaccion',@regId,@solicitanteId,'PENDIENTE','2026-11-26T12:00:00.000Z');
                """,
                new { solicitudId, regId = registroId.ToString("D"), solicitanteId });
        }

        SesionDePrueba = sesionAprobadorId;
        using (var cn2 = AbrirConexion())
        {
            cn2.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA', aprobador_id = @aprobadorId, fecha_resolucion = '2026-11-26T12:05:00.000Z'
                WHERE solicitud_aprobacion_id = @solicitudId;
                """,
                new { solicitudId, aprobadorId });
        }

        return solicitudId;
    }

    private sealed record EscenarioD22(
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid AprobadorId,
        Guid SesionAprobadorId,
        Guid TurnoId,
        Guid PeriodoId,
        Guid CuentaDebeId,
        Guid CuentaHaberId,
        Guid SocioAId,
        Guid SocioBId,
        Guid CuentaAId,
        Guid CuentaBId,
        Guid VersionProductoId);
}
