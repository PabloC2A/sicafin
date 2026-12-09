using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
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

[Trait("Historia", "SCRUM-151")]
public sealed class ServicioRegistrarOrdenDeIngresoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-151/CA-1")]
    [Trait("Criterio", "SCRUM-151/CA-9")]
    [Trait("Criterio", "SCRUM-151/CA-10")]
    [Trait("Criterio", "SCRUM-151/CA-11")]
    public async Task FlujoPrincipal_OrdenDeIngreso_IncrementaTurnoContabilizaYEsIdempotente()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 100_000, turnoAbierto: true);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d96", esc.SesionCajeroId, ["CAJERO"]);

        var cmd = new RegistrarOrdenDeIngresoComando(
            Guid.CreateVersion7(),
            esc.TurnoId,
            esc.PersonaEntregaId,
            SocioId: null,
            QuienEntregaNombre: "María Cobros",
            Concepto: "Recuperación de gasto administrativo propio",
            MontoCentavos: 45_000,
            DocumentoSoporte: "REC-ING-001");

        var res = await servicio.RegistrarOrdenIngreso(cmd, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(145_000, res.Datos!.SaldoSistemaTurnoResultanteCentavos);
        Assert.NotNull(res.Datos.TransaccionId);
        Assert.NotNull(res.Datos.AsientoId);

        var repetido = await servicio.RegistrarOrdenIngreso(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(res.Datos.TransaccionId, repetido.Datos!.TransaccionId);

        using var cn = AbrirConexion();
        Assert.Equal(145_000, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id=@id;", new { id = esc.TurnoId }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-151/CA-2")]
    [Trait("Criterio", "SCRUM-151/CA-3")]
    [Trait("Criterio", "SCRUM-151/CA-5")]
    [Trait("Criterio", "SCRUM-151/CA-7")]
    public async Task Controles_CuentaTercerosLicitudYEfectivoMaximo_AplicanCorrectamente()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 100_000, turnoAbierto: true);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d96", esc.SesionCajeroId, ["CAJERO"]);

        var terceros = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "Tercero",
                "Recaudación prohibida",
                10_000,
                CodigoCuentaContable: "230305"),
            TestContext.Current.CancellationToken);
        Assert.True(terceros.EsFallo);
        Assert.Equal("E-TES-CUENTA-TERCEROS-PROHIBIDA", terceros.Error?.Codigo);

        var sinLicitud = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Ingreso que alcanza UMBRAL_LICITUD",
                500_000),
            TestContext.Current.CancellationToken);
        Assert.True(sinLicitud.EsFallo);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinLicitud.Error?.Codigo);

        var conLicitud = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Ingreso con formulario de licitud",
                500_000,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    "María Cobros",
                    "Venta de activo propio",
                    "Ingreso a tesorería institucional",
                    "EFECTIVO")),
            TestContext.Current.CancellationToken);
        Assert.False(conLicitud.EsFallo, conLicitud.EsFallo ? conLicitud.Error?.Mensaje : null);
        Assert.NotNull(conLicitud.Datos!.FormularioLicitudId);

        var excesoMax = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Ingreso que alcanza EFECTIVO_MAXIMO",
                1_000_000),
            TestContext.Current.CancellationToken);
        Assert.True(excesoMax.EsFallo);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", excesoMax.Error?.Codigo);
        using var cn = AbrirConexion();
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-151/CA-4")]
    [Trait("Criterio", "SCRUM-151/CA-6")]
    public async Task Flujo4a_PeriodoCerrado_RechazaConCodigoFuncionalSinTextoSqlYNoGrabaNada()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 100_000, turnoAbierto: true);
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d96", esc.SesionCajeroId, ["CAJERO"]);

        var res = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Ingreso en período cerrado",
                25_000),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.StartsWith("E-", res.Error!.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cnVerif = AbrirConexion();
        Assert.Equal(100_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-151/CA-8")]
    public async Task DobleFirmaExigida_CreaSolicitudPendienteYNoGrabaSinAprobacion()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 100_000, turnoAbierto: true);
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE tes_tipo_transaccion SET requiere_doble_firma = 1, monto_doble_firma = 20000 WHERE codigo = 'ORDEN_INGRESO';");
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d96", esc.SesionCajeroId, ["CAJERO"]);

        var pend = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Ingreso sujeto a doble firma",
                30_000),
            TestContext.Current.CancellationToken);

        Assert.False(pend.EsFallo, pend.EsFallo ? pend.Error?.Mensaje : null);
        Assert.True(pend.Datos!.PendienteDobleFirma);
        Assert.NotNull(pend.Datos.SolicitudAprobacionId);
        Assert.Null(pend.Datos.TransaccionId);

        using var cnVerif = AbrirConexion();
        Assert.Equal(100_000L, cnVerif.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-151/CA-12")]
    public async Task CambioParametroNormativoVigente_CambiaEfectivoMaximoYLicitudSinTocarCodigo()
    {
        var esc = SembrarEscenario(saldoTurnoCentavos: 100_000, turnoAbierto: true);
        using (var cn = AbrirConexion())
        {
            var artLic = cn.ExecuteScalar<string>("SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'UMBRAL_LICITUD' LIMIT 1;");
            var uniLic = cn.ExecuteScalar<string>("SELECT unidad FROM reg_parametro_normativo WHERE codigo = 'UMBRAL_LICITUD' LIMIT 1;");
            var artMax = cn.ExecuteScalar<string>("SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'EFECTIVO_MAXIMO' LIMIT 1;");
            var uniMax = cn.ExecuteScalar<string>("SELECT unidad FROM reg_parametro_normativo WHERE codigo = 'EFECTIVO_MAXIMO' LIMIT 1;");
            cn.Execute("UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo IN ('UMBRAL_LICITUD', 'EFECTIVO_MAXIMO') AND vigente_hasta IS NULL;");
            cn.Execute(
                """
                INSERT INTO reg_parametro_normativo(
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta)
                VALUES
                    (@idLic, @artLic, 'UMBRAL_LICITUD', 50000, @uniLic, '2026-11-26', NULL),
                    (@idMax, @artMax, 'EFECTIVO_MAXIMO', 80000, @uniMax, '2026-11-26', NULL);
                """,
                new { idLic = Guid.CreateVersion7().ToString("D"), artLic, uniLic, idMax = Guid.CreateVersion7().ToString("D"), artMax, uniMax });
        }

        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.CajeroId, "caj.d96", esc.SesionCajeroId, ["CAJERO"]);

        var sinLic = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Alcanza nuevo UMBRAL_LICITUD",
                60_000),
            TestContext.Current.CancellationToken);
        Assert.True(sinLic.EsFallo);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinLic.Error?.Codigo);

        var sobreMax = await servicio.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                Guid.CreateVersion7(),
                esc.TurnoId,
                esc.PersonaEntregaId,
                null,
                "María Cobros",
                "Alcanza nuevo EFECTIVO_MAXIMO",
                85_000),
            TestContext.Current.CancellationToken);
        Assert.True(sobreMax.EsFallo);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", sobreMax.Error?.Codigo);
    }

    private ServicioRegistrarOrdenDeIngreso CrearServicio()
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
        var controlLavado = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            uow,
            new ParametrosVigentes(consultaSql),
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor,
            reloj);

        return new ServicioRegistrarOrdenDeIngreso(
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

    private EscenarioD96 SembrarEscenario(long saldoTurnoCentavos, bool turnoAbierto)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var personaEntregaId = Guid.CreateVersion7();
        var rolCajero = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO' LIMIT 1;");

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
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pCaj,'N','C','1790000001','Cajero','D96','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z'),
                  (@pOf,'N','C','1790000099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2026-01-01T00:00:00.000Z'),
                  (@pEnt,'N','C','1790000055','Maria','Cobros','1984-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','INDEPENDIENTE','COMERCIO',120000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@cajero,@pCaj,'caj_d96','$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
            INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
            VALUES(@sesCaj,@cajero,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-1','EXITO',@hCaj);
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@cajero,@rolCaj,'2026-01-01',@sys);
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite) VALUES(@rolCaj,@permIng,999999999999999);

            INSERT INTO reg_provincia(provincia_id,nombre) VALUES('PRV-D96','Pichincha');
            INSERT INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-D96','PRV-D96','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-D96','CAN-D96','Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico,exige_testigo_arqueo)
            VALUES(@inst,'1790096000001','Caja Prueba D96','AHORRO','SEPS-D96-001','2020-01-01',
                'ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','d96@prueba.ec',1);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@of,@inst,'PAR-D96','OF-001','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo)
            VALUES(@caja,@of,'VENTANILLA',5000000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turno,@caja,@cajero,'2026-11-26',@saldo,@saldo,@estado);

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesOrg,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@sesOrg,'RES-D96-001','OTRA','Aprobación D96',5,0,0,0);

            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05'),
                  (@cpEnt,@pEnt,'PROVEEDOR','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D96-01','2026-01-05','UAFE-D96',40);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ej,2026,'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@per,@ej,11,'ABIERTO');
            INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
            VALUES(@mat,@tipoIng,@ctaEf,@ctaIng,'2026-01-01');
            """,
            new
            {
                pCaj = Guid.CreateVersion7(),
                pOf = Guid.CreateVersion7(),
                pEnt = personaEntregaId,
                cajero = cajeroId,
                sesCaj = sesionCajeroId,
                hCaj = Convert.ToHexStringLower(SHA256.HashData(sesionCajeroId.ToByteArray())),
                rolCaj = rolCajero,
                sys = SesionActual.UsuarioSistemaId,
                permIng = ServicioRegistrarOrdenDeIngreso.PermisoRegistrarOrdenDeIngreso,
                inst = instId,
                of = ofId,
                caja = cajaId,
                turno = turnoId,
                saldo = saldoTurnoCentavos,
                estado = turnoAbierto ? "ABIERTO" : "CERRADO",
                org = orgId,
                sesOrg = sesOrgId,
                res = resId,
                cpOf = Guid.CreateVersion7(),
                cpEnt = Guid.CreateVersion7(),
                ofId = Guid.CreateVersion7(),
                ej = ejId,
                per = perId,
                mat = Guid.CreateVersion7(),
                tipoIng = SemillaContablePrueba.TipoOrdenIngreso,
                ctaEf = SemillaContablePrueba.CuentaEfectivo110105,
                ctaIng = SemillaContablePrueba.CuentaBancos110310,
            });

        return new EscenarioD96(cajeroId, sesionCajeroId, turnoId, personaEntregaId);
    }

    private sealed record EscenarioD96(Guid CajeroId, Guid SesionCajeroId, Guid TurnoId, Guid PersonaEntregaId);
}
