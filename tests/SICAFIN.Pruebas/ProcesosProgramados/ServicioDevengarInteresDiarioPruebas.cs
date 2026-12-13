using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Historia", "SCRUM-59")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class ServicioDevengarInteresDiarioPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-59/CA-1")]
    [Trait("Criterio", "SCRUM-59/CA-2")]
    [Trait("Criterio", "SCRUM-59/CA-3")]
    [Trait("Criterio", "SCRUM-59/CA-4")]
    [Trait("Criterio", "SCRUM-59/CA-7")]
    [Trait("Criterio", "SCRUM-59/CA-8")]
    public async Task Devengo30Dias500Al4PorCiento_Da167CentavosSinSesgoYEsIdempotente()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var cuentaId = SembrarCuentaConTasa4PorCiento(saldoCentavos: 50_000);
        var servicio = CrearServicio();

        // 30 días de devengamiento diario: USD 500 * 4% 360 * 30 = USD 1.67 (167 centavos exactos)
        var inicio = new DateOnly(2026, 11, 1);
        for (var i = 0; i < 30; i++)
        {
            var fecha = inicio.AddDays(i);
            var res = await servicio.DevengarDia(
                new DevengarInteresDiarioComando(Guid.CreateVersion7(), fecha),
                TestContext.Current.CancellationToken);
            Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
            Assert.Equal(360, res.Datos!.BaseDiasAnio);
            Assert.Equal(1, res.Datos.DevengosRegistrados);
        }

        // correr de nuevo el mismo día con distinto comandoId no duplica el devengamiento
        var repetidoDia = await servicio.DevengarDia(
            new DevengarInteresDiarioComando(Guid.CreateVersion7(), inicio),
            TestContext.Current.CancellationToken);
        Assert.False(repetidoDia.EsFallo);
        Assert.Equal(0, repetidoDia.Datos!.DevengosRegistrados);
        Assert.Equal(1, repetidoDia.Datos.DevengosOmitidosYaExistentes);

        using var cn = AbrirConexion();
        var devengos = cn.Query<long>(
            "SELECT interes FROM aho_interes_ahorro_diario WHERE cuenta_ahorro_id = @cuentaId;",
            new { cuentaId }).ToArray();
        Assert.Equal(30, devengos.Length);

        var totalCapitalizable = MotorInteres.CapitalizarMes(devengos);
        Assert.True(totalCapitalizable.EsExito);
        Assert.Equal(167L, totalCapitalizable.Valor.Centavos);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-59/CA-5")]
    [Trait("Criterio", "SCRUM-59/CA-6")]
    public void ControlesV1_SinFondoSolidarioYRechazosDeDisparadorTraducidosSinSql()
    {
        ManejadoresDeTipo.Registrar();
        using var cn = AbrirConexion();

        // FONDO_SOLIDARIO no existe ni se activa en V1
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_version_producto WHERE codigo = 'FONDO_SOLIDARIO';"));

        // cualquier rechazo de disparador SQLite llega como error funcional con código, nunca texto SQL
        var ex = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() =>
            cn.Execute("DELETE FROM aud_evento_bitacora;"));
        var traducido = new TraductorErrores().Traducir(ex);
        Assert.StartsWith("E-", traducido.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", traducido.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private ServicioDevengarInteresDiario CrearServicio()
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
        return new ServicioDevengarInteresDiario(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new ProcesosFinancierosRepositorio());
    }

    private Guid SembrarCuentaConTasa4PorCiento(long saldoCentavos)
    {
        using var cn = AbrirConexion();
        var p = Guid.CreateVersion7();
        var s = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var prod = Guid.CreateVersion7();
        var comp = Guid.CreateVersion7();
        var tasa = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p,'N','C','1770590001','Carlos','Ahorro','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s,@p,'SOC-D151-1','2025-01-10','ACTIVO',1);
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,vigente_desde)
            VALUES(@prod,'AHORRO','AHO-VISTA-59','Ahorro Vista','EN_EVALUACION','2025-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prod,@prod,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prod WHERE producto_id=@prod;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@comp,@prod,'VISTA',1,1,0);
            INSERT INTO aho_tasa_ahorro(tasa_id,version_producto_id,tasa_nominal_anual,vigente_desde)
            VALUES(@tasa,@comp,40000,'2025-01-01');
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,estado)
            VALUES(@c,@s,'CTA-D151-001','V','DA','2025-01-10',@saldo,'ACTIVA');
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES (@c,@comp);
            """,
            new { p, s, c, prod, comp, tasa, saldo = saldoCentavos });
        return c;
    }
}
