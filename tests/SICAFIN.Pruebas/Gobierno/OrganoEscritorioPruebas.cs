using System.Buffers.Binary;
using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Gobierno;

[Trait("Historia", "SCRUM-43")]
[Trait("Categoria", "Escritorio")]
public sealed class OrganoEscritorioPruebas
{
    [Theory]
    [InlineData("SECRETARIO", true, false, true)]
    [InlineData("SECRETARIO", false, false, false)]
    [InlineData("ADMINISTRADOR_SISTEMA", true, false, false)]
    [InlineData("SECRETARIO", true, true, false)]
    public Task Organo_MenuExigeSecretarioConPermisoYExcluyeAuditor(string rol, bool permiso, bool auditor, bool visible) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso, auditor));
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            Assert.Equal(visible, modelo.PantallasMenuInstitucion.Any(p => p.Titulo == "Registrar órgano"));
            Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p.Titulo == "Registrar órgano");
            Assert.Equal(visible, modelo.PantallasMenuInstitucion.Any(p => p.Titulo == "Registrar sesión"));
            Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p.Titulo == "Registrar sesión");
        });

    [Theory]
    [InlineData("directo")]
    [InlineData("perdido")]
    [InlineData("fecha")]
    [InlineData("incompleto")]
    [Trait("Criterio", "SCRUM-43/CA-11")]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    public Task Organo_RegistraSoloLosCamposDelServicioYConservaLaCapturaSiNoConfirma(string escenario) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true, false) { Escenario = escenario };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.IsAssignableFrom<PantallaEscrituraViewModel>(
                Assert.Single(modelo.PantallasMenuInstitucion, p => p.Titulo == "Registrar órgano"));
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var abrir = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "AbrirRegistroOrgano");
                abrir.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var modal = Assert.Single(ventana.GetVisualDescendants().OfType<CapaDialogo>(), c => c.Name == "PanelFormularioFlotante");
                Assert.True(modal.IsVisible);
                var tipo = Assert.Single(ventana.GetVisualDescendants().OfType<ComboBox>(), c => c.Name == "TipoOrgano");
                var modalidad = Assert.Single(ventana.GetVisualDescendants().OfType<ComboBox>(), c => c.Name == "ModalidadOrgano");
                var unipersonal = Assert.Single(ventana.GetVisualDescendants().OfType<CheckBox>(), c => c.Name == "OrganoUnipersonal");
                var boton = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), b => b.Name == "BotonAceptar");
                var guardar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);
                Assert.Equal(6, tipo.ItemCount);
                Assert.Equal(2, modalidad.ItemCount);

                tipo.SelectedIndex = 2;
                Assert.True(unipersonal.IsEffectivelyEnabled);
                unipersonal.IsChecked = true;
                tipo.SelectedIndex = 0;
                Assert.False(unipersonal.IsEffectivelyEnabled);
                Assert.False(unipersonal.IsChecked);
                tipo.SelectedIndex = 2;
                unipersonal.IsChecked = true;
                await guardar.ExecuteAsync(null);
                Assert.Empty(transporte.Altas);
                modalidad.SelectedIndex = 1;
                await guardar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var alta = Assert.Single(transporte.Altas);
                Assert.Equal(3, EnumNumero(alta, "tipo"));
                Assert.Equal(2, EnumNumero(alta, "modalidad_asamblea"));
                Assert.True(Campo<bool>(alta, "es_unipersonal"));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(alta, "comando_id"), "valor")).Version);

                if (escenario is "fecha" or "incompleto")
                {
                    Assert.Equal(escenario == "fecha"
                        ? "No existe una fecha operativa abierta para registrar actuaciones de gobierno."
                        : "El servicio no devolvió un comprobante válido para este órgano.", pantalla.Mensaje);
                    Assert.Equal(2, tipo.SelectedIndex);
                    Assert.True(boton.IsEffectivelyEnabled);
                    return;
                }

                if (escenario == "perdido")
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.False(boton.IsEffectivelyEnabled);
                    Assert.Equal(2, tipo.SelectedIndex);
                    transporte.OperacionConfirmada = "REGISTRAR_SESION";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.DoesNotContain(transporte.OrganoId, pantalla.Mensaje ?? string.Empty, StringComparison.Ordinal);
                    transporte.OperacionConfirmada = "REGISTRAR_ORGANO";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Single(transporte.Altas);
                }

                Assert.Contains(transporte.OrganoId[..8], pantalla.Mensaje, StringComparison.Ordinal);
                Assert.DoesNotContain(transporte.OrganoId, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.Equal(-1, tipo.SelectedIndex);
                Assert.False(pantalla.MostrarFormularioFlotante);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData("con_quorum")]
    [InlineData("sin_quorum")]
    [InlineData("perdida")]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    public Task Sesion_FormularioEnviaHorasUtcYPresentaSoloElQuorumConfirmado(string escenario) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true, false) { Escenario = escenario };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.IsAssignableFrom<PantallaEscrituraViewModel>(
                Assert.Single(modelo.PantallasMenuInstitucion, p => p.Titulo == "Registrar sesión"));
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                T CampoVista<T>(string nombre) where T : Control =>
                    Assert.Single(ventana.GetVisualDescendants().OfType<T>(), c => c.Name == nombre);

                CampoVista<Button>("AbrirRegistrarSesion").Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<PantallaRegistroSesionViewModel>(pantalla).OrganosDisponibles.Add(new OpcionOrganoConsultado(transporte.OrganoId, "Órgano de prueba"));
                CampoVista<ComboBox>("SelectorOrganosRegistrados").SelectedIndex = 0;
                CampoVista<ComboBox>("ClaseSesion").SelectedIndex = 0;
                CampoVista<ComboBox>("ModalidadSesion").SelectedIndex = 1;
                CampoVista<ComboBox>("ConvocatoriaSesion").SelectedIndex = 1;
                CampoVista<TextBox>("HabilitadosSesion").Text = "5";
                CampoVista<TextBox>("PresentesSesion").Text = "6";
                CampoVista<ComboBox>("DesfaseSesion").SelectedIndex = 0;
                CampoVista<CampoFecha>("FechaInicioSesion").SelectedDate = new DateTime(2026, 11, 27);
                CampoVista<TextBox>("HoraInicioSesion").Text = "23:30";
                var boton = CampoVista<Button>("GuardarSesion");
                var guardar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);
                await guardar.ExecuteAsync(null);
                Assert.Empty(transporte.Sesiones);
                Assert.Contains("presentes", pantalla.Mensaje, StringComparison.OrdinalIgnoreCase);

                CampoVista<TextBox>("PresentesSesion").Text = escenario == "sin_quorum" ? "1" : "3";
                if (escenario != "sin_quorum")
                {
                    CampoVista<CheckBox>("RegistrarFinSesion").IsChecked = true;
                    CampoVista<CampoFecha>("FechaFinSesion").SelectedDate = new DateTime(2026, 11, 27);
                    CampoVista<TextBox>("HoraFinSesion").Text = "23:20";
                    await guardar.ExecuteAsync(null);
                    Assert.Empty(transporte.Sesiones);
                    Assert.Contains("cierre", pantalla.Mensaje, StringComparison.OrdinalIgnoreCase);
                    CampoVista<CampoFecha>("FechaFinSesion").SelectedDate = new DateTime(2026, 11, 28);
                    CampoVista<TextBox>("HoraFinSesion").Text = "00:20";
                }
                await guardar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var alta = Assert.Single(transporte.Sesiones);
                Assert.Equal(transporte.OrganoId, Campo<string>(alta, "organo_id"));
                Assert.Equal(1, EnumNumero(alta, "clase"));
                Assert.Equal(2, EnumNumero(alta, "modalidad"));
                Assert.Equal("2026-11-28T04:30:00Z", Campo<string>(alta, "inicio_utc"));
                Assert.Equal(escenario == "sin_quorum" ? string.Empty : "2026-11-28T05:20:00Z", Campo<string>(alta, "fin_utc"));
                Assert.Equal(2, Campo<int>(alta, "convocatoria_numero"));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(alta, "comando_id"), "valor")).Version);

                if (escenario == "perdida")
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.False(boton.IsEffectivelyEnabled);
                    transporte.OperacionConfirmada = "REGISTRAR_SESION";
                    transporte.JsonSesion = "{}";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.DoesNotContain(transporte.SesionId, pantalla.Mensaje ?? string.Empty, StringComparison.Ordinal);

                    transporte.JsonSesion = JsonSerializer.Serialize(new
                    {
                        sesionId = transporte.SesionId,
                        organoId = transporte.OrganoId,
                        clase = "ORDINARIA",
                        modalidad = "VIRTUAL",
                        inicioUtc = "2026-11-28T04:30:00+00:00",
                        finUtc = "2026-11-28T05:20:00+00:00",
                        sociosHabilitados = 5,
                        presentes = 3,
                        quorum = true,
                        convocatoriaNumero = 2,
                    });
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Single(transporte.Sesiones);
                }

                Assert.Contains(transporte.SesionId, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.Contains(escenario == "sin_quorum" ? "sin quórum" : "con quórum", pantalla.Mensaje, StringComparison.Ordinal);
                Assert.Empty(transporte.Altas);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task EntrarAsync(Composicion composicion)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(composicion.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "secretario.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(composicion.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class Transporte(string rol, bool permiso, bool auditor) : HttpMessageHandler
    {
        public string OrganoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SesionId { get; } = Guid.CreateVersion7().ToString("D");
        public List<IMessage> Altas { get; } = [];
        public List<IMessage> Sesiones { get; } = [];
        public string Escenario { get; init; } = "directo";
        public string? OperacionConfirmada { get; set; }
        public string? JsonSesion { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var sesion = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true), ("token_sesion", "sesion-sintetica"),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")));
                Campo<IList>(sesion, "roles").Add(rol);
                if (auditor)
                {
                    Campo<IList>(sesion, "roles").Add("AUDITOR");
                }
                if (permiso)
                {
                    Campo<IList>(sesion, "permisos").Add("d4.registrar_sesion_y_resoluciones");
                }
                ContratosGrpcPrueba.AplicarCapacidades(sesion);
                return Responder(sesion);
            }

            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (metodo == "RegistrarOrgano")
            {
                Assert.Equal("/sicafin.gobierno.v1.ServicioGobierno/RegistrarOrgano", request.RequestUri.AbsolutePath);
                var solicitud = Mensaje("Gobierno.RegistrarOrganoSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                Altas.Add(solicitud);
                if (Escenario == "fecha")
                {
                    return Responder(Mensaje("Gobierno.RegistrarOrganoRespuesta", ("error", Mensaje("Comun.Error",
                        ("codigo", "E-OP-FECHA-NO-ABIERTA"),
                        ("mensaje", "No existe una fecha operativa abierta para registrar actuaciones de gobierno.")))));
                }
                var organo = Mensaje("Gobierno.OrganoRegistradoContrato", ("organo_id", Escenario == "incompleto" ? string.Empty : OrganoId),
                    ("tipo", Campo<object>(solicitud, "tipo")), ("modalidad_asamblea", Campo<object>(solicitud, "modalidad_asamblea")),
                    ("es_unipersonal", Campo<bool>(solicitud, "es_unipersonal")));
                return Responder(Mensaje("Gobierno.RegistrarOrganoRespuesta", ("exito", true), ("organo", organo)), Escenario == "perdido" ? "14" : "0");
            }

            if (metodo == "RegistrarSesion")
            {
                Assert.Equal("/sicafin.gobierno.v1.ServicioGobierno/RegistrarSesion", request.RequestUri.AbsolutePath);
                var solicitud = Mensaje("Gobierno.RegistrarSesionSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                Sesiones.Add(solicitud);
                string FechaRespuesta(string campo)
                {
                    var fecha = Campo<string>(solicitud, campo);
                    return fecha.Length == 0 ? string.Empty : DateTimeOffset.Parse(fecha, CultureInfo.InvariantCulture)
                        .ToString("O", CultureInfo.InvariantCulture);
                }
                var sesion = Mensaje("Gobierno.SesionRegistradaContrato", ("sesion_id", SesionId),
                    ("organo_id", Campo<string>(solicitud, "organo_id")), ("clase", Campo<object>(solicitud, "clase")),
                    ("modalidad", Campo<object>(solicitud, "modalidad")), ("inicio_utc", FechaRespuesta("inicio_utc")),
                    ("fin_utc", FechaRespuesta("fin_utc")), ("socios_habilitados", Campo<int>(solicitud, "socios_habilitados")),
                    ("presentes", Campo<int>(solicitud, "presentes")), ("convocatoria_numero", Campo<int>(solicitud, "convocatoria_numero")),
                    ("quorum", Escenario != "sin_quorum"));
                return Responder(Mensaje("Gobierno.RegistrarSesionRespuesta", ("exito", true), ("sesion", sesion)), Escenario == "perdida" ? "14" : "0");
            }

            if (metodo == "ConsultarOrganos")
            {
                return Responder(Mensaje("Gobierno.ConsultarOrganosRespuesta", ("exito", true)));
            }

            if (metodo == "ConsultarSesionesYResoluciones")
            {
                return Responder(Mensaje("Gobierno.ConsultarSesionesYResolucionesRespuesta", ("exito", true)));
            }

            Assert.Equal("ConsultarEstadoComando", metodo);
            var consulta = Mensaje("Comun.ConsultaEstadoComandoSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            if (Sesiones.Count > 0)
            {
                Assert.Equal(Campo<IMessage>(Sesiones[0], "comando_id"), Campo<IMessage>(consulta, "comando_id"));
                return Responder(Mensaje("Comun.ConsultaEstadoComandoRespuesta",
                    ("encontrado", OperacionConfirmada is not null), ("operacion", OperacionConfirmada ?? string.Empty),
                    ("entidad_tabla", "gob_sesion"), ("registro_id", SesionId), ("resultado_json", JsonSesion ?? string.Empty)));
            }
            Assert.Equal(Campo<IMessage>(Altas[0], "comando_id"), Campo<IMessage>(consulta, "comando_id"));
            return Responder(Mensaje("Comun.ConsultaEstadoComandoRespuesta",
                ("encontrado", OperacionConfirmada is not null), ("operacion", OperacionConfirmada ?? string.Empty),
                ("entidad_tabla", "gob_organo"), ("registro_id", OrganoId)));
        }
    }

    private static T Campo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static int EnumNumero(IMessage mensaje, string campo) =>
        Convert.ToInt32(Campo<object>(mensaje, campo), CultureInfo.InvariantCulture);

    private static IMessage Mensaje(string tipo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var mensaje = (IMessage)Activator.CreateInstance(contratos.GetType($"SICAFIN.Contratos.{tipo}", throwOnError: true)!)!;
        foreach (var (campo, valor) in valores)
        {
            mensaje.Descriptor.FindFieldByName(campo).Accessor.SetValue(mensaje, valor);
        }
        return mensaje;
    }

    private static HttpResponseMessage Responder(IMessage mensaje, string estado = "0")
    {
        var bytes = new byte[5 + mensaje.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), bytes.Length - 5);
        mensaje.ToByteArray().CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(estado == "0" ? bytes : []),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", estado);
        return respuesta;
    }
}
