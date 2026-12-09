using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.D15;

[Trait("Historia", "SCRUM-117")]
[Trait("Modulo", "D15")]
public sealed class ServicioEvaluarReglasDeCumplimientoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-117/CA-1")]
    [Trait("Criterio", "SCRUM-117/CA-2")]
    [Trait("Criterio", "SCRUM-117/CA-3")]
    public async Task FlujoPrincipal_RegistraEvaluacionesYAbreAlertasAlIncumplir()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var esc = SembrarReglasYResponsable();
        var servicio = CrearServicio();

        var cmdId = Guid.CreateVersion7();
        var valores = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["REG-CUMPLE-117"] = 10_000_000L,
            ["REG-INCUMPLE-117"] = 50_000_000L,
        };

        var res = await servicio.EvaluarReglas(
            new EvaluarReglasDeCumplimientoComando(
                cmdId,
                new DateOnly(2026, 11, 30),
                Momento: "CIERRE_MENSUAL",
                ResponsableAlertaId: esc.ResponsableId,
                ValoresMedidos: valores),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(2, res.Datos!.ReglasEvaluadas);
        Assert.Equal(1, res.Datos.ReglasCumplidas);
        Assert.Equal(1, res.Datos.ReglasIncumplidas);
        Assert.Equal(1, res.Datos.AlertasGeneradas);

        // CA-2: Idempotencia
        var rep = await servicio.EvaluarReglas(
            new EvaluarReglasDeCumplimientoComando(
                cmdId,
                new DateOnly(2026, 11, 30),
                Momento: "CIERRE_MENSUAL",
                ResponsableAlertaId: esc.ResponsableId,
                ValoresMedidos: valores),
            TestContext.Current.CancellationToken);
        Assert.False(rep.EsFallo);
        Assert.Equal(res.Datos.AlertasGeneradas, rep.Datos!.AlertasGeneradas);

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_evaluacion_cumplimiento;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_alerta_cumplimiento WHERE estado = 'ABIERTA';"));
        // CA-3: Bitácora encadenada intacta
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioEvaluarReglasDeCumplimiento CrearServicio()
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
        return new ServicioEvaluarReglasDeCumplimiento(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new GrupoCajaRepositorio(consultaSql),
            new ProcesosProgramadosRepositorio(),
            new AlertaCumplimientoRepositorio(),
            reloj);
    }

    private (Guid ResponsableId, Guid ReglaCumpleId, Guid ReglaIncumpleId) SembrarReglasYResponsable()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var respId = Guid.CreateVersion7();
        var pResp = Guid.CreateVersion7();
        var r1 = Guid.CreateVersion7();
        var r2 = Guid.CreateVersion7();

        var paramInfo = cn.QuerySingle<(string ParametroId, string ArticuloId)>(
            "SELECT parametro_id AS ParametroId, articulo_id AS ArticuloId FROM reg_parametro_normativo WHERE codigo = 'TOPE_ACTIVOS' LIMIT 1;");

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pResp,'N','C','1771170001','Representante','Legal','1980-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',150000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@respId,@pResp,'rep_legal_117','$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
            INSERT INTO reg_regla_cumplimiento(regla_id,articulo_id,parametro_id,grupo_id,codigo,descripcion,tipo_control,momento,expresion,severidad)
            VALUES(@r1,@art,@par,NULL,'REG-CUMPLE-117','Regla que cumple tope','DETECTIVO','CIERRE_MENSUAL','valor_medido <= limite','ALERTA'),
                  (@r2,@art,@par,NULL,'REG-INCUMPLE-117','Regla que incumple tope','DETECTIVO','CIERRE_MENSUAL','valor_medido <= limite','ALERTA');
            """,
            new
            {
                pResp,
                respId,
                r1,
                r2,
                art = paramInfo.ArticuloId,
                par = paramInfo.ParametroId,
                h = Convert.ToHexStringLower(SHA256.HashData(respId.ToByteArray())),
            });

        return (respId, r1, r2);
    }
}
