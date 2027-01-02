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

[Trait("Historia", "SCRUM-152")]
public sealed class ServicioAnularDesembolsoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-1")]
    [Trait("Criterio", "SCRUM-152/CA-7")]
    [Trait("Criterio", "SCRUM-152/CA-8")]
    [Trait("Criterio", "SCRUM-152/CA-9")]
    public async Task FlujoPrincipal_AnularDesembolsoVigenteSinPagos_DebitaNetoLiberaBloqueosCancelaCreditoYEsIdempotente()
    {
        var esc = SembrarEscenario(valorNeto: 80000, saldoInicialAntesDesembolso: 20000, bloqueoEncaje: 10000);
        var solicitudId = SembrarSolicitudAprobada(esc.SupervisorId, esc.SesionSupervisorId, esc.AprobadorId, esc.SesionAprobadorId, esc.CreditoId);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d24", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var cmd = new AnularDesembolsoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            "Desembolso duplicado solicitado para anulación inmediata.",
            solicitudId);

        var res = await servicio.AnularDesembolso(cmd, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        var datos = res.Datos!;
        Assert.Equal("CANCELADO", datos.EstadoCreditoResultante);
        Assert.Equal(80000L, datos.ValorNetoDebitadoCentavos);
        Assert.Equal(20000L, datos.SaldoContableResultanteCentavos);
        Assert.Equal(1, datos.BloqueosLiberados);
        Assert.Equal(10000L, datos.MontoBloqueosLiberadosCentavos);
        Assert.Equal(esc.AprobadorId, datos.AprobadoPor);

        // idempotencia con el mismo comandoId devuelve resultado original sin duplicar.
        var repetido = await servicio.AnularDesembolso(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(datos.TransaccionAnulacionId, repetido.Datos!.TransaccionAnulacionId);
        Assert.Equal(datos.MovimientoDebitoId, repetido.Datos.MovimientoDebitoId);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal("CANCELADO", cn.ExecuteScalar<string>("SELECT estado FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId }));
        Assert.Equal(20000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorroId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorroId }));
        Assert.Equal("LIBERADO", cn.ExecuteScalar<string>("SELECT estado FROM aho_bloqueo_ahorro WHERE credito_id = @id;", new { id = esc.CreditoId }));
        // Operación original se conserva intacta.
        Assert.Equal("V", cn.ExecuteScalar<string>("SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;", new { id = esc.TransaccionDesembolsoId }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_desembolso WHERE credito_id = @id;", new { id = esc.CreditoId }));
        // contabilización atómica y bitácora encadenada.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-2")]
    public async Task Flujo2a_CreditoConPagoRegistrado_RechazaAnulacion()
    {
        var esc = SembrarEscenario(valorNeto: 80000, saldoInicialAntesDesembolso: 20000, bloqueoEncaje: 0, conPagoVigente: true);
        var solicitudId = SembrarSolicitudAprobada(esc.SupervisorId, esc.SesionSupervisorId, esc.AprobadorId, esc.SesionAprobadorId, esc.CreditoId);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d24", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var res = await servicio.AnularDesembolso(
            new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Intento con pagos", solicitudId),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-CRE-ANULACION-CON-PAGOS", res.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-5")]
    public async Task ReglaR02_SaldoDisponibleMenorAlNetoPorBloqueos_RechazaAntesDeBase()
    {
        // Saldo contable total tras desembolso = 80000 + 5000 = 85000, pero bloqueo vigente = 20000 -> disponible = 65000 < 80000.
        var esc = SembrarEscenario(valorNeto: 80000, saldoInicialAntesDesembolso: 5000, bloqueoEncaje: 20000);
        var solicitudId = SembrarSolicitudAprobada(esc.SupervisorId, esc.SesionSupervisorId, esc.AprobadorId, esc.SesionAprobadorId, esc.CreditoId);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d24", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var res = await servicio.AnularDesembolso(
            new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Neto no disponible por bloqueo", solicitudId),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-AHO-SALDO-INSUFICIENTE", res.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-6")]
    public async Task ReglaR03_SinSolicitudAutogeneraPendienteYSinAprobarRechazaAnulacion()
    {
        var esc = SembrarEscenario(valorNeto: 80000, saldoInicialAntesDesembolso: 20000, bloqueoEncaje: 0);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d24", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var pend = await servicio.AnularDesembolso(
            new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Sin doble firma"),
            TestContext.Current.CancellationToken);

        Assert.False(pend.EsFallo);
        Assert.True(pend.Datos!.PendienteDobleFirma);
        Assert.NotNull(pend.Datos.SolicitudAprobacionId);

        var res = await servicio.AnularDesembolso(
            new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Sin doble firma", pend.Datos.SolicitudAprobacionId),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CodigosError.Tes013, res.Error?.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-3")]
    public async Task Flujo6a_PeriodoContableCerrado_RechazaYNoGrabaNada()
    {
        var esc = SembrarEscenario(valorNeto: 80000, saldoInicialAntesDesembolso: 20000, bloqueoEncaje: 0, periodoCerrado: true);
        var solicitudId = SembrarSolicitudAprobada(esc.SupervisorId, esc.SesionSupervisorId, esc.AprobadorId, esc.SesionAprobadorId, esc.CreditoId);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d24", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var res = await servicio.AnularDesembolso(
            new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Período cerrado", solicitudId),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CodigosError.Con008, res.Error?.Codigo);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal("VIGENTE", cn.ExecuteScalar<string>("SELECT estado FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId }));
        Assert.Equal(100000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorroId }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-152/CA-4")]
    public void DisparadoresBase_SaldoResultanteYCuentaCancelada_LleganComoErrorFuncional()
    {
        var esc = SembrarEscenario(valorNeto: 50000, saldoInicialAntesDesembolso: 10000, bloqueoEncaje: 0);
        var traductor = new TraductorErrores();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        // trg_aho_movimiento_ahorro__saldo_resultante (E-AHO-004).
        var exSaldo = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@id,@tx,@cta,@comp,'D',1000,999999,'2026-11-26',99);
            """,
            new { id = Guid.CreateVersion7(), tx = esc.TransaccionDesembolsoId, cta = esc.CuentaAhorroId, comp = esc.VersionProductoId }));
        var errSaldo = traductor.Traducir(exSaldo);
        Assert.Equal(CodigosError.Aho004, errSaldo.Codigo);
        Assert.Equal(TipoError.Funcional, errSaldo.Tipo);
        Assert.DoesNotContain("SQL", errSaldo.Mensaje, StringComparison.OrdinalIgnoreCase);

        // trg_aho_movimiento_ahorro__cuenta_cancelada (E-AHO-007).
        cn.Execute("UPDATE aho_cuenta_ahorro SET estado = 'CANCELADA' WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorroId });
        var exCanc = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@id,@tx,@cta,@comp,'D',1000,59000,'2026-11-26',99);
            """,
            new { id = Guid.CreateVersion7(), tx = esc.TransaccionDesembolsoId, cta = esc.CuentaAhorroId, comp = esc.VersionProductoId }));
        var errCanc = traductor.Traducir(exCanc);
        Assert.Equal(CodigosError.Aho007, errCanc.Codigo);
        Assert.Equal(TipoError.Funcional, errCanc.Tipo);
        Assert.DoesNotContain("SQL", errCanc.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private ServicioAnularDesembolso CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var asientos = new AsientoContableRepositorio();
        var transacciones = new TransaccionRepositorio();
        return new ServicioAnularDesembolso(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new ReversoOperacionRepositorio(),
            transacciones,
            new Contabilizar(uow, sesion, traductor, reloj, asientos, transacciones));
    }

    private EscenarioD24 SembrarEscenario(
        long valorNeto,
        long saldoInicialAntesDesembolso,
        long bloqueoEncaje,
        bool conPagoVigente = false,
        bool periodoCerrado = false)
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
                VALUES(@p,'N','C',@id,'Supervisor','D24','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@u,@p,@nom,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@s,@u,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-D24','EXITO',@h);
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@rol,'2026-01-01',@sys);
                """,
                new
                {
                    p = Guid.CreateVersion7(),
                    u,
                    s,
                    rol = rolSupervisor,
                    sys = SesionActual.UsuarioSistemaId,
                    id = $"175400000{i + 1}",
                    nom = $"sup_d24_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite) VALUES(@rol,@permiso,999999999999999);",
            new { rol = rolSupervisor, permiso = ServicioAnularDesembolso.PermisoAnularDesembolso });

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
        var tipoAnulacionId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'ANULACION' LIMIT 1;");
        var tipoDesembId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DESEMB' LIMIT 1;");
        var tipoDepId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO' LIMIT 1;");
        var tipoPagoId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'PAGO_CRE' LIMIT 1;");
        var segId = cn.ExecuteScalar<Guid>("SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'CONSUMO' LIMIT 1;");
        var canalId = cn.ExecuteScalar<Guid>("SELECT canal_id FROM cre_canal_pago LIMIT 1;");

        cn.Execute(
            """
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mId,@tipoAnul,@c1,@c2,'2026-01-01');
            """,
            new { mId = Guid.CreateVersion7(), tipoAnul = tipoAnulacionId, c1 = cuentas[0], c2 = cuentas[1] });

        var socioId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();
        var prodAho = Guid.CreateVersion7();
        var compId = Guid.CreateVersion7();
        var prodCre = Guid.CreateVersion7();
        var orgId = Guid.CreateVersion7();
        var sesId = Guid.CreateVersion7();
        var resId = Guid.CreateVersion7();
        var manId = Guid.CreateVersion7();
        var verId = Guid.CreateVersion7();
        var solId = Guid.CreateVersion7();
        var credId = Guid.CreateVersion7();
        var desembId = Guid.CreateVersion7();
        var instId = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-D24','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-D24','PRV-D24','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-D24','CAN-D24','Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            VALUES(@instId,'1790044444001','Caja D24','AHORRO','SEPS-D24','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','d24@prueba.ec');
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@ofId,@instId,'PAR-D24','OF-D24','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,@ofId,'VENTANILLA',500000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turnoId,@cajaId,@supervisorId,'2026-11-26',100000,100000,'ABIERTO');
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pSoc,'N','C','1755000001','Socio','D24','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@socioId,@pSoc,'SOC-D24-001','2025-01-01','ACTIVO',0);
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@prodAho,'AHORRO','AHO-D24','Ahorro D24','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prodAho,@prodAho,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prodAho WHERE producto_id=@prodAho;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@compId,@prodAho,'VISTA',1,1,0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cuentaAhorroId,@socioId,'CTA-D24-001','V','DA','2026-01-01',@saldoTotal,@bloqueoEncaje,'ACTIVA');

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@orgId,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesId,@orgId,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@resId,@sesId,'RES-D24-01','CREDITO','Aprobación D24',5,0,0,0);
            INSERT INTO pla_manual_interno(manual_id,tipo) VALUES(@manId,'CREDITO');
            INSERT INTO pla_version_manual(version_manual_id,manual_id,version,resolucion_aprobacion_id,vigente_desde)
            VALUES(@verId,@manId,1,@resId,'2026-01-05');
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@prodCre,'CREDITO','CRE-D24','Crédito D24','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO cre_producto_credito(producto_id,segmento_id,nombre,metodo,tasa_nominal_anual,monto_maximo,plazo_max_meses,pct_encaje,garantes_requeridos)
            VALUES(@prodCre,@segId,'Consumo D24','FRANCES',120000,1000000,36,0,0);
            INSERT INTO cre_solicitud_credito(solicitud_id,socio_id,producto_id,version_manual_id,monto,plazo_meses,destino,capacidad_pago,pct_sobre_activos,socio_es_dignatario,estado)
            VALUES(@solId,@socioId,@prodCre,@verId,@valorNeto,12,'Consumo',50000,100000,0,'APROBADA');
            INSERT INTO cre_credito(credito_id,numero_operacion,solicitud_id,socio_id,producto_id,monto,numero_cuotas,periodicidad_pago,tipo_origen,origen_operacion,tipo_operacion,destino_financiero,actividad_destino,parroquia_destino_id,fecha_concesion,fecha_vencimiento,tasa_nominal_anual,tasa_efectiva_anual,fecha_desembolso,tasa_maxima_aplicada,saldo_capital,estado_cartera,estado)
            VALUES(@credId,'OP-D24-001',@solId,@socioId,@prodCre,@valorNeto,12,'MENSUAL','NUEVA','PROPIO','CREDITO','CONSUMO','GENERAL','PAR-D24','2026-11-01','2027-11-01',120000,126800,'2026-11-26',167700,@valorNeto,'POR_VENCER','VIGENTE');
            """,
            new
            {
                pSoc = Guid.CreateVersion7(),
                socioId,
                prodAho,
                compId,
                cuentaAhorroId,
                saldoTotal = saldoInicialAntesDesembolso + valorNeto,
                bloqueoEncaje,
                orgId,
                sesId,
                resId,
                manId,
                verId,
                prodCre,
                segId,
                solId,
                credId,
                valorNeto,
                instId,
                ofId,
                cajaId,
                turnoId,
                supervisorId,
            });

        // Insertar depósito inicial + desembolso + movimientos de ahorro.
        var txDepIni = InsertarTransaccionYAsiento(cn, periodoId, turnoId, cuentas[0], cuentas[1], tipoDepId, saldoInicialAntesDesembolso, socioId);
        cn.Execute(
            """
            INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cta, @comp);
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@m1,@txDep,@cta,@comp,'C',@sIni,@sIni,'2026-11-26',1);
            """,
            new { m1 = Guid.CreateVersion7(), txDep = txDepIni, cta = cuentaAhorroId, comp = compId, sIni = saldoInicialAntesDesembolso });

        var txDesembId = InsertarTransaccionYAsiento(cn, periodoId, turnoId, cuentas[0], cuentas[1], tipoDesembId, valorNeto, socioId);
        cn.Execute(
            """
            INSERT INTO cre_desembolso(desembolso_id,credito_id,transaccion_id,cuenta_ahorro_id,valor_bruto,valor_retenido_reserva,otros_descuentos,valor_neto,fecha)
            VALUES(@desembId,@credId,@txDesembId,@cta,@valorNeto,0,0,@valorNeto,'2026-11-26');
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@m2,@txDesembId,@cta,@comp,'C',@valorNeto,@saldoTotal,'2026-11-26',2);
            """,
            new
            {
                desembId,
                credId,
                txDesembId,
                cta = cuentaAhorroId,
                comp = compId,
                valorNeto,
                saldoTotal = saldoInicialAntesDesembolso + valorNeto,
                m2 = Guid.CreateVersion7(),
            });

        if (bloqueoEncaje > 0)
        {
            cn.Execute(
                """
                INSERT INTO aho_bloqueo_ahorro(bloqueo_id,cuenta_ahorro_id,tipo,credito_id,valor,desde,estado)
                VALUES(@bId,@cta,'ENCAJE_CREDITO',@credId,@bloqueoEncaje,'2026-11-26','VIGENTE');
                """,
                new { bId = Guid.CreateVersion7(), cta = cuentaAhorroId, credId, bloqueoEncaje });
        }

        if (conPagoVigente)
        {
            var txPago = InsertarTransaccionYAsiento(cn, periodoId, turnoId, cuentas[0], cuentas[1], tipoPagoId, 5000, socioId);
            cn.Execute(
                "INSERT INTO cre_pago_credito(pago_id,transaccion_id,credito_id,canal_id,valor) VALUES(@pId,@tx,@cred,@canal,5000);",
                new { pId = Guid.CreateVersion7(), tx = txPago, cred = credId, canal = canalId });
        }

        if (periodoCerrado)
        {
            cn.Execute(
                "UPDATE con_periodo_contable SET estado = 'CERRADO', cerrado_por = @sys, fecha_cierre = '2026-11-26T23:00:00.000Z' WHERE periodo_contable_id = @periodoId;",
                new { sys = SesionActual.UsuarioSistemaId, periodoId });
        }

        return new EscenarioD24(supervisorId, sesionSupervisorId, aprobadorId, sesionAprobadorId, credId, txDesembId, cuentaAhorroId, compId);
    }

    private static Guid InsertarTransaccionYAsiento(
        SqliteConnection cn,
        Guid periodoId,
        Guid turnoIdBase,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        Guid tipoId,
        long valor,
        Guid socioId)
    {
        var afectaEfectivo = cn.ExecuteScalar<long>("SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = @tipoId;", new { tipoId }) != 0;
        var turnoId = afectaEfectivo ? turnoIdBase : (Guid?)null;
        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var sys = SesionActual.UsuarioSistemaId;
        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asientoId,@num,@periodoId,'2026-11-26','DIARIO','AUTOMATICO','Asiento D24',@valor,@valor,'BORRADOR',@sys,@hA);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d1,@asientoId,@c1,@socioId,@valor,0);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber)
            VALUES(@d2,@asientoId,@c2,@socioId,0,@valor);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoId;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txId,@comp,@turnoId,@tipoId,@socioId,'2026-11-26','2026-11-26T11:00:00.000Z',@valor,'V',@sys,@asientoId,@hT);
            """,
            new
            {
                asientoId,
                num = $"ASI-D24-{asientoId:N}",
                periodoId,
                valor,
                sys,
                hA = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = cuentaDebeId,
                c2 = cuentaHaberId,
                socioId,
                txId,
                comp = $"CMP-D24-{txId:N}",
                turnoId,
                tipoId,
                hT = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
            });
        return txId;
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
                VALUES(@solicitudId,'D2.AnularDesembolso','cre_credito',@regId,@solicitanteId,'PENDIENTE','2026-11-26T12:00:00.000Z');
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

    private sealed record EscenarioD24(
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid AprobadorId,
        Guid SesionAprobadorId,
        Guid CreditoId,
        Guid TransaccionDesembolsoId,
        Guid CuentaAhorroId,
        Guid VersionProductoId);
}
