using System.Buffers.Binary;
using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Gobierno;

[Trait("Historia", "SCRUM-43")]
[Trait("Categoria", "Escritorio")]
public sealed class ResolucionEscritorioPruebas
{
    [Theory]
    [InlineData("SECRETARIO", true, false, true)]
    [InlineData("SECRETARIO", false, false, false)]
    [InlineData("ADMINISTRADOR_SISTEMA", true, false, false)]
    [InlineData("SECRETARIO", true, true, false)]
    public Task Resolucion_MenuSoloParaSecretarioConPermisoSinAuditor(string rol, bool permiso, bool auditor, bool visible) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso, auditor));
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            Assert.Equal(visible, modelo.PantallasMenuInstitucion.Any(p => p.Titulo == "Adoptar resolución"));
            Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p.Titulo == "Adoptar resolución");
        });

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-10")]
    public Task Acta_NoReutilizaAdjuntoAlCambiarSesionUOperador() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("SECRETARIO", true, false));
            await EntrarAsync(composicion);
            var captura = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaAdoptarResolucionViewModel>());
            captura.SesionId = Guid.CreateVersion7().ToString("D");
            await CargarAsync(captura, "primera.bin", [1, 2, 3]);
            Assert.Equal("primera.bin", captura.NombreActa);
            captura.ConfirmaActaFirmada = true;
            captura.SesionId = Guid.CreateVersion7().ToString("D");
            Assert.Null(captura.NombreActa);
            Assert.False(captura.ConfirmaActaFirmada);

            using var diferido = new LecturaDiferida();
            var cargar = captura.CargarActaAsync("anterior.bin", diferido, TestContext.Current.CancellationToken);
            await diferido.Iniciada;
            captura.CambiarUsuario(Guid.CreateVersion7());
            captura.SesionId = Guid.CreateVersion7().ToString("D");
            diferido.Continuar();
            await cargar;
            Assert.Null(captura.NombreActa);
            Assert.False(captura.ConfirmaActaFirmada);
        });

    [Fact]
    public Task Acta_NoSeConservaSiElSelectorRespondeTrasDesmontarLaVista() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-gobierno");
            using var vm = new PantallaAdoptarResolucionViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            vm.SesionId = Guid.CreateVersion7().ToString("D");
            var ventana = new Window { Content = new PantallaAdoptarResolucion { DataContext = vm }, Width = 950, Height = 720 };
            var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var respuesta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var ct = TestContext.Current.CancellationToken;
            Task elegir = Task.CompletedTask;
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                vm.ConectarSelector(async (cargar, _) =>
                {
                    inicio.TrySetResult();
                    await respuesta.Task.WaitAsync(ct);
                    using var contenido = new MemoryStream([1, 2, 3]);
                    await cargar("acta-tardia.pdf", contenido, ct);
                });
                elegir = vm.ElegirActaCommand.ExecuteAsync(null);
                await inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                ventana.Content = null;
                Dispatcher.UIThread.RunJobs();
                respuesta.TrySetResult();
                await elegir.WaitAsync(TimeSpan.FromSeconds(5), ct);
            }
            finally
            {
                respuesta.TrySetResult();
                ventana.Close();
                Dispatcher.UIThread.RunJobs();
            }
            Assert.Null(vm.NombreActa);
            Assert.False(vm.ConfirmaActaFirmada);
        });

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-10")]
    public Task Acta_LimiteDeVeinteMebibytesYNombreSinRuta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("SECRETARIO", true, false));
            await EntrarAsync(composicion);
            var captura = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaAdoptarResolucionViewModel>());
            captura.SesionId = Guid.CreateVersion7().ToString("D");
            const int maximo = 20 * 1024 * 1024;
            var bytes = new byte[maximo + 1];
            using var justo = new MemoryStream(bytes, 0, maximo, writable: false);
            await captura.CargarActaAsync("valida.bin", justo, TestContext.Current.CancellationToken);
            Assert.Equal("valida.bin", captura.NombreActa);
            captura.ConfirmaActaFirmada = true;
            using var excedido = new MemoryStream(bytes, writable: false);
            await captura.CargarActaAsync("excedida.bin", excedido, TestContext.Current.CancellationToken);
            Assert.Contains("20 MiB", captura.Mensaje, StringComparison.Ordinal);
            Assert.Null(captura.NombreActa);
            Assert.False(captura.ConfirmaActaFirmada);
            await CargarAsync(captura, "../insegura.bin", [1]);
            Assert.Null(captura.NombreActa);
            Assert.Contains("rutas", captura.Mensaje, StringComparison.Ordinal);
            await CargarAsync(captura, "vacia.bin", []);
            Assert.Null(captura.NombreActa);
            Assert.Contains("vacía", captura.Mensaje, StringComparison.Ordinal);
        });

    [Theory]
    [InlineData("confirmada")]
    [InlineData("perdida")]
    [InlineData("sin_archivo")]
    [InlineData("huella_distinta")]
    [InlineData("reintento")]
    [InlineData("sin_quorum")]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    [Trait("Criterio", "SCRUM-43/CA-10")]
    public Task Resolucion_AdjuntaActaRealSinEfectoYVerificaElMismoComprobante(string escenario) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true, false) { Escenario = escenario };
            var reintento = escenario == "reintento";
            var comprobanteInvalido = escenario is "sin_archivo" or "huella_distinta";
            using var composicion = new Composicion(transporte,
                new OpcionesCanalServicio { MaximoIntentosEscritura = reintento || comprobanteInvalido ? 2 : 1 });
            await EntrarAsync(composicion);
            transporte.TrasPrimerEnvio = () => composicion.Canal.EstablecerSesion("otra-sesion-sintetica");
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.IsAssignableFrom<PantallaEscrituraViewModel>(
                Assert.Single(modelo.PantallasMenuInstitucion, p => p.Titulo == "Adoptar resolución"));
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                T EnVista<T>(string nombre) where T : Control =>
                    Assert.Single(ventana.GetVisualDescendants().OfType<T>(), c => c.Name == nombre);
                EnVista<Button>("AbrirAdoptarResolucion").Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<PantallaAdoptarResolucionViewModel>(pantalla).SesionesDisponibles.Add(new OpcionSesionConsultada(transporte.SesionId, "Sesión de prueba"));
                EnVista<ComboBox>("SelectorSesionesRegistradas").SelectedIndex = 0;
                EnVista<TextBox>("NumeroResolucion").Text = "RES-01";
                EnVista<TextBox>("TextoResolucion").Text = "Registro documental de prueba";
                EnVista<ComboBox>("MateriaResolucion").SelectedIndex = 7;
                EnVista<TextBox>("VotosFavorResolucion").Text = "3";
                EnVista<TextBox>("VotosContraResolucion").Text = "1";
                EnVista<TextBox>("AbstencionesResolucion").Text = "0";
                EnVista<ComboBox>("ClasificacionResolucion").SelectedIndex = 2;
                var politica = EnVista<ComboBox>("PoliticaResolucion");
                politica.ItemsSource = new[]
                {
                    new SICAFIN.Escritorio.Presentacion.OpcionPoliticaRetencion(transporte.PoliticaId, "Política de prueba"),
                };
                politica.SelectedIndex = 0;
                var boton = EnVista<Button>("GuardarResolucion");
                var guardar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);
                await guardar.ExecuteAsync(null);
                Assert.Empty(transporte.Altas);

                var bytes = "acta sintética de pruebas"u8.ToArray();
                await CargarAsync(pantalla, "acta-prueba.bin", bytes);
                await guardar.ExecuteAsync(null);
                Assert.Empty(transporte.Altas);
                var confirmacion = EnVista<CheckBox>("ConfirmacionActa");
                confirmacion.IsChecked = true;
                await guardar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var captura = reintento ? transporte.Altas[0] : Assert.Single(transporte.Altas);
                if (reintento)
                {
                    Assert.Equal(["sesion-prueba", "sesion-prueba"], transporte.TokensAltas);
                    Assert.Equal(captura, transporte.Altas[1]);
                }
                Assert.Equal(0, NumeroEnum(captura, "tipo_efecto"));
                Assert.Null(Valor(captura, "concepto_cargo"));
                Assert.Empty(Campo<string>(captura, "cargo_socio_id"));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(captura, "comando_id"), "valor")).Version);
                var acta = Campo<IMessage>(captura, "acta");
                var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
                Assert.Equal(bytes, Campo<ByteString>(acta, "contenido").ToByteArray());
                Assert.Equal(huella, Campo<string>(acta, "huella_sha256_esperada"));
                Assert.Equal(bytes.Length, Campo<long>(acta, "tamano_bytes_declarado"));
                Assert.Equal(transporte.PoliticaId, Campo<string>(acta, "politica_retencion_id"));
                Assert.Equal(3, NumeroEnum(acta, "clasificacion"));
                Assert.Empty(Campo<string>(acta, "conservar_hasta"));
                Assert.False(Campo<bool>(captura, "voto_dirimente_presidente"));
                Assert.False(Campo<bool>(captura, "voto_secreto"));

                if (escenario == "sin_quorum")
                {
                    Assert.Contains("sin quórum", pantalla.Mensaje, StringComparison.Ordinal);
                    Assert.Equal("RES-01", EnVista<TextBox>("NumeroResolucion").Text);
                    Assert.True(EnVista<CheckBox>("ConfirmacionActa").IsChecked);
                    Assert.Equal(0, transporte.Consultas);
                    return;
                }

                if (escenario == "perdida" || comprobanteInvalido)
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.False(boton.IsEffectivelyEnabled);
                    Assert.Equal(1, transporte.Consultas);
                    Assert.DoesNotContain(transporte.ResolucionId, pantalla.Mensaje ?? string.Empty, StringComparison.Ordinal);
                    Assert.Equal("RES-01", EnVista<TextBox>("NumeroResolucion").Text);
                    Assert.True(EnVista<CheckBox>("ConfirmacionActa").IsChecked);
                    transporte.EstadoJson = transporte.ComprobanteJson(huella, tipoEfecto: 1);
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.DoesNotContain(transporte.ResolucionId, pantalla.Mensaje ?? string.Empty, StringComparison.Ordinal);
                    transporte.EstadoJson = transporte.ComprobanteJson(huella, tipoEfecto: 0);
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Single(transporte.Altas);
                    Assert.Equal(3, transporte.Consultas);
                }
                else
                {
                    Assert.Equal(0, transporte.Consultas);
                }

                Assert.Contains(transporte.ResolucionId, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.Contains(transporte.ArchivoId, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.Contains(huella, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.NotEqual(true, confirmacion.IsChecked);
                Assert.False(pantalla.MostrarFormularioFlotante);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task CargarAsync(PantallaEscrituraViewModel pantalla, string nombre, byte[] datos)
    {
        using var flujo = new MemoryStream(datos, writable: false);
        var metodo = pantalla.GetType().GetMethod("CargarActaAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)metodo.Invoke(pantalla, [nombre, flujo, TestContext.Current.CancellationToken])!;
    }

    private sealed class LecturaDiferida() : MemoryStream([1, 2, 3], writable: false)
    {
        private readonly TaskCompletionSource _iniciada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _continuar = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Iniciada => _iniciada.Task;
        public void Continuar() => _continuar.TrySetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _iniciada.TrySetResult();
            await _continuar.Task.ConfigureAwait(false);
            return await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
    }

    [Fact]
    public Task Resolucion_NoReenviaActaTrasCambioDeOperador() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true, false) { Escenario = "cambio" };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 2 });
            await EntrarAsync(composicion);
            var pantalla = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaAdoptarResolucionViewModel>());
            pantalla.SesionId = transporte.SesionId;
            pantalla.Numero = "RES-CAMBIO";
            pantalla.Texto = "Texto sintético";
            pantalla.Materia = Assert.Single(pantalla.Materias, m => m.Literal == "OTRA");
            pantalla.VotosFavor = "3";
            pantalla.VotosContra = "1";
            pantalla.Abstenciones = "0";
            pantalla.Clasificacion = pantalla.Clasificaciones[^1];
            pantalla.PoliticaId = transporte.PoliticaId;
            await CargarAsync(pantalla, "acta-sintetica.bin", [1, 2, 3]);
            pantalla.ConfirmaActaFirmada = true;

            var envio = pantalla.AdoptarCommand.ExecuteAsync(null);
            await transporte.PrimerEnvio.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try
            {
                composicion.ModeloPrincipal.ManejarErrorSesion("E-SEG-SESION");
                Assert.Null(pantalla.NombreActa);
                Assert.False(pantalla.ConfirmaActaFirmada);
                transporte.Token = "sesion-nueva";
                await EntrarAsync(composicion);
            }
            finally
            {
                transporte.Continuar.TrySetResult();
            }

            await envio.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Single(transporte.Altas);
            Assert.Equal("sesion-prueba", Assert.Single(transporte.TokensAltas));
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
        public string SesionId { get; } = Guid.CreateVersion7().ToString("D");
        public string PoliticaId { get; } = Guid.CreateVersion7().ToString("D");
        public string ResolucionId { get; } = Guid.CreateVersion7().ToString("D");
        public string ArchivoId { get; } = Guid.CreateVersion7().ToString("D");
        public List<IMessage> Altas { get; } = [];
        public List<string> TokensAltas { get; } = [];
        public Action? TrasPrimerEnvio { get; set; }
        public string Token { get; set; } = "sesion-prueba";
        public TaskCompletionSource PrimerEnvio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continuar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Escenario { get; init; } = "confirmada";
        public string? EstadoJson { get; set; }
        public int Consultas { get; private set; }

        public string ComprobanteJson(string huella, int tipoEfecto)
        {
            var captura = Altas[0];
            return JsonSerializer.Serialize(new
            {
                resolucionId = ResolucionId,
                sesionId = SesionId,
                archivoId = ArchivoId,
                numero = Campo<string>(captura, "numero"),
                materia = "OTRA",
                texto = Campo<string>(captura, "texto"),
                votosFavor = 3,
                votosContra = 1,
                abstenciones = 0,
                votoSecreto = false,
                votoDirimentePresidente = false,
                huellaActaSha256 = huella,
                tamanoActaBytes = Campo<long>(Campo<IMessage>(captura, "acta"), "tamano_bytes_declarado"),
                tipoEfecto,
                conceptoCargoId = (string?)null,
                cargoSocioCondonadoId = (string?)null,
            });
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var sesion = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true), ("token_sesion", Token),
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

            var token = Assert.Single(request.Headers.GetValues("sicafin-sesion"));
            if (Escenario is not ("reintento" or "cambio"))
            {
                Assert.Equal("sesion-prueba", token);
            }
            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (metodo == "AdoptarResolucion")
            {
                var solicitud = Mensaje("Gobierno.AdoptarResolucionSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                Altas.Add(solicitud);
                TokensAltas.Add(token);
                if (Escenario == "cambio" && Altas.Count == 1)
                {
                    PrimerEnvio.TrySetResult();
                    await Continuar.Task;
                    return Responder(Mensaje("Gobierno.AdoptarResolucionRespuesta"), "14");
                }

                if (Escenario == "reintento" && Altas.Count == 1)
                {
                    TrasPrimerEnvio?.Invoke();
                    return Responder(Mensaje("Gobierno.AdoptarResolucionRespuesta"), "14");
                }
                if (Escenario == "sin_quorum")
                {
                    return Responder(Mensaje("Gobierno.AdoptarResolucionRespuesta", ("error", Mensaje("Comun.Error",
                        ("codigo", "E-GOB-SIN-QUORUM"), ("mensaje", "No se pueden adoptar resoluciones en una sesión registrada sin quórum reglamentario.")))));
                }
                var acta = Campo<IMessage>(solicitud, "acta");
                var recibo = Mensaje("Gobierno.ResolucionAdoptadaContrato", ("resolucion_id", ResolucionId),
                    ("archivo_id", Escenario == "sin_archivo" ? string.Empty : ArchivoId),
                    ("sesion_id", SesionId), ("numero", Campo<string>(solicitud, "numero")), ("materia", Campo<object>(solicitud, "materia")),
                    ("texto", Campo<string>(solicitud, "texto")), ("votos_favor", 3), ("votos_contra", 1),
                    ("huella_acta_sha256", Escenario == "huella_distinta" ? new string('0', 64) : Campo<string>(acta, "huella_sha256_esperada")),
                    ("tamano_acta_bytes", Campo<long>(acta, "tamano_bytes_declarado")));
                return Responder(Mensaje("Gobierno.AdoptarResolucionRespuesta", ("exito", true), ("resolucion", recibo)), Escenario == "perdida" ? "14" : "0");
            }

            if (metodo == "ListarCatalogosExternos")
            {
                return Responder(Mensaje("ControlAcceso.ListarCatalogosExternosRespuesta", ("exito", true)));
            }

            if (metodo == "ConsultarSesionesYResoluciones")
            {
                return Responder(Mensaje("Gobierno.ConsultarSesionesYResolucionesRespuesta", ("exito", true)));
            }

            Assert.Equal("ConsultarEstadoComando", metodo);
            Consultas++;
            var consulta = Mensaje("Comun.ConsultaEstadoComandoSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            Assert.Equal(Campo<IMessage>(Altas[0], "comando_id"), Campo<IMessage>(consulta, "comando_id"));
            return Responder(Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", EstadoJson is not null),
                ("operacion", "ADOPTAR_RESOLUCION"), ("entidad_tabla", "gob_resolucion_organo"),
                ("registro_id", ResolucionId), ("resultado_json", EstadoJson ?? string.Empty)));
        }
    }

    private static object? Valor(IMessage mensaje, string campo) => mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);
    private static T Campo<T>(IMessage mensaje, string campo) => (T)Valor(mensaje, campo)!;
    private static int NumeroEnum(IMessage mensaje, string campo) => Convert.ToInt32(Valor(mensaje, campo), CultureInfo.InvariantCulture);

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
