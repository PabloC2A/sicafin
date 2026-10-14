using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class ProcesosProgramadosTests
{
    [Fact]
    public void CrearProceso_CronInvalido_Lanza()
    {
        Assert.Contains("La expresión cron debe tener", Assert.Throws<DomainException>(() =>
            ProcesoProgramado.Crear("MORA-DIARIA", "22:00")).Message);
    }

    [Fact]
    public void Proceso_RegistraCorrida()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *", "Mora cada noche");
        var fecha = new DateTime(2026, 2, 1, 22, 0, 0, DateTimeKind.Utc);
        proceso.RegistrarCorrida(fecha);
        Assert.Equal(fecha, proceso.UltimaEjecucion);
    }

    [Fact]
    public void Ejecucion_FalloSinError_Lanza()
    {
        var ejecucion = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        Assert.Contains("La ejecución fallida debe registrar el error", Assert.Throws<DomainException>(() => ejecucion.Finalizar(false)).Message);
    }

    [Fact]
    public void Ejecucion_FinalizarDosVeces_Lanza()
    {
        var ejecucion = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        ejecucion.Finalizar(true);
        Assert.Equal(EstadoEjecucion.Ok, ejecucion.Estado);
        Assert.NotNull(ejecucion.Fin);
        Assert.Contains("Solo se puede finalizar una ejecución en curso", Assert.Throws<DomainException>(() => ejecucion.Finalizar(true)).Message);
    }

    [Fact]
    public void DefinirParametro_ReemplazaSinDuplicar()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        proceso.DefinirParametro("tolerancia", "0", "Días de tolerancia");
        proceso.DefinirParametro("TOLERANCIA", "2", null);

        Assert.Single(proceso.Parametros);
        Assert.Equal("2", proceso.ValorParametro("tolerancia"));
        Assert.Equal("Días de tolerancia", proceso.Parametros[0].Descripcion);
    }

    [Fact]
    public void QuitarParametro_Inexistente_Lanza()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");

        Assert.Contains("El parámetro 'moneda' no existe en el proceso", Assert.Throws<DomainException>(() => proceso.QuitarParametro("moneda")).Message);
    }

    [Fact]
    public void Proceso_Crear_SinNombre_Lanza()
    {
        Assert.Contains("El nombre del proceso es obligatorio", Assert.Throws<DomainException>(() => ProcesoProgramado.Crear("  ", "0 22 * * *")).Message);
    }

    [Fact]
    public void Proceso_ActualizarCron_OkYProxima()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        var proxima = new DateTime(2026, 2, 2, 22, 0, 0, DateTimeKind.Utc);
        p.ActualizarCron("30 23 * * *", proxima);
        Assert.Equal("30 23 * * *", p.ExpresionCron);
        Assert.Equal(proxima, p.ProximaEjecucion);
    }

    [Fact]
    public void Proceso_ActualizarCron_Invalido_Lanza()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        Assert.Contains("La expresión cron debe tener", Assert.Throws<DomainException>(() => p.ActualizarCron("no-cron")).Message);
    }

    [Fact]
    public void Proceso_DesactivarYActivar_CambianFlag()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        p.Desactivar();
        Assert.False(p.Activo);
        p.Activar();
        Assert.True(p.Activo);
    }

    [Fact]
    public void Proceso_QuitarParametro_OkYValorNull()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        p.DefinirParametro("tol", "2", null);
        p.QuitarParametro("TOL");
        Assert.Empty(p.Parametros);
        Assert.Null(p.ValorParametro("tol"));
        Assert.Null(p.ValorParametro("inexistente"));
    }

    [Fact]
    public void Proceso_DefinirParametro_SinNombre_Lanza()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        Assert.Contains("El nombre del parámetro es obligatorio", Assert.Throws<DomainException>(() => p.DefinirParametro("  ", "1", null)).Message);
    }

    [Fact]
    public void Ejecucion_Iniciar_SinProceso_Lanza()
    {
        Assert.Contains("La ejecución debe pertenecer a un proceso", Assert.Throws<DomainException>(() => EjecucionProceso.Iniciar(Guid.Empty)).Message);
    }

    [Fact]
    public void Ejecucion_FinalizarOk_ConNota()
    {
        var e = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        e.Finalizar(true, "nota");
        Assert.Equal(EstadoEjecucion.Ok, e.Estado);
        Assert.Equal("nota", e.Error);
    }
}
