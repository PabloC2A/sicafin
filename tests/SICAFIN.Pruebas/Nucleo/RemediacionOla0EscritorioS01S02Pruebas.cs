using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "EscritorioOla0")]
public sealed class RemediacionOla0EscritorioS01S02Pruebas
{
    [Fact]
    public void CombosYTiposEnum_AlineadosConDominioYBaseDeDatos()
    {
        using var handler = new StubHttpHandler();
        using var canal = new CanalServicio(handler);

        using var socios = new PantallaBajaSocioViewModel(canal);
        Assert.Contains(socios.CausasBaja, static c => c.Codigo == "RETIRO");
        Assert.Contains(socios.CausasBaja, static c => c.Codigo == "PERDIDA_DE_VINCULO");
        Assert.DoesNotContain(socios.CausasBaja, static c => c.Codigo == "RETIRO_VOLUNTARIO");

        var empProv = new PantallaEmpleadosProveedoresViewModel(canal);
        Assert.Equal(["ACTIVO", "INACTIVO"], empProv.EstadosProveedor.Select(static e => e.Codigo));

        var bloqueos = new PantallaBloqueosCuentaViewModel(canal);
        Assert.Contains(bloqueos.TiposMedida, static t => t.Codigo == "INMOVILIZAR_CUENTA");
        Assert.DoesNotContain(bloqueos.TiposMedida, static t => t.Codigo == "BLOQUEADA");

        var entidades = new PantallaEntidadesYCuentasViewModel(canal);
        Assert.Equal("AHORROS", entidades.TipoCuenta);

        var conciliacion = new PantallaConciliacionBancariaViewModel(canal);
        Assert.Equal(
            ["TRANSFERENCIA_ENTRANTE", "TRANSFERENCIA_SALIENTE", "DEPOSITO", "RETIRO", "NOTA_DEBITO", "NOTA_CREDITO"],
            conciliacion.TiposMovimiento);
        Assert.Equal("DEPOSITO", conciliacion.TipoMovimiento);

        var inversiones = new PantallaInversionesViewModel(canal);
        Assert.Equal(["CUENTA_AHORRO", "PLAZO_FIJO"], inversiones.TiposInversion);
        Assert.Contains("ANUAL", inversiones.PeriodicidadesPago);

        var contabilidad = new PantallaContabilidadViewModel(canal);
        Assert.DoesNotContain(contabilidad.ModulosMatriz, static m => m.Codigo is "CAJ" or "NOM");
        Assert.Contains(contabilidad.ModulosMatriz, static m => m.Codigo == "TES");
        Assert.Contains(contabilidad.ModulosMatriz, static m => m.Codigo == "PER");
        Assert.Contains(contabilidad.Componentes, static c => c.Codigo == "AHORRO");
        Assert.Contains(contabilidad.Componentes, static c => c.Codigo == "APORTACION_PATRIMONIAL");
        Assert.Contains(contabilidad.Componentes, static c => c.Codigo == "FONDO_INSTITUCIONAL");
        Assert.Contains(contabilidad.Componentes, static c => c.Codigo == "CARGO_SOCIO");

        var asientos = new PantallaAsientosContablesViewModel(canal);
        Assert.DoesNotContain("APERTURA", asientos.TiposAsiento.Select(tipo => tipo.Codigo));
        Assert.Contains("PROVISION", asientos.TiposAsiento.Select(tipo => tipo.Codigo));
        Assert.Contains("DEPRECIACION", asientos.TiposAsiento.Select(tipo => tipo.Codigo));

        var cierres = new PantallaCierresContablesViewModel(canal);
        Assert.Equal(["AHORRO_PROMEDIO", "INTERESES_PAGADOS"], cierres.BasesReparto);
        Assert.Equal("AHORRO_PROMEDIO", cierres.BaseReparto);

        var estructuras = new PantallaEstructurasReporteViewModel(canal);
        Assert.Equal(["ZIP", "ZIP_XML_MD5", "XML_UAFE"], estructuras.FormatosEstructura);
        Assert.Equal("ZIP", estructuras.FormatoEstructura);
    }

    [Fact]
    public void BajaSociosAxaml_FijaMaxLength30YMarcaRespaldoObligatorio()
    {
        var axaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Socios\PantallaBajaSocio.axaml"));
        Assert.Contains("BajaMotivoSalida}\" MaxLength=\"30\"", axaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Adjuntar respaldo (opcional)", axaml, StringComparison.Ordinal);
    }

    [Fact]
    public void ParroquiaDestinoConCodigoNoUuid_NoEsRechazadaPorTryParseUuid()
    {
        var fuente = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Credito\PantallaComiteYDesembolsoViewModel.ConcesionYDesembolso.cs"));
        Assert.DoesNotContain("TryParseUuid(ParroquiaDestinoId", fuente, StringComparison.Ordinal);
    }

    [Fact]
    public void TiposDocumentales_NoContienenValoresFueraDeEsquema()
    {
        var cicloSocio = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Socios\PantallaAdmisionSocioViewModel.cs"));
        Assert.DoesNotContain("\"SOLICITUD_ADMISION\"", cicloSocio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"EVIDENCIA_VINCULO\"", cicloSocio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"RESPALDO_BAJA_SOCIO\"", cicloSocio, StringComparison.Ordinal);
        var bajaSocio = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Socios\PantallaBajaSocioViewModel.cs"));
        Assert.DoesNotContain("\"RESPALDO_BAJA_SOCIO\"", bajaSocio, StringComparison.Ordinal);

        var bloqueos = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Ahorros\PantallaBloqueosCuentaViewModel.cs"));
        Assert.DoesNotContain("\"OFICIO_JUDICIAL\"", bloqueos, StringComparison.Ordinal);
    }

    private static string BuscarRutaArchivo(string relativo)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidato = Path.Combine(dir.FullName, relativo);
            if (File.Exists(candidato))
            {
                return candidato;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativo}' desde '{AppContext.BaseDirectory}'.");
    }

    private sealed class StubHttpHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
