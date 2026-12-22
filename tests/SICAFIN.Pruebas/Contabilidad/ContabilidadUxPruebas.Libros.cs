using System.Net.Http;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class ContabilidadUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task MatrizAsientosYCierresConFilasPobladas(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var matriz = new PantallaContabilidadViewModel(canal);
        using var asientos = new PantallaAsientosContablesViewModel(canal);
        using var cierres = new PantallaCierresContablesViewModel(canal);
        var usuario = Guid.CreateVersion7();
        var id = usuario.ToString("D");
        matriz.CambiarUsuario(usuario);
        asientos.CambiarUsuario(usuario);
        cierres.CambiarUsuario(usuario);
        matriz.IndiceSeccion = 1;
        asientos.IndicePestana = 0;
        cierres.IndicePestana = 1;
        matriz.PaginadorMatrizContable.RefrescarFuente([
            new(id, "PAGO_CRE", "Crédito", "Capital", "110105 · Caja general", "140110 · Cartera comercial", "Vigente", "2026-12-01"),
        ]);
        asientos.PaginadorAsientos.RefrescarFuente([
            new(id, "AS-000012", "2026-12-01", "AJUSTE", "PENDIENTE_APROBACION", "$ 2.345.678,90", "$ 2.345.678,90"),
        ]);
        cierres.PaginadorSocios.RefrescarFuente([
            new(1, id, "$ 2.345.678,90", "$ 1.234,56"),
        ]);
        VerificarAnchoConsulta(new PantallaContabilidad { DataContext = matriz }, ancho);
        VerificarAnchoConsulta(new PantallaAsientosContables { DataContext = asientos }, ancho);
        VerificarAnchoConsulta(new PantallaCierresContables { DataContext = cierres }, ancho);
        return Task.CompletedTask;
    });

    [Fact]
    public Task EditarBuscadorDesvinculaSocioDeLaLinea() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaAsientosContablesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var id = Guid.CreateVersion7().ToString("D");
        var socio = new OpcionBusquedaSocio(id, id, "S-101", "Cédula", "0123456789", "Ana Andrade", "ACTIVO");
        modelo.BuscadorSocioLinea.Texto = socio.Etiqueta;
        await modelo.BuscadorSocioLinea.SeleccionarAsync(socio);
        Assert.Equal(id, modelo.SocioLineaId);
        modelo.BuscadorSocioLinea.Texto = "Otra persona";
        await modelo.BuscadorSocioLinea.SeleccionarAsync(socio);
        Assert.Empty(modelo.SocioLineaId);
        Assert.Null(modelo.SocioEncontradoLinea);
    });

    [Fact]
    public void LibrosTraducenEstadosTiposYOcultanIdentificadoresEnConfirmaciones()
    {
        var raiz = BuscarRaizRepositorio();
        var cierres = File.ReadAllText(Path.Combine(raiz, "src", "SICAFIN.Escritorio", "Pantallas", "Contabilidad", "PantallaCierresContablesViewModel.cs"));
        var estado = typeof(FilaAsientoSesionTabla).GetProperty("EstadoVisible")!;
        var tipo = typeof(FilaAsientoSesionTabla).GetProperty("TipoVisible")!;
        var fila = new FilaAsientoSesionTabla("id", "A-1", "2026-01-01", "DEPRECIACION", "PENDIENTE_APROBACION", "$ 1.00", "$ 1.00");

        Assert.Equal("Pendiente de aprobación", estado.GetValue(fila));
        Assert.Equal("Depreciación", tipo.GetValue(fila));
        Assert.DoesNotContain("({solicitud.PeriodoContableId})", cierres, StringComparison.Ordinal);
        Assert.DoesNotContain("({r.EjercicioId})", cierres, StringComparison.Ordinal);
        Assert.Contains("auditoriaActual == auditoriaId", cierres, StringComparison.Ordinal);
    }
}
