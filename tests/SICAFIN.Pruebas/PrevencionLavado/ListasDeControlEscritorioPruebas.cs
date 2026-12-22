using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Historia", "SCRUM-89")]
[Trait("Categoria", "Escritorio")]
public sealed class ListasDeControlEscritorioPruebas
{
    private const string Permiso = "d11.mantener_listas_factores_y_senales_de_alerta";

    [Theory]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, false, false)]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, true, false)]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, false, true)]
    [InlineData("OFICIAL_CUMPLIMIENTO", false, false, false)]
    [InlineData("ADMINISTRADOR_SISTEMA", true, false, false)]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    public Task Listas_RespetaAccesoYCapturaLaVersionSinReenviar(string rol, bool permiso, bool directa, bool comprobanteInvalido) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte(rol, permiso) { Directa = directa, ComprobanteInvalido = comprobanteInvalido };
            using var composicion = new Composicion(transporte);
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "cumplimiento.prueba";
            acceso.Contrasenia = "ClaveSintetica";
            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            Assert.True(modelo.EstaAutenticado);
            var pantallas = modelo.PantallasAdminSistema.Where(p => p.Titulo == "Listas de control");
            if (rol != "OFICIAL_CUMPLIMIENTO" || !permiso)
            {
                Assert.Empty(pantallas);
                Assert.Equal(0, transporte.Altas);
                return;
            }

            var pantalla = Assert.Single(pantallas);
            Assert.DoesNotContain(pantalla, modelo.PantallasBarraLateral);
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<PantallaListasControlViewModel>(pantalla).AbrirModalRegistroCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var fuente = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), x => x.Name == "FuenteLista");
                var fecha = Assert.Single(ventana.GetVisualDescendants().OfType<CampoFecha>(), x => x.Name == "VersionLista");
                var guardar = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), x => x.Name == "RegistrarLista");
                var comando = Assert.IsAssignableFrom<IAsyncRelayCommand>(guardar.Command);
                fuente.Text = " Fuente sintética ";
                await comando.ExecuteAsync(null);
                Assert.Equal(0, transporte.Altas);
                fecha.SelectedDate = new DateTime(2026, 11, 30);
                await comando.ExecuteAsync(null);
                Assert.Equal(1, transporte.Altas);
                Assert.Equal("Fuente sintética", transporte.Fuente);
                Assert.Equal("2026-11-30", transporte.Fecha);
                if (directa)
                {
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Equal(0, transporte.Consultas);
                    Assert.Null(fuente.Text);
                    Assert.Null(fecha.SelectedDate);
                    Assert.DoesNotContain(transporte.ListaId, Assert.IsAssignableFrom<PantallaEscrituraViewModel>(pantalla).Mensaje, StringComparison.Ordinal);
                    return;
                }

                Assert.True(modelo.PuedeVerificarCaptura);
                if (comprobanteInvalido)
                {
                    Assert.Equal("Verificación pendiente", Assert.IsAssignableFrom<PantallaEscrituraViewModel>(pantalla).Mensaje);
                    Assert.False(guardar.IsEffectivelyEnabled);
                }

                transporte.Confirmar = true;
                transporte.Tabla = "pla_factor_riesgo";
                await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                Assert.True(modelo.PuedeVerificarCaptura);
                transporte.Tabla = "pla_lista_control";
                await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                Assert.False(modelo.PuedeVerificarCaptura);
                Assert.Equal(1, transporte.Altas);
                var vista = Assert.IsAssignableFrom<PantallaEscrituraViewModel>(pantalla);
                Assert.DoesNotContain(transporte.ListaId, vista.Mensaje, StringComparison.Ordinal);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public Task Factores_RegistraSoloElFactorConPesoEnteroYVersionCero(bool perderRespuesta) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("OFICIAL_CUMPLIMIENTO", true) { Factor = true, PerderFactor = perderRespuesta };
            using var composicion = new Composicion(transporte);
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "cumplimiento.prueba";
            acceso.Contrasenia = "ClaveSintetica";
            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            var pantalla = Assert.Single(modelo.PantallasAdminSistema, p => p.Titulo == "Factores de riesgo");
            Assert.DoesNotContain(pantalla, modelo.PantallasBarraLateral);
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<PantallaFactoresRiesgoViewModel>(pantalla).AbrirModalRegistroCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                T Control<T>(string nombre) where T : Avalonia.Controls.Control =>
                    Assert.Single(ventana.GetVisualDescendants().OfType<T>(), x => x.Name == nombre);
                var dimension = Control<ComboBox>("DimensionFactor");
                var descripcion = Control<TextBox>("DescripcionFactor");
                var peso = Control<TextBox>("PesoFactor");
                var version = Control<TextBox>("VersionMetodologia");
                var guardar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Control<Button>("RegistrarFactor").Command);
                dimension.SelectedIndex = 2;
                descripcion.Text = " Factor sintético ";
                version.Text = "0";
                peso.Text = "1,5";
                await guardar.ExecuteAsync(null);
                Assert.Equal(0, transporte.Altas);
                peso.Text = "1000000000";
                await guardar.ExecuteAsync(null);
                Assert.Equal(0, transporte.Altas);
                peso.Text = "999999999";
                await guardar.ExecuteAsync(null);
                if (perderRespuesta)
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.Confirmar = true;
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.Tabla = "pla_factor_riesgo";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                }
                Assert.Equal(1, transporte.Altas);
                Assert.Equal(perderRespuesta ? 3 : 0, transporte.Consultas);
                Assert.False(modelo.PuedeVerificarCaptura);
                Assert.DoesNotContain(transporte.ListaId, Assert.IsAssignableFrom<PantallaEscrituraViewModel>(pantalla).Mensaje, StringComparison.Ordinal);
                Assert.Null(descripcion.Text);
                Assert.Null(peso.Text);
                Assert.Null(version.Text);
                Assert.Null(dimension.SelectedItem);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, false, false)]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, false, true)]
    [InlineData("OFICIAL_CUMPLIMIENTO", true, true, false)]
    [InlineData("OFICIAL_CUMPLIMIENTO", false, false, false)]
    [InlineData("ADMINISTRADOR_SISTEMA", true, false, false)]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    public Task Senales_RegistraOConservaCaptura(string rol, bool permiso, bool duplicada, bool perderRespuesta) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte(rol, permiso) { Senal = true, Duplicada = duplicada, PerderSenal = perderRespuesta };
            using var composicion = new Composicion(transporte);
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "cumplimiento.prueba";
            acceso.Contrasenia = "ClaveSintetica";
            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            Assert.True(modelo.EstaAutenticado);
            var opciones = modelo.PantallasAdminSistema.Where(p => p.Titulo == "Señales de alerta").ToArray();
            if (rol != "OFICIAL_CUMPLIMIENTO" || !permiso)
            {
                Assert.Empty(opciones);
                return;
            }

            var pantalla = Assert.Single(opciones);
            Assert.DoesNotContain(pantalla, modelo.PantallasBarraLateral);
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<PantallaSenalesAlertaViewModel>(pantalla).AbrirModalRegistroCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                T Buscar<T>(string nombre) where T : Control =>
                    Assert.Single(ventana.GetVisualDescendants().OfType<T>(), x => x.Name == nombre);
                var codigo = Buscar<TextBox>("CodigoSenal");
                var descripcion = Buscar<TextBox>("DescripcionSenal");
                var tipologia = Buscar<TextBox>("TipologiaSenal");
                var guardar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Buscar<Button>("RegistrarSenal").Command);
                codigo.Text = " OBS-1 ";
                descripcion.Text = " Descripción sintética ";
                tipologia.Text = " ";
                await guardar.ExecuteAsync(null);
                Assert.Equal(0, transporte.Altas);

                tipologia.Text = " Tipología sintética ";
                await guardar.ExecuteAsync(null);
                Assert.Equal(1, transporte.Altas);
                if (perderRespuesta)
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.Confirmar = true;
                    transporte.Tabla = "pla_factor_riesgo";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.Tabla = "pla_senal_alerta";
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.Equal(1, transporte.Altas);
                }
                Assert.Equal(perderRespuesta ? 3 : 0, transporte.Consultas);
                Assert.False(modelo.PuedeVerificarCaptura);
                var vista = Assert.IsAssignableFrom<PantallaEscrituraViewModel>(pantalla);
                if (duplicada)
                {
                    Assert.Equal("Ya existe una señal de alerta con ese código.", vista.Mensaje);
                    Assert.Equal(" OBS-1 ", codigo.Text);
                    Assert.Equal(" Descripción sintética ", descripcion.Text);
                    Assert.Equal(" Tipología sintética ", tipologia.Text);
                }
                else
                {
                    Assert.DoesNotContain(transporte.ListaId, vista.Mensaje, StringComparison.Ordinal);
                    Assert.Null(codigo.Text);
                    Assert.Null(descripcion.Text);
                    Assert.Null(tipologia.Text);
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        private string? _comando;
        public int Altas { get; private set; }
        public int Consultas { get; private set; }
        public bool Factor { get; init; }
        public bool Senal { get; init; }
        public bool PerderSenal { get; init; }
        public bool Duplicada { get; init; }
        public bool PerderFactor { get; init; }
        public bool Directa { get; init; }
        public bool ComprobanteInvalido { get; init; }
        public string Fuente { get; private set; } = string.Empty;
        public string Fecha { get; private set; } = string.Empty;
        public bool Confirmar { get; set; }
        public string Tabla { get; set; } = "pla_lista_control";
        public string ListaId { get; } = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var acceso = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true), ("token_sesion", "token-sintetico"),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")));
                ((IList)Campo(acceso, "roles")!).Add(rol);
                if (permiso)
                {
                    ((IList)Campo(acceso, "permisos")!).Add(Permiso);
                }

                ContratosGrpcPrueba.AplicarCapacidades(acceso);
                return Grpc(acceso);
            }

            Assert.Equal("token-sintetico", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (metodo == "MantenerElementoDeLavado")
            {
                var solicitud = Mensaje("PrevencionLavado.MantenerElementoDeLavadoSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
                _comando = (string)Campo((IMessage)Campo(solicitud, "comando_id")!, "valor")!;
                Assert.Equal(7, Guid.Parse(_comando).Version);
                if (Senal)
                {
                    Assert.Null(Campo(solicitud, "lista_control"));
                    Assert.Null(Campo(solicitud, "factor_riesgo"));
                    var senal = Assert.IsAssignableFrom<IMessage>(Campo(solicitud, "senal_alerta"));
                    Assert.Equal("OBS-1", Campo(senal, "codigo"));
                    Assert.Equal("Descripción sintética", Campo(senal, "descripcion"));
                    Assert.Equal("Tipología sintética", Campo(senal, "tipologia"));
                    Altas++;
                    if (PerderSenal)
                    {
                        return Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta"), "2");
                    }

                    return Duplicada
                        ? Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta", ("error", Mensaje("Comun.Error",
                            ("codigo", "E-PLA-SENAL-DUPLICADA"), ("mensaje", "Ya existe una señal de alerta con ese código.")))))
                        : Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta", ("exito", true), ("elemento_id", ListaId)));
                }

                if (Factor)
                {
                    Assert.Null(Campo(solicitud, "lista_control"));
                    Assert.Null(Campo(solicitud, "senal_alerta"));
                    var factor = Assert.IsAssignableFrom<IMessage>(Campo(solicitud, "factor_riesgo"));
                    Assert.Equal(3, Convert.ToInt32(Campo(factor, "dimension"), System.Globalization.CultureInfo.InvariantCulture));
                    Assert.Equal("Factor sintético", Campo(factor, "descripcion"));
                    Assert.Equal(0, Campo(factor, "metodologia_version"));
                    Assert.Equal(999_999_999L, Campo(Assert.IsAssignableFrom<IMessage>(Campo(factor, "peso")), "millonesimas"));
                    Altas++;
                    return PerderFactor
                        ? Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta"), "2")
                        : Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta", ("exito", true), ("elemento_id", ListaId)));
                }
                Assert.Null(Campo(solicitud, "factor_riesgo"));
                Assert.Null(Campo(solicitud, "senal_alerta"));
                var lista = Assert.IsAssignableFrom<IMessage>(Campo(solicitud, "lista_control"));
                Fuente = (string)Campo(lista, "fuente")!;
                Fecha = (string)Campo(lista, "fecha_version")!;
                Altas++;
                if (ComprobanteInvalido)
                {
                    return Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta", ("exito", true)));
                }

                return Directa
                    ? Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta", ("exito", true), ("elemento_id", ListaId)))
                    : Grpc(Mensaje("PrevencionLavado.MantenerElementoDeLavadoRespuesta"), "2");
            }

            Assert.Equal("ConsultarEstadoComando", metodo);
            Consultas++;
            var consulta = Mensaje("Comun.ConsultaEstadoComandoSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            Assert.Equal(_comando, Campo((IMessage)Campo(consulta, "comando_id")!, "valor"));
            var json = System.Text.Json.JsonSerializer.Serialize(new { elementoId = ListaId, huella = new string('a', 64) });
            return Grpc(Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", Confirmar),
                ("operacion", "D11.MantenerElementoDeLavado"), ("entidad_tabla", Tabla),
                ("registro_id", ListaId), ("resultado_json", json)));
        }
    }

    private static object? Campo(IMessage mensaje, string campo) => mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static IMessage Mensaje(string tipo, params (string Campo, object Valor)[] valores)
    {
        var ensamblado = Assembly.Load("SICAFIN.Contratos");
        var mensaje = (IMessage)Activator.CreateInstance(ensamblado.GetType($"SICAFIN.Contratos.{tipo}", throwOnError: true)!)!;
        foreach (var (campo, valor) in valores)
        {
            mensaje.Descriptor.FindFieldByName(campo).Accessor.SetValue(mensaje, valor);
        }
        return mensaje;
    }

    private static HttpResponseMessage Grpc(IMessage mensaje, string estado = "0")
    {
        var bytes = new byte[5 + mensaje.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), bytes.Length - 5);
        mensaje.ToByteArray().CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(estado == "0" ? bytes : []),
        };
        respuesta.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", estado);
        return respuesta;
    }
}
