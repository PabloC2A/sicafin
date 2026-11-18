using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Cada transición del ciclo de vida de la cuenta queda en su fila (estado, fechas, quién y por qué) y la fila de una
/// cuenta que se cierra conserva lo que se cobró y se aprobó. Sobre SQLite real, no sobre listas en memoria.
/// </summary>
public sealed class CuentaAhorroCicloDeVidaPersistenciaTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 5, 4);

    private readonly SqliteConnection _conexion;
    private readonly DbContextOptions<SicafinDbContext> _opciones;

    public CuentaAhorroCicloDeVidaPersistenciaTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        _opciones = new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(_conexion).Options;
        using var contexto = Nuevo();
        contexto.Database.EnsureCreated();
    }

    public void Dispose() => _conexion.Dispose();

    private SicafinDbContext Nuevo() => new(_opciones);

    private static CuentaAhorro Solicitada(string numero = "AHO-01-000001", TerminosAhorro? terminos = null) =>
        CuentaAhorro.Solicitar(numero, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, Hoy,
            terminos: terminos);

    private async Task<CuentaAhorro> LeerAsync(Guid id)
    {
        await using var lectura = Nuevo();
        return await lectura.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    [Fact]
    public async Task LaSolicitud_SeGuardaPendienteConSusTerminosYSinFechasDeAprobacion()
    {
        var terminos = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, saldoMinimoApertura: 30m);
        var cuenta = Solicitada(terminos: terminos);
        await using (var escritura = Nuevo())
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        var leida = await LeerAsync(cuenta.Id);

        Assert.Equal(EstadoCuentaAhorro.PendienteAprobacion, leida.Estado);
        Assert.Equal(Hoy, leida.FechaSolicitud);
        Assert.Null(leida.FechaAprobacion);
        Assert.Null(leida.AprobadaPor);
        Assert.Null(leida.BloqueadaHasta);
        Assert.Equal(terminos, leida.Terminos);
    }

    [Fact]
    public async Task AprobarYActivar_QuedanEnLaFila_ConElBloqueoDePlazo()
    {
        var cuenta = Solicitada(terminos: TerminosAhorro.Crear(bloqueoFrecuencia: 6, bloqueoUnidad: UnidadBloqueo.Meses));
        await using (var escritura = Nuevo())
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using (var cambio = Nuevo())
        {
            var cargada = await cambio.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Id);
            cargada.Aprobar(Hoy.AddDays(1), "supervisor");
            await cambio.SaveChangesAsync();
            cargada.Activar(Hoy.AddDays(2), "cajero");
            await cambio.SaveChangesAsync();
        }

        var leida = await LeerAsync(cuenta.Id);

        Assert.Equal(EstadoCuentaAhorro.Activa, leida.Estado);
        Assert.Equal(Hoy.AddDays(1), leida.FechaAprobacion);
        Assert.Equal("supervisor", leida.AprobadaPor);
        Assert.Equal("cajero", leida.ActivadaPor);
        Assert.Equal(Hoy.AddDays(2), leida.FechaApertura);
        Assert.Equal(new DateOnly(2026, 11, 6), leida.BloqueadaHasta);
    }

    [Fact]
    public async Task ElRechazo_QuedaConSuMotivoFechaYAutor()
    {
        var cuenta = Solicitada();
        await using (var escritura = Nuevo())
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using (var cambio = Nuevo())
        {
            var cargada = await cambio.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Id);
            cargada.Rechazar(Hoy, "supervisor", "Cédula vencida");
            await cambio.SaveChangesAsync();
        }

        var leida = await LeerAsync(cuenta.Id);

        Assert.Equal(EstadoCuentaAhorro.Rechazada, leida.Estado);
        Assert.Equal(Hoy, leida.FechaCierre);
        Assert.Equal("supervisor", leida.CerradaPor);
        Assert.Equal("Cédula vencida", leida.MotivoCierre);
    }

    [Fact]
    public async Task ElEstado_SeGuardaConSuNombre_ParaQueLasCuentasViejasSigaLeyendose()
    {
        var cuenta = Solicitada();
        await using (var escritura = Nuevo())
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var texto = await lectura.Database.SqlQueryRaw<string>(
            "SELECT Estado AS Value FROM CuentasAhorro").SingleAsync();

        Assert.Equal("PendienteAprobacion", texto);
    }

    [Fact]
    public void ElNombreMasLargoDeEstado_CabeEnLaColumnaQueDeclaraElMapeo()
    {
        using var contexto = Nuevo();
        var columna = contexto.Model.FindEntityType(typeof(CuentaAhorro))!
            .FindProperty(nameof(CuentaAhorro.Estado))!.GetMaxLength();
        var mas = Enum.GetNames<EstadoCuentaAhorro>().Max(n => n.Length);

        Assert.NotNull(columna);
        Assert.True(mas <= columna, $"Un estado de {mas} caracteres no cabe en la columna Estado({columna}).");
    }

    [Fact]
    public async Task ListarActivas_TraeLosMovimientos_ParaQueElLotePuedaDevengar()
    {
        var cuenta = Solicitada();
        await using (var escritura = Nuevo())
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using (var cambio = Nuevo())
        {
            var cargada = await cambio.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Id);
            cargada.Aprobar(Hoy.AddDays(1), "supervisor");
            cargada.Activar(Hoy.AddDays(2), "cajero");
            cargada.Depositar(1200m, Hoy.AddDays(2), "cajero");
            await cambio.SaveChangesAsync();
        }

        await using var lectura = Nuevo();
        var listadas = await new CuentaAhorroRepositorio(lectura).ListarActivasAsync();

        var listada = Assert.Single(listadas, c => c.Id == cuenta.Id);
        Assert.Single(listada.Movimientos);
        Assert.True(listada.Devengar(Hoy.AddDays(30)) > 0);
    }

    [Fact]
    public async Task SecuenciaCuenta_DosLlamadasEnMismaUnidadDeTrabajoSinGuardar_AvanzaSinDuplicarFila()
    {
        await using var ctx = Nuevo();
        var secuencias = new SecuenciaCuenta(ctx);
        var sucursal = Guid.CreateVersion7();

        var primero = await secuencias.SiguienteAsync("AHO", sucursal);
        var segundo = await secuencias.SiguienteAsync("aho", sucursal);
        await ctx.SaveChangesAsync();

        Assert.Equal(1, primero);
        Assert.Equal(2, segundo);
    }
}
