using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ReportesEIndicadores;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D10;

[Trait("Historia", "SCRUM-78")]
[Trait("Modulo", "D10")]
public sealed class ServicioConfigurarEstructurasDeReportePruebas : BaseDePrueba
{
    private static readonly Guid EnteSepsId = Guid.Parse("b684ba7c-8407-5963-b086-61f48f2c5189");
    private static readonly Guid EstructuraB11SemillaId = Guid.Parse("78b52766-7f50-5f7e-8858-eb95f6993a9b");
    private static readonly Guid CuentaActivoId = Guid.Parse("a5059515-9d9b-5a35-8445-67e76b4581fa");

    [Fact]
    [Trait("Criterio", "SCRUM-78/CA-1")]
    [Trait("Criterio", "SCRUM-78/CA-2")]
    [Trait("Criterio", "SCRUM-78/CA-3")]
    public async Task FlujoPrincipal_ConfiguraEstructuraVersionadaConCamposYReglasIdempotente()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var servicio = CrearServicio();

        var comandoId = Guid.CreateVersion7();
        var comando = new ConfigurarEstructuraReporteComando(
            comandoId,
            EnteSepsId,
            Codigo: "R01",
            VersionManual: "V1.0",
            Formato: "ZIP",
            PatronNombre: "R01_RUC_dd-mm-aaaa",
            Aplicabilidad: "INTEGRACION",
            VigenteDesde: new DateOnly(2026, 1, 1),
            VigenteHasta: null,
            RequiereEstructuraId: EstructuraB11SemillaId,
            Campos:
            [
                new CampoEstructuraEntrada(1, "codigo_cuenta", "CARACTER", 12, true, "con_plan_cuenta.codigo"),
                new CampoEstructuraEntrada(2, "saldo_final", "NUMERICO", 18, true, "con_saldo_contable.saldo_final"),
            ],
            ReglasCuadre:
            [
                new ReglaCuadreEntrada("Cuadre R01 contra activos", CuentaActivoId, "nivel = 1", 0L),
            ]);

        var res = await servicio.ConfigurarEstructura(comando, TestContext.Current.CancellationToken);
        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        Assert.Equal("R01", res.Datos!.Codigo);
        Assert.Equal("INTEGRACION", res.Datos.Aplicabilidad);
        Assert.Equal(2, res.Datos.CantidadCampos);
        Assert.Equal(1, res.Datos.CantidadReglasCuadre);

        // CA-2: Idempotencia
        var repetido = await servicio.ConfigurarEstructura(comando, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo);
        Assert.Equal(res.Datos.EstructuraId, repetido.Datos!.EstructuraId);

        // Solapamiento de vigencia rechazado por disparador E-DAT-006
        var solapado = await servicio.ConfigurarEstructura(
            comando with { ComandoId = Guid.CreateVersion7(), VersionManual = "V2.0" },
            TestContext.Current.CancellationToken);
        Assert.True(solapado.EsFallo);
        Assert.Equal("E-DAT-006", solapado.Error.Codigo);

        // Cierre de vigencia anterior y creación de nueva versión
        var nuevaVersion = await servicio.ConfigurarEstructura(
            comando with
            {
                ComandoId = Guid.CreateVersion7(),
                VersionManual = "V2.0",
                VigenteDesde = new DateOnly(2026, 7, 1),
                CerrarEstructuraAnteriorId = res.Datos.EstructuraId,
                FechaCierreAnterior = new DateOnly(2026, 6, 30),
            },
            TestContext.Current.CancellationToken);
        Assert.False(nuevaVersion.EsFallo, nuevaVersion.EsFallo ? nuevaVersion.Error?.Mensaje : null);

        // CA-3: Bitácora encadenada intacta
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioConfigurarEstructurasDeReporte CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        return new ServicioConfigurarEstructurasDeReporte(
            ejecutor,
            new ReportesEIndicadoresRepositorio(),
            uow,
            new SesionActual(),
            new SesionUsuarioRepositorio());
    }
}
