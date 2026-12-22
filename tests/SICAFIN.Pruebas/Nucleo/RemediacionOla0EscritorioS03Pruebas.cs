using System.Net;
using System.Net.Http;
using System.Text;
using SICAFIN.Contratos.Socios;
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

            using var transporte = new TransporteBusquedaRefugiado();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarConsentimientoDeDatos,
                    SICAFIN.Contratos.Comun.CatalogoPermisos.DarDeBajaSocio);
            using var canalBusqueda = sesion.ConstruirCanal();
            using var consultaConsentimiento = sesion.PrepararPantalla(new PantallaConsentimientoViewModel(canalBusqueda));
            consultaConsentimiento.TipoIdentificacionBusqueda = "Refugiado";
            consultaConsentimiento.BusquedaPersona = TransporteBusquedaRefugiado.Documento;
            await consultaConsentimiento.ConsultarCommand.ExecuteAsync(null);
            Assert.Equal(transporte.PersonaId, consultaConsentimiento.PersonaId);
            Assert.Equal(["F"], transporte.TiposBuscados);

            transporte.TiposBuscados.Clear();
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canalBusqueda));
            await baja.Buscador.BuscarTextoAsync(TransporteBusquedaRefugiado.Documento);
            Assert.Equal(transporte.SocioId, baja.BajaSocioId);
            Assert.Equal(["P", "F"], transporte.TiposBuscados);

            transporte.TiposBuscados.Clear();
            using var derechos = sesion.PrepararPantalla(new PantallaDerechosTitularViewModel(canalBusqueda));
            Assert.Contains("Refugiado", derechos.TiposIdentificacionBusqueda);
            derechos.TipoIdentificacionSocioBusqueda = "Refugiado";
            derechos.IdentificacionSocioBusqueda = TransporteBusquedaRefugiado.Documento;
            await derechos.BuscarSocioCommand.ExecuteAsync(null);
            Assert.Equal(transporte.SocioId, derechos.SocioId);
            Assert.Equal(["F"], transporte.TiposBuscados);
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
            using var socios = new PantallaAdmisionSocioViewModel(canal);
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

            var sociosAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Socios\PantallaAdmisionSocio.axaml"));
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
        Assert.Contains("await GuardarArchivoConResultadoAsync(", vmSrc, StringComparison.Ordinal);
        Assert.DoesNotContain("_ = GuardarArchivo", vmSrc, StringComparison.Ordinal);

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
        Assert.Contains("Command=\"{Binding AbrirVistaPreviaCommand}\"", reportesAxaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding ImprimirVistaPreviaCommand}\"", reportesAxaml, StringComparison.Ordinal);

        var cobranzaAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Cobranza\PantallaCobranzaYPrecancelacion.axaml"));
        var moduloMora = ExtraerBloque(cobranzaAxaml, "<TabItem Header=\"Mora y cobranza\"", "</TabItem>");
        Assert.DoesNotContain("IsEnabled=\"{Binding PuedeEditar}\"", moduloMora, StringComparison.Ordinal);

        var conciliacionAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\Tesoreria\PantallaConciliacionBancaria.axaml"));
        var idxConsultaConc = conciliacionAxaml.IndexOf("Consultar conciliación registrada", StringComparison.Ordinal);
        Assert.True(idxConsultaConc > 0);
        var bloqueAntesConsulta = conciliacionAxaml[conciliacionAxaml.IndexOf("<TabItem Header=\"Conciliación bancaria\"", StringComparison.Ordinal)..idxConsultaConc];
        Assert.DoesNotContain("<StackPanel Margin=\"0,12,0,0\" Spacing=\"16\" IsEnabled=\"{Binding PuedeEditar}\">", bloqueAntesConsulta, StringComparison.Ordinal);

        var incidentesAxaml = File.ReadAllText(BuscarRutaArchivo(@"src\SICAFIN.Escritorio\Pantallas\ProteccionDatos\PantallaIncidentesSeguridad.axaml"));
        Assert.DoesNotContain("<TabControl", incidentesAxaml, StringComparison.Ordinal);
        var bloqueFiltrosInc = ExtraerBloque(incidentesAxaml, "<Border x:Name=\"FiltrosIncidentes\"", "</Border>");
        Assert.DoesNotContain("PuedeEditar", bloqueFiltrosInc, StringComparison.Ordinal);
        Assert.DoesNotContain("PuedeEscribir", bloqueFiltrosInc, StringComparison.Ordinal);
        var bloqueTablaInc = ExtraerBloque(incidentesAxaml, "<Border x:Name=\"ResultadoConsulta\"", "<tablas:TablaEstandar.Filas>");
        Assert.DoesNotContain("PuedeEditar", bloqueTablaInc, StringComparison.Ordinal);
        Assert.DoesNotContain("PuedeEscribir", bloqueTablaInc, StringComparison.Ordinal);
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

    private sealed class TransporteBusquedaRefugiado : HttpMessageHandler
    {
        internal const string Documento = "REF-2026-001";
        internal string PersonaId { get; } = Guid.CreateVersion7().ToString("D");
        internal string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        internal List<string> TiposBuscados { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new ListarPadronSociosRespuesta { Exito = true });
            }

            if (ruta.EndsWith("/ConsultarConsentimientos", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarConsentimientosRespuesta { Exito = true });
            }

            Assert.EndsWith("/BuscarPersona", ruta, StringComparison.Ordinal);
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var solicitud = BuscarPersonaSolicitud.Parser.ParseFrom(bytes[5..]);
            Assert.Equal(Documento, solicitud.Identificacion);
            TiposBuscados.Add(solicitud.TipoIdentificacion);

            return ContratosGrpcPrueba.Enmarcar(new BuscarPersonaRespuesta
            {
                Exito = true,
                Encontrada = solicitud.TipoIdentificacion == "F",
                Persona = solicitud.TipoIdentificacion == "F"
                    ? new PersonaResumen
                    {
                        PersonaId = PersonaId,
                        SocioId = SocioId,
                        Identificacion = Documento,
                        Nombres = "Ana",
                        Apellidos = "Paz",
                        EstadoSocio = "ACTIVO",
                    }
                    : null,
            });
        }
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
