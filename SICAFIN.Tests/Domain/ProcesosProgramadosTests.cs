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
}
