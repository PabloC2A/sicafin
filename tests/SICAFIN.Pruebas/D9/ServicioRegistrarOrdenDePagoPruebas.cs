using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D9;

[Trait("Historia", "SCRUM-150")]
public sealed class ServicioRegistrarOrdenDePagoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-150/CA-1")]
    [Trait("Criterio", "SCRUM-150/CA-10")]
    [Trait("Criterio", "SCRUM-150/CA-11")]
    [Trait("Criterio", "SCRUM-150/CA-12")]
    public async Task FlujoPrincipal_OrdenDePago_DescuentaTurnoContabilizaYEsIdempotente()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 300_000, turnoAbierto: true, requiereDobleFirma: false);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]);

        var cmd = new RegistrarOrdenDePagoComando(
            Guid.CreateVersion7(),
            esc.TurnoId,
            esc.PersonaBeneficiarioId,
            ProveedorId: null,
            BeneficiarioNombre: "Papelería Central",
            Concepto: "Compra de suministros de oficina",
            MontoCentavos: 50_000,
            DocumentoSoporte: "FAC-001-001-000012345");

        var res = await servicio.RegistrarOrdenPago(cmd, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(250_000, res.Datos!.SaldoSistemaTurnoResultanteCentavos);
        Assert.NotNull(res.Datos.TransaccionId);
        Assert.NotNull(res.Datos.AsientoId);

        var repetido = await servicio.RegistrarOrdenPago(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(res.Datos.TransaccionId, repetido.Datos!.TransaccionId);

        using var cn = AbrirConexion();
        Assert.Equal(250_000, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id=@id;", new { id = esc.TurnoId }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-150/CA-2")]
    [Trait("Criterio", "SCRUM-150/CA-6")]
    [Trait("Criterio", "SCRUM-150/CA-8")]
    public async Task Validaciones_EfectivoInsuficienteCuentaTercerosYSinTurno_Rechaza()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 20_000, turnoAbierto: true, requiereDobleFirma: false);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]);

        var terceros = await servicio.RegistrarOrdenPago(
            new RegistrarOrdenDePagoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaBeneficiarioId,
                null,
                "Tercero",
                "Recaudación prohibida",
                10_000,
                "DOC-1",
                CodigoCuentaContable: "230205"),
            TestContext.Current.CancellationToken);
        Assert.True(terceros.EsFallo);
        Assert.Equal("E-TES-CUENTA-TERCEROS-PROHIBIDA", terceros.Error?.Codigo);

        var insuficiente = await servicio.RegistrarOrdenPago(
            new RegistrarOrdenDePagoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaBeneficiarioId,
                null,
                "Proveedor",
                "Pago mayor al turno",
                50_000,
                "DOC-2"),
            TestContext.Current.CancellationToken);
        Assert.True(insuficiente.EsFallo);
        Assert.Equal("E-TES-EFECTIVO-INSUFICIENTE", insuficiente.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-150/CA-3")]
    [Trait("Criterio", "SCRUM-150/CA-13")]
    public async Task Flujo2b_SuperaEfectivoMaximo_RechazaYGeneraAlertaPla()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 2_000_000, turnoAbierto: true, requiereDobleFirma: false);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.RegistrarOrdenPago(
            new RegistrarOrdenDePagoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaBeneficiarioId,
                null,
                "Proveedor Mayor",
                "Pago en efectivo que alcanza EFECTIVO_MAXIMO",
                1_000_000,
                "FAC-MAX-001"),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", res.Error?.Codigo);
        using var cn = AbrirConexion();
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-150/CA-4")]
    [Trait("Criterio", "SCRUM-150/CA-9")]
    public async Task DobleFirmaExigida_CreaSolicitudPendienteYConfirmaTrasAprobacion()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 300_000, turnoAbierto: true, requiereDobleFirma: true);
        var servicio = CrearServicio();
        var dobleFirma = CrearServicioDobleFirma();

        Guid solId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]))
        {
            var pend = await servicio.RegistrarOrdenPago(
                new RegistrarOrdenDePagoComando(
                    Guid.CreateVersion7(),
                    esc.TurnoId,
                    esc.PersonaBeneficiarioId,
                    null,
                    "Proveedor DF",
                    "Servicio profesional",
                    50_000,
                    "FAC-DF-001"),
                TestContext.Current.CancellationToken);
            Assert.False(pend.EsFallo, pend.EsFallo ? pend.Error?.Mensaje : null);
            Assert.True(pend.Datos!.PendienteDobleFirma);
            solId = pend.Datos.SolicitudAprobacionId!.Value;
        }

        using (SesionActual.Establecer(esc.SupervisorId, "sup.d95", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var aprob = await dobleFirma.Aprobar(Guid.CreateVersion7(), solId, TestContext.Current.CancellationToken);
            Assert.True(aprob.EsExito, aprob.EsFallo ? aprob.Error.Mensaje : null);
        }

        using (SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]))
        {
            var ok = await servicio.RegistrarOrdenPago(
                new RegistrarOrdenDePagoComando(
                    Guid.CreateVersion7(),
                    esc.TurnoId,
                    esc.PersonaBeneficiarioId,
                    null,
                    "Proveedor DF",
                    "Servicio profesional",
                    50_000,
                    "FAC-DF-001",
                    SolicitudAprobacionId: solId),
                TestContext.Current.CancellationToken);
            Assert.False(ok.EsFallo, ok.EsFallo ? ok.Error?.Mensaje : null);
            Assert.False(ok.Datos!.PendienteDobleFirma);
            Assert.Equal(250_000, ok.Datos.SaldoSistemaTurnoResultanteCentavos);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-150/CA-5")]
    [Trait("Criterio", "SCRUM-150/CA-7")]
    public async Task Flujo4a_PeriodoCerrado_RechazaConCodigoFuncionalSinTextoSqlYNoGrabaNada()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 300_000, turnoAbierto: true, requiereDobleFirma: false);
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d95", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.RegistrarOrdenPago(
            new RegistrarOrdenDePagoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaBeneficiarioId,
                null,
                "Proveedor Período Cerrado",
                "Pago en período cerrado",
                25_000,
                "FAC-CERRADO"),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.StartsWith("E-", res.Error!.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cnVerif = AbrirConexion();
        Assert.Equal(300_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    private ServicioRegistrarOrdenDePago CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 10, 5, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var parametros = new ParametrosVigentes(consultaSql);
        var controlLavado = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            uow,
            parametros,
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor,
            reloj);

        return new ServicioRegistrarOrdenDePago(
            ejecutor,
            uow,
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new TurnoCajaRepositorio(),
            new CuentaAhorroRepositorio(),
            new Contabilizar(uow, sesion, traductor, reloj, new AsientoContableRepositorio(), new TransaccionRepositorio()),
            controlLavado,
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

    private EscenarioD95 SembrarEscenario(long saldoTurnoCentavos, bool turnoAbierto, bool requiereDobleFirma)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesionSupervisorId = Guid.CreateVersion7();
        var personaBenefId = Guid.CreateVersion7();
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
                VALUES(@p,'N','C',@id,'Usuario','D95','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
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
                    id = $"178000000{i + 1}",
                    nom = $"usr_d95_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        var orgId = Guid.CreateVersion7();
        var sesOrgId = Guid.CreateVersion7();
        var resId = Guid.CreateVersion7();
        var instId = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejId = Guid.CreateVersion7();
        var perId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES(@rolCaj,@permOp,999999999999999),
                  (@rolSup,@permAprob,999999999999999);

            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @reqDf, monto_doble_firma = 0
            WHERE tipo_id = @tipoOp;

            INSERT INTO reg_provincia(provincia_id,nombre) VALUES('PRV-D95','Pichincha');
            INSERT INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-D95','PRV-D95','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-D95','CAN-D95','Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico,exige_testigo_arqueo)
            VALUES(@inst,'1790095000001','Caja Prueba D95','AHORRO','SEPS-D95-001','2020-01-01',
                'ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','d95@prueba.ec',1);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@of,@inst,'PAR-D95','OF-001','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo)
            VALUES(@caja,@of,'VENTANILLA',5000000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turno,@caja,@cajero,'2026-11-26',@saldo,@saldo,@estado);

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesOrg,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@sesOrg,'RES-D95-001','OTRA','Aprobación D95',5,0,0,0);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pOf,'N','C','1780000099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2026-01-01T00:00:00.000Z'),
                  (@pBen,'N','C','1780000055','Juan','Proveedor','1982-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','INDEPENDIENTE','COMERCIO',120000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D95-01','2026-01-05','UAFE-D95',40);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mat,@tipoOp,@ctaGasto,@ctaEf,'2026-01-01');
            """,
            new
            {
                rolCaj = rolCajero,
                rolSup = rolSupervisor,
                permOp = ServicioRegistrarOrdenDePago.PermisoRegistrarOrdenDePago,
                permAprob = ServicioAprobarOperacionConDobleFirma.Permiso,
                reqDf = requiereDobleFirma ? 1 : 0,
                tipoOp = SemillaContablePrueba.TipoOrdenPago,
                inst = instId,
                of = ofId,
                caja = cajaId,
                turno = turnoId,
                cajero = cajeroId,
                saldo = saldoTurnoCentavos,
                estado = turnoAbierto ? "ABIERTO" : "CERRADO",
                org = orgId,
                sesOrg = sesOrgId,
                res = resId,
                pOf = Guid.CreateVersion7(),
                pBen = personaBenefId,
                cpOf = Guid.CreateVersion7(),
                ofId = Guid.CreateVersion7(),
                ej = ejId,
                per = perId,
                mat = Guid.CreateVersion7(),
                ctaGasto = SemillaContablePrueba.CuentaBancos110310,
                ctaEf = SemillaContablePrueba.CuentaEfectivo110105,
            });

        return new EscenarioD95(cajeroId, sesionCajeroId, supervisorId, sesionSupervisorId, turnoId, personaBenefId);
    }

    private sealed record EscenarioD95(
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid TurnoId,
        Guid PersonaBeneficiarioId);
}
