using System.Net;
using System.Net.Http;
using System.Text;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "EscritorioOla0")]
public sealed class RemediacionOla0EscritorioS03Pruebas
{
    [Fact]
    public Task Consentimiento_LimitaArchivoA20MiBYExponeTipoRefugiadoEnBusquedas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var handler = new CountingHttpHandler();
            using var canal = new CanalServicio(handler);
            canal.EstablecerSesion("sesion-s03");

            using var consentimiento = new PantallaConsentimientoViewModel(canal);
            consentimiento.PersonaId = Guid.CreateVersion7().ToString("D");

            // 20 MiB + 1 byte debe ser rechazado por la UI en concordancia con ArchivoDigital.TamanoMaximoActaBytes.
            var exceso = new byte[(20 * 1024 * 1024) + 1];
            await using var stream = new MemoryStream(exceso);
            await consentimiento.CargarArchivoAsync("respaldo-grande.pdf", stream, ct);

            Assert.Equal(string.Empty, consentimiento.NombreArchivo);
            Assert.Contains("20 MiB", consentimiento.Mensaje ?? string.Empty, StringComparison.Ordinal);

            Assert.Contains("Refugiado", consentimiento.TiposIdentificacionBusqueda);
            consentimiento.TipoIdentificacionBusqueda = "Refugiado";
            Assert.Equal("F", ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(consentimiento.TipoIdentificacionBusqueda));

            using var socios = new PantallaSociosViewModel(canal);
            Assert.Contains("Refugiado", socios.TiposIdentificacionBusqueda);
            socios.TipoIdentificacionAdmisionBusqueda = "Refugiado";
            socios.TipoIdentificacionBajaBusqueda = "Refugiado";
            Assert.Equal("F", ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(socios.TipoIdentificacionAdmisionBusqueda));
            Assert.Equal("F", ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(socios.TipoIdentificacionBajaBusqueda));

            using var derechos = new PantallaDerechosTitularViewModel(canal);
            Assert.Contains("Refugiado", derechos.TiposIdentificacionBusqueda);
            derechos.TipoIdentificacionSocioBusqueda = "Refugiado";
            derechos.IdentificacionSocioBusqueda = "REF-2026-001";
            Assert.Equal("F", ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(derechos.TipoIdentificacionSocioBusqueda));

