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

[Trait("Historia", "SCRUM-143")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class ServicioMarcarCuentasInactivasPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-143/CA-1")]
    [Trait("Criterio", "SCRUM-143/CA-2")]
    [Trait("Criterio", "SCRUM-143/CA-3")]
    public async Task FlujoPrincipal_InactivaCuentasSinMovimientoIdempotenteYBitacoraIntegra()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var esc = SembrarCuentas();
        var servicio = CrearServicio();

        var cmdId = Guid.CreateVersion7();
        var res = await servicio.MarcarInactivas(
            new MarcarCuentasInactivasComando(cmdId, new DateOnly(2026, 11, 30)),
            TestContext.Current.CancellationToken);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal(12, res.Datos!.MesesInactividadVigentes);
        Assert.Equal(2, res.Datos.CuentasEvaluadas);
        Assert.Equal(1, res.Datos.CuentasInactivadas);
        Assert.Contains(esc.CuentaInactivaId, res.Datos.CuentasInactivadasIds);

        // Idempotencia
        var repetido = await servicio.MarcarInactivas(
            new MarcarCuentasInactivasComando(cmdId, new DateOnly(2026, 11, 30)),
            TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo);
        Assert.Equal(res.Datos.CuentasInactivadas, repetido.Datos!.CuentasInactivadas);

        using var cn = AbrirConexion();
        Assert.Equal("INACTIVA", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaInactivaId }));
        Assert.Equal("ACTIVA", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaRecienteId }));

        // Bitácora encadenada intacta
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

        // Dominio: primer movimiento reactiva la cuenta inactiva
        var version = Guid.CreateVersion7();
        var cuentaReconstruida = CuentaAhorro.Reconstruir(
            esc.CuentaInactivaId,
            esc.SocioInactivoId,
            "CTA-INAC-001",
            "V",
            "DA",
            new DateOnly(2024, 1, 10),
            Dinero.DeCentavos(10_000),
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            new DateOnly(2025, 1, 10),
            EstadoCuentaAhorro.Inactiva,
            null,
            null,
            productoId: Guid.CreateVersion7(),
            versionProductoId: version,
            ultimaSecuenciaMovimiento: 0);
        var reactivada = cuentaReconstruida.Depositar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            version,
            Dinero.DeCentavos(5_000),
            new DateOnly(2026, 12, 1));
        Assert.True(reactivada.EsExito);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuentaReconstruida.Estado);
    }

    private ServicioMarcarCuentasInactivas CrearServicio()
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
        return new ServicioMarcarCuentasInactivas(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultaSql),
            new ProcesosProgramadosRepositorio(),
            reloj);
    }

    private (Guid SocioInactivoId, Guid CuentaInactivaId, Guid CuentaRecienteId) SembrarCuentas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var p1 = Guid.CreateVersion7();
        var p2 = Guid.CreateVersion7();
        var s1 = Guid.CreateVersion7();
        var s2 = Guid.CreateVersion7();
        var c1 = Guid.CreateVersion7();
        var c2 = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@p1,'N','C','1770000001','Ana','Inactiva','1990-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2024-01-01T00:00:00.000Z'),
                  (@p2,'N','C','1770000002','Luis','Activo','1991-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2024-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@s1,@p1,'SOC-D158-1','2024-01-10','ACTIVO',1),
                  (@s2,@p2,'SOC-D158-2','2024-01-10','ACTIVO',1);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,fecha_ultimo_movimiento,estado)
            VALUES(@c1,@s1,'CTA-INAC-001','V','DA','2024-01-10',10000,'2025-01-10','ACTIVA'),
                  (@c2,@s2,'CTA-ACT-002','V','DA','2024-01-10',20000,'2026-10-15','ACTIVA');
            """,
            new { p1, p2, s1, s2, c1, c2 });

        return (s1, c1, c2);
    }
}
