using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.D15;

[Trait("Historia", "SCRUM-115")]
[Trait("Modulo", "D15")]
public sealed class ServicioReclasificarGrupoDeLaCajaPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-115/CA-1")]
    [Trait("Criterio", "SCRUM-115/CA-4")]
    [Trait("Criterio", "SCRUM-115/CA-5")]
    public async Task FlujoPrincipal_ActualizaGrupoVigenteIdempotenteYBitacoraIntegra()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        SembrarInstitucionYOficial(oficialSeparado: false);
        var servicio = CrearServicio();

        var cmdId = Guid.CreateVersion7();
        var res = await servicio.Reclasificar(
            new ReclasificarGrupoDeLaCajaComando(cmdId, new DateOnly(2026, 12, 31), ActivosTotalesCentavos: 25_000_000),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal("G2", res.Datos!.CodigoGrupo);
        Assert.False(res.Datos.SuperaTopeActivos);
        Assert.Null(res.Datos.AlertaId);

        // CA-4: Idempotencia
        var rep = await servicio.Reclasificar(
            new ReclasificarGrupoDeLaCajaComando(cmdId, new DateOnly(2026, 12, 31), ActivosTotalesCentavos: 25_000_000),
            TestContext.Current.CancellationToken);
        Assert.False(rep.EsFallo);
        Assert.Equal(res.Datos.GrupoId, rep.Datos!.GrupoId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_historial_grupo;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-115/CA-2")]
    [Trait("Criterio", "SCRUM-115/CA-3")]
    [Trait("Criterio", "SCRUM-115/CA-6")]
    public async Task Flujo2a_SuperaTopeActivosDinamico_GeneraAlertaYValidaOficialVigente()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        SembrarInstitucionYOficial(oficialSeparado: false);
        var servicio = CrearServicio();

        // CA-6: Cambiar TOPE_ACTIVOS en reg_parametro_normativo (cerrando vigencia anterior e insertando nueva versión)
        using (var cn = AbrirConexion())
        {
            var artId = cn.ExecuteScalar<string>(
                "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'TOPE_ACTIVOS' LIMIT 1;");
            cn.Execute(
                """
                UPDATE reg_parametro_normativo SET vigente_hasta = '2026-06-30'
                WHERE codigo = 'TOPE_ACTIVOS' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo(parametro_id,articulo_id,codigo,valor,unidad,vigente_desde,registrado_en)
                VALUES(@pId,@artId,'TOPE_ACTIVOS',20000000,'USD_CENTAVOS','2026-07-01','2026-07-01T00:00:00.000Z');
                """,
                new { pId = Guid.CreateVersion7(), artId });
        }

        var res = await servicio.Reclasificar(
            new ReclasificarGrupoDeLaCajaComando(Guid.CreateVersion7(), new DateOnly(2026, 12, 31), ActivosTotalesCentavos: 25_000_000),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.True(res.Datos!.SuperaTopeActivos);
        Assert.Equal(20_000_000L, res.Datos.TopeActivosVigenteCentavos);
        Assert.NotNull(res.Datos.AlertaId);

        // CA-3: sin oficial vigente, error funcional con código
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE pla_oficial_cumplimiento SET fecha_separacion = '2026-06-01';");
        }

        var sinOficial = await servicio.Reclasificar(
            new ReclasificarGrupoDeLaCajaComando(Guid.CreateVersion7(), new DateOnly(2026, 12, 30), ActivosTotalesCentavos: 30_000_000),
            TestContext.Current.CancellationToken);
        Assert.True(sinOficial.EsFallo);
        Assert.Equal("E-PLA-OFICIAL-NO-VIGENTE", sinOficial.Error?.Codigo);
    }

    private ServicioReclasificarGrupoDeLaCaja CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultaSql = new ConsultaSql(fabrica);
        return new ServicioReclasificarGrupoDeLaCaja(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new ProcesosProgramadosRepositorio(),
            new AlertaLavadoRepositorio());
    }

    private void SembrarInstitucionYOficial(bool oficialSeparado)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var inst = Guid.CreateVersion7();
        var org = Guid.CreateVersion7();
        var ses = Guid.CreateVersion7();
        var res = Guid.CreateVersion7();
        var pOf = Guid.CreateVersion7();
        var cpOf = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico,exige_testigo_arqueo)
            VALUES(@inst,'1790115000001','Caja Prueba D155','AHORRO','SEPS-D155-001','2020-01-01',
                'ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','d155@prueba.ec',1);
            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@org,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@ses,@org,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@res,@ses,'RES-D155-001','OTRA','Designación oficial',5,0,0,0);
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pOf,'N','C','1771150099','Oficial','Cumplimiento','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpOf,@pOf,'EMPLEADO','BAJO',12,'2026-01-05','2026-01-05');
            INSERT INTO pla_oficial_cumplimiento(oficial_id,contraparte_id,modalidad,calidad,resolucion_designacion_id,numero_calificacion_seps,fecha_calificacion,codigo_uafe,horas_capacitacion_pla,fecha_separacion)
            VALUES(@ofId,@cpOf,'INTERNO','TITULAR',@res,'CAL-D155','2026-01-05','UAFE-155',40,@sep);
            """,
            new
            {
                inst,
                org,
                ses,
                res,
                pOf,
                cpOf,
                ofId,
                sep = oficialSeparado ? "2026-06-01" : (string?)null,
            });
    }
}