            var derechosSrc = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\ProteccionDatos\PantallaDerechosTitularViewModel.cs"));
            Assert.DoesNotContain("documento.Length is not (10 or 13)", derechosSrc, StringComparison.Ordinal);
        });

    [Fact]
    public Task FormulariosRequeridosPorBackend_ValidanEnVmYMarcanObligatoriosEnAxaml() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var handler = new CountingHttpHandler();
            using var canal = new CanalServicio(handler);
            canal.EstablecerSesion("sesion-s03");
            var actorId = Guid.CreateVersion7();

            // 1. Socios: evidencia de admisión obligatoria
            using var socios = new PantallaSociosViewModel(canal);
            socios.CambiarUsuario(actorId);
            socios.AdmisionPersonaId = Guid.CreateVersion7().ToString("D");
            socios.AdmisionVinculoId = Guid.CreateVersion7().ToString("D");
            socios.AdmisionPoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using (var s = new MemoryStream(Encoding.UTF8.GetBytes("sol")))
            {
                await socios.CargarSolicitudAdmisionAsync("sol.pdf", s, ct);
            }

            await socios.AdmitirSocioCommand.ExecuteAsync(null);
            Assert.Equal(0, handler.Llamadas);
            Assert.Contains("evidencia", socios.Mensaje ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            var sociosAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Socios\PantallaSocios.axaml"));
            Assert.Contains("Adjuntar evidencia *", sociosAxaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Adjuntar evidencia (opcional)", sociosAxaml, StringComparison.Ordinal);

            // 2. Arqueo sorpresivo: testigo obligatorio
            using var sup = new PantallaSupervisionCajaViewModel(canal);
            sup.CambiarUsuario(actorId);
            sup.CajaSorpresivoId = Guid.CreateVersion7().ToString("D");
            sup.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            sup.Denominaciones[0].CantidadTexto = "1";
            await using (var s = new MemoryStream(Encoding.UTF8.GetBytes("acta")))
            {
                await sup.CargarActaSorpresivaAsync("acta.pdf", s, ct);
            }

            await sup.CerrarArqueoSorpresivoCommand.ExecuteAsync(null);
            Assert.Equal(0, handler.Llamadas);
            Assert.Contains("testigo", sup.Mensaje ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            var supAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\CajaOperativa\PantallaSupervisionCaja.axaml"));
            Assert.Contains("Testigo del arqueo *", supAxaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Testigo del arqueo (opcional)", supAxaml, StringComparison.Ordinal);

            var turnosAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\CajaOperativa\PantallaTurnosCaja.axaml"));
            Assert.DoesNotContain("(si existe diferencia)", turnosAxaml, StringComparison.Ordinal);

            // 3. Órdenes Tesorería: persona beneficiario / entrega y documento soporte en pago obligatorios
            using var ordenes = new PantallaOrdenesTesoreriaViewModel(canal);
            ordenes.CambiarUsuario(actorId);
            ordenes.TurnoPagoId = Guid.CreateVersion7().ToString("D");
            ordenes.BeneficiarioNombre = "Beneficiario Prueba";
            ordenes.ConceptoPago = "Pago servicio";
            ordenes.MontoPagoTexto = "50.00";
            ordenes.RegistrarOrdenPagoCommand.Execute(null);
            Assert.False(ordenes.MostrarConfirmacion);

            ordenes.TurnoIngresoId = Guid.CreateVersion7().ToString("D");
            ordenes.QuienEntregaNombre = "Entrega Prueba";
            ordenes.ConceptoIngreso = "Ingreso vario";
            ordenes.MontoIngresoTexto = "50.00";
            ordenes.RegistrarOrdenIngresoCommand.Execute(null);
            Assert.False(ordenes.MostrarConfirmacion);

            var ordenesAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Tesoreria\PantallaOrdenesTesoreria.axaml"));
            Assert.DoesNotContain("Persona beneficiario (cédula / RUC, opcional)", ordenesAxaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Persona que entrega (cédula / RUC, opcional)", ordenesAxaml, StringComparison.Ordinal);

            // 4. Notas y Asientos: documento soporte obligatorio
            using var notas = new PantallaNotasDebitoCreditoViewModel(canal);
            notas.CambiarUsuario(actorId);
            notas.NumeroCuenta = "AHO-0001";
            notas.MontoTexto = "25.00";
            notas.Motivo = "Reajuste";
            notas.RegistrarNotaCommand.Execute(null);
            Assert.False(notas.MostrarConfirmacion);

            var notasAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Contabilidad\PantallaNotasDebitoCredito.axaml"));
            Assert.DoesNotContain("Documento soporte (opcional)", notasAxaml, StringComparison.Ordinal);

            using var asientos = new PantallaAsientosContablesViewModel(canal);
            asientos.CambiarUsuario(actorId);
            asientos.PeriodoAsientoId = Guid.CreateVersion7().ToString("D");
            asientos.FechaAsiento = "2026-12-01";
            asientos.GlosaAsiento = "Asiento sin soporte";
            asientos.CuentaLineaId = Guid.CreateVersion7().ToString("D");
            asientos.DebeLineaTexto = "10.00";
            asientos.HaberLineaTexto = "0.00";
            asientos.AgregarLineaAsientoCommand.Execute(null);
            asientos.CuentaLineaId = Guid.CreateVersion7().ToString("D");
            asientos.DebeLineaTexto = "0.00";
            asientos.HaberLineaTexto = "10.00";
            asientos.AgregarLineaAsientoCommand.Execute(null);
            await asientos.RegistrarAsientoManualCommand.ExecuteAsync(null);
            Assert.Equal(0, handler.Llamadas);

            var asientosAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Contabilidad\PantallaAsientosContables.axaml"));
            Assert.DoesNotContain("Referencia (opcional)", asientosAxaml, StringComparison.Ordinal);

            // 5. Estructuras reporte: cuenta y filtro obligatorios en regla de cuadre
            using var est = new PantallaEstructurasReporteViewModel(canal);
            est.CambiarUsuario(actorId);
            est.DescripcionRegla = "Regla sin cuenta ni filtro";
            est.AgregarReglaCuadreCommand.Execute(null);
            Assert.Empty(est.ReglasEntrada);

            var estAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Reportes\PantallaEstructurasReporte.axaml"));
            Assert.DoesNotContain("Cuenta contable de la regla (opcional)", estAxaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Filtro (opcional)", estAxaml, StringComparison.Ordinal);

            // 6. Cierres contables: no enviar DirectorioRespaldo no vacío ni exponer TextBox editable que provoque E-OPE-RESPALDO-RUTA
            var cierresAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Contabilidad\PantallaCierresContables.axaml"));
            var cierresVmSrc = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Contabilidad\PantallaCierresContablesViewModel.cs"));
            Assert.DoesNotContain("DirectorioRespaldoPeriodo", cierresAxaml, StringComparison.Ordinal);
            Assert.DoesNotContain("DirectorioRespaldoEjercicio", cierresAxaml, StringComparison.Ordinal);
            Assert.Contains("DirectorioRespaldo = string.Empty", cierresVmSrc, StringComparison.Ordinal);
        });

    [Fact]
    public void HistorialAuditoria_EnlazaArchivosAwaitYEstaEnNavegacionLateralYBarraSuperior()
    {
        var codeBehind = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\AuditoriaInterna\PantallaHistorialAuditoria.axaml.cs"));
        var vmSrc = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\AuditoriaInterna\PantallaHistorialAuditoriaViewModel.cs"));
        Assert.Contains("ConexionArchivos.Enlazar(this)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("await GuardarArchivoAsync(", vmSrc, StringComparison.Ordinal);
        Assert.DoesNotContain("_ = GuardarArchivoAsync(", vmSrc, StringComparison.Ordinal);

        using var handler = new CountingHttpHandler();
        using var canal = new CanalServicio(handler);
        using var histVm = new PantallaHistorialAuditoriaViewModel(canal);
        var catalogo = new CatalogoPantallas([histVm]);
        using var main = new MainWindowViewModel(catalogo, canal)
        {
            Pantallas = [histVm],
            EstaAutenticado = true,
            UsuarioAutenticado = "auditor.prueba",
        };

        var accesosInstitucion = main.ObtenerAccesosSeccion("Institución");
        Assert.Contains(accesosInstitucion, static a => a.Titulo == "Historial de auditoría");
        Assert.Contains(main.ElementosMenuLateral, static e => e.Titulo == "Historial de auditoría");
    }

    [Fact]
    public void ListasEstructuras_BotonesVistaPrevia_Y_PestanasSoloLecturaSinBloqueoPuedeEditar()
    {
        var estructurasAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Reportes\PantallaEstructurasReporte.axaml"));
        Assert.Contains("ItemsSource=\"{Binding CamposEntrada}\"", estructurasAxaml, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding ReglasEntrada}\"", estructurasAxaml, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding ValoresReglaEntrada}\"", estructurasAxaml, StringComparison.Ordinal);
        Assert.DoesNotContain("<TabItem Header=\"Catálogo de estructuras\" IsVisible=\"{Binding PuedeListar}\">\r\n          <StackPanel Margin=\"0,12,0,0\" Spacing=\"16\" IsEnabled=\"{Binding PuedeEditar}\">", estructurasAxaml, StringComparison.Ordinal);

        var reportesAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Reportes\PantallaReportesContables.axaml"));
        Assert.Contains("Command=\"{Binding AbrirStreamingCommand}\"", reportesAxaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding ImprimirStreamingCommand}\"", reportesAxaml, StringComparison.Ordinal);

        var cobranzaAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Cobranza\PantallaCobranzaYPrecancelacion.axaml"));
        var moduloMora = ExtraerBloque(cobranzaAxaml, "<TabItem Header=\"Mora y cobranza\"", "</TabItem>");
        Assert.DoesNotContain("IsEnabled=\"{Binding PuedeEditar}\"", moduloMora, StringComparison.Ordinal);

        var conciliacionAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Tesoreria\PantallaConciliacionBancaria.axaml"));
        var idxConsultaConc = conciliacionAxaml.IndexOf("Consultar conciliación bancaria por identificador", StringComparison.Ordinal);
        Assert.True(idxConsultaConc > 0);
        var bloqueAntesConsulta = conciliacionAxaml[conciliacionAxaml.IndexOf("<TabItem Header=\"Conciliación bancaria\"", StringComparison.Ordinal)..idxConsultaConc];
        Assert.DoesNotContain("<StackPanel Margin=\"0,12,0,0\" Spacing=\"16\" IsEnabled=\"{Binding PuedeEditar}\">", bloqueAntesConsulta, StringComparison.Ordinal);

        var incidentesAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\ProteccionDatos\PantallaIncidentesSeguridad.axaml"));
        var bloqueListaInc = ExtraerBloque(incidentesAxaml, "<TabItem Header=\"Incidentes registrados\">", "</TabItem>");
        Assert.DoesNotContain("PuedeEditar", bloqueListaInc, StringComparison.Ordinal);
    }

    private static string ExtraerBloque(string texto, string inicio, string fin)
    {
        var i = texto.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, $"No se encontró '{inicio}'.");
        var j = texto.IndexOf(fin, i, StringComparison.Ordinal);
        Assert.True(j > i, $"No se encontró '{fin}'.");
        return texto[i..j];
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

    private sealed class CountingHttpHandler : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
