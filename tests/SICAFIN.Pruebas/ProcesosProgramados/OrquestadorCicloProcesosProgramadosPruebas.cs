using System.Globalization;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class OrquestadorCicloProcesosProgramadosPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaOperativaInicial = new(2026, 11, 26);

    [Fact]
    public async Task EjecutarCicloAsync_DiaIntermedio_EjecutaCuatroProcesosDiariosSinCerrarFechaYEsIdempotente()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ct = TestContext.Current.CancellationToken;

        using var proveedor = CrearProveedorIntegrado();
        using var ambito = proveedor.CreateScope();
        using var sesionSistema = new SesionActual().AmbitoSistema();

        var orquestador = ambito.ServiceProvider.GetRequiredService<IOrquestadorCicloProcesosProgramados>();
        await orquestador.EjecutarCicloAsync(FechaOperativaInicial, ct);

        using var cn = AbrirConexion();
        var codigosEjecutados = (await cn.QueryAsync<string>(
            """
            SELECT proceso_codigo
            FROM aud_ejecucion_proceso
            WHERE fecha_negocio = @fecha
            ORDER BY proceso_codigo;
            """,
            new { fecha = FechaOperativaInicial.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })).ToArray();

        Assert.Equal(
            [
                "COB_CUENTAS_INACTIVAS",
                "COB_DEVENGO_INTERES_DIARIO",
                "COB_EVALUAR_CUMPLIMIENTO",
                "COB_MORA_Y_DEBITO_CUOTAS",
            ],
            codigosEjecutados);

        // El ciclo automático nunca cierra ni avanza la fecha operativa sin decisión humana.
        var estadoFecha = await cn.ExecuteScalarAsync<string>(
            "SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = @fecha;",
            new { fecha = FechaOperativaInicial.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        Assert.Equal("ABIERTA", estadoFecha);

        // Reejecutar el mismo día es idempotente y no duplica ejecuciones.
        await orquestador.EjecutarCicloAsync(FechaOperativaInicial, ct);
        var totalFilas = await cn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM aud_ejecucion_proceso WHERE fecha_negocio = @fecha;",
            new { fecha = FechaOperativaInicial.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        Assert.Equal(4L, totalFilas);

        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    public async Task EjecutarCicloAsync_UltimoDiaDelMes_IncluyeCapitalizacionMensual()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ct = TestContext.Current.CancellationToken;
        var finDeMes = new DateOnly(2026, 11, 30);

        using (var cnPrep = AbrirConexion())
        {
            cnPrep.Execute(
                """
                UPDATE reg_fecha_operativa
                SET estado = 'EN_CIERRE'
                WHERE fecha_negocio = '2026-11-26';

                UPDATE reg_fecha_operativa
                SET estado = 'CERRADA',
                    cerrada_en = '2026-11-26T23:59:00.000Z'
                WHERE fecha_negocio = '2026-11-26';

                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (
                    @fechaOperativaId,
                    '2026-11-30',
                    'ABIERTA',
                    '2026-11-30T08:00:00.000Z',
                    (SELECT usuario_id FROM aud_usuario WHERE nombre_usuario = 'sistema')
                );
                """,
                new { fechaOperativaId = Guid.CreateVersion7().ToString("D") });
        }

        using var proveedor = CrearProveedorIntegrado();
        using var ambito = proveedor.CreateScope();
        using var sesionSistema = new SesionActual().AmbitoSistema();

        var orquestador = ambito.ServiceProvider.GetRequiredService<IOrquestadorCicloProcesosProgramados>();
        await orquestador.EjecutarCicloAsync(finDeMes, ct);

        using var cn = AbrirConexion();
        var codigosEjecutados = (await cn.QueryAsync<string>(
            """
            SELECT proceso_codigo
            FROM aud_ejecucion_proceso
            WHERE fecha_negocio = @fecha
            ORDER BY proceso_codigo;
            """,
            new { fecha = finDeMes.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })).ToArray();

        Assert.Equal(
            [
                "COB_CAPITALIZACION_MENSUAL",
                "COB_CUENTAS_INACTIVAS",
                "COB_DEVENGO_INTERES_DIARIO",
                "COB_EVALUAR_CUMPLIMIENTO",
                "COB_MORA_Y_DEBITO_CUOTAS",
            ],
            codigosEjecutados);

        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServiceProvider CrearProveedorIntegrado()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.RemoveAll<FabricaConexiones>();
        servicios.AddSingleton(fabrica);
        return servicios.BuildServiceProvider();
    }
}
