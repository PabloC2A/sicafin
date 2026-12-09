using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Dapper;
using Grpc.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D13;

[Collection(D3.ColeccionAccesoEscritorioConServidor.Nombre)]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-31")]
public sealed class ServicioIniciarSesionPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";

    public sealed class PantallaAutorizadaPrueba : IPantalla
    {
        public string Titulo => "Operación de prueba permitida";

        public string Modulo => "PruebasD13";

        public IReadOnlyList<string> Permisos => ["d1.abrir_turno"];
    }

    public sealed class PantallaRestringidaPrueba : IPantalla
    {
        public string Titulo => "Administración restringida de prueba";

        public string Modulo => "PruebasD13";

        public IReadOnlyList<string> Permisos => ["d13.administrar_usuarios"];
    }

    [Theory]
    [InlineData(51, 8)]
    [InlineData(8, 257)]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_RechazaCredencialesQueSuperanElLimiteDeAlta(int longitudNombre, int longitudClave)
    {
        var servicio = CrearServicioIniciarSesion(TimeProvider.System, 5);
        var resultado = await servicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), new string('a', longitudNombre), new string('a', longitudClave), "", "estacion"), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CREDENCIALES", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_UsuarioInexistente_VerificaUnHashFicticio()
    {
        var traza = new List<string>();
        var fabrica = CrearFabricaSinCifrado();
        var reloj = TimeProvider.System;
        var servicio = new ServicioIniciarSesion(new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj), new UsuarioRepositorio(new ConsultaSql(fabrica)), new SesionUsuarioRepositorio(), new DerivadorEspia(new DerivadorClaves(), traza), new SesionActual(), reloj);
        var resultado = await servicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), "usuario.inexistente", "clave-ejemplo", "127.0.0.1", "estacion"), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CREDENCIALES", resultado.Error.Codigo);
        Assert.Single(traza);
    }
    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_UsuarioActivoPorGrpcAnonimo_EmiteToken256BitsGuardaHuellaYAtribuyeBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveSecreta = "Clave!Segura#2026";
        const string cedula = "0102030411";
        var derivador = new DerivadorClaves();
        var hashPhc = derivador.Derivar(claveSecreta);
        Assert.True(derivador.Verificar(claveSecreta, hashPhc));
        Assert.False(derivador.Verificar("clave-incorrecta", hashPhc));

        var logs = new ConcurrentQueue<string>();
        var claveCifrado = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaCifrada, usuarioId) = CrearBaseCifradaConUsuario(
            "login-ca1.db",
            claveCifrado,
            nombreUsuario: "cajero.prueba",
            hashClave: hashPhc,
            cedula: cedula,
            rolId: RolCajeroId,
            permisosRol: ["d1.abrir_turno", "d1.depositar"]);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "login-ca1.pfx");
        const string clavePfx = "pfx-ca1";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCifrado}",
                "--Datos:Proteccion=Ninguna",
            ]);
        aplicacion.Services.GetRequiredService<ILoggerFactory>().AddProvider(new ProveedorLogsTexto(logs));

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });

            using var canalHuellaIncorrecta = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = new string('0', 64),
            });
            var diagnosticoTls = new PantallaAdministracionViewModel(canalHuellaIncorrecta).Conexion;
            await diagnosticoTls.VerificarConexionCommand.ExecuteAsync(null);
            Assert.Contains("No se pudo validar la conexión segura", diagnosticoTls.Estado, StringComparison.Ordinal);

            // Llamada anónima ([AllowAnonymous]): no lleva token previo en sicafin-sesion
            var loginVm = new PantallaAdministracionViewModel(canal);
            await loginVm.Conexion.VerificarConexionCommand.ExecuteAsync(null);
            Assert.Contains("respondió mediante gRPC sobre TLS", loginVm.Conexion.Estado, StringComparison.Ordinal);

            ResultadoInicioSesionCliente? respuesta = null;
            loginVm.SesionIniciada += s => respuesta = s;
            loginVm.NombreUsuario = "cajero.prueba";
            loginVm.Contrasenia = claveSecreta;
            await loginVm.IniciarSesionCommand.ExecuteAsync(null);

            Assert.Null(loginVm.MensajeError);
            Assert.NotNull(respuesta);
            Assert.Equal(usuarioId, respuesta.UsuarioId);
            Assert.Equal("cajero.prueba", respuesta.NombreUsuario);
            Assert.Equal(43, respuesta.TokenSesion.Length);
            Assert.NotEqual(respuesta.SesionUsuarioId.ToString("D"), respuesta.TokenSesion);
            Assert.Contains("CAJERO", respuesta.Roles);
            Assert.Contains("d1.abrir_turno", respuesta.Permisos);
            Assert.Contains("d1.depositar", respuesta.Permisos);

            // Llamada autenticada posterior con sicafin-sesion
            canal.EstablecerSesion(respuesta.TokenSesion);
            await loginVm.Conexion.VerificarConexionCommand.ExecuteAsync(null);
            Assert.Contains("respondió mediante gRPC sobre TLS", loginVm.Conexion.Estado, StringComparison.Ordinal);

            var respuestaComun = canal.Cliente<ClienteComunCrudo>().ConsultarEstado(Guid.CreateVersion7(), ct);
            Assert.Empty(respuestaComun);

            // Verificación en base de datos cifrada y logs
            var fabricaRo = new FabricaConexiones(
                new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
                () => SesionActual.SesionTecnicaSistemaId);
            Assert.Equal(EstadoArranque.Operativo, fabricaRo.VerificarArranque().Estado);
            await using var cn = fabricaRo.Abrir();

            var huellaEsperada = SesionActual.CalcularHuellaToken(respuesta.TokenSesion);
            var huellaGuardada = await cn.ExecuteScalarAsync<string>(
                "SELECT huella_token FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
                new { id = respuesta.SesionUsuarioId.ToString("D") });
            Assert.Equal(huellaEsperada, huellaGuardada);

            var ipGuardada = await cn.ExecuteScalarAsync<string>(
                "SELECT ip FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
                new { id = respuesta.SesionUsuarioId.ToString("D") });
            Assert.Equal("127.0.0.1", ipGuardada);

            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_sesion_usuario WHERE huella_token = @tok;", new { tok = respuesta.TokenSesion }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_bitacora_auditoria WHERE instr(coalesce(valor_nuevo, ''), @tok) > 0;", new { tok = respuesta.TokenSesion }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado WHERE instr(resultado_json, @tok) > 0;", new { tok = respuesta.TokenSesion }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));

            Assert.DoesNotContain(logs, m => m.Contains(respuesta.TokenSesion, StringComparison.Ordinal));
            Assert.DoesNotContain(logs, m => m.Contains(claveSecreta, StringComparison.Ordinal));
            Assert.DoesNotContain(logs, m => m.Contains("$argon2id$", StringComparison.Ordinal));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public async Task IniciarSesion_ClaveInvalida_AplicaRegistroSecuencialYBloqueaAlAlcanzarLimiteConfigurable()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveCorrecta = "MiClaveFuerte#1";
        var derivador = new DerivadorClaves();
        var usuarioId = SembrarUsuario("usuario.fallos", derivador.Derivar(claveCorrecta), "0102030412");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 3);

        // Intento 1 y 2 fallidos -> FALLO secuencial con huella_token NULL
        for (var intento = 1; intento <= 2; intento++)
        {
            var fallo = await servicio.IniciarSesion(
                new IniciarSesionComando(Guid.CreateVersion7(), "usuario.fallos", "incorrecta", "192.168.1.30", "PC-02"),
                ct);
            Assert.True(fallo.EsFallo);
            Assert.Equal("E-SEG-CREDENCIALES", fallo.Error.Codigo);
        }

        // Intento 3 -> BLOQUEO y usuario BLOQUEADO en aud_usuario
        var bloqueo = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.fallos", "incorrecta", "192.168.1.30", "PC-02"),
            ct);
        Assert.True(bloqueo.EsFallo);
        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", bloqueo.Error.Codigo);

        // Incluso con la contraseña correcta queda bloqueado
        var postBloqueo = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.fallos", claveCorrecta, "192.168.1.30", "PC-02"),
            ct);
        Assert.True(postBloqueo.EsFallo);
        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", postBloqueo.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal("BLOQUEADO", await cn.ExecuteScalarAsync<string>("SELECT estado FROM aud_usuario WHERE usuario_id = @id;", new { id = usuarioId.ToString("D") }));
        Assert.Equal(2L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'FALLO' AND huella_token IS NULL;", new { id = usuarioId.ToString("D") }));
        Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'BLOQUEO' AND huella_token IS NULL;", new { id = usuarioId.ToString("D") }));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public async Task IniciarSesion_ConMaxIntentosFallidosConfiguradoEn2_BloqueaEnSegundoIntento()
    {
        var ct = TestContext.Current.CancellationToken;
        var derivador = new DerivadorClaves();
        var usuarioId = SembrarUsuario("usuario.limite2", derivador.Derivar("Clave#2026"), "0102030413");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 2);

        Assert.Equal("E-SEG-CREDENCIALES", (await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.limite2", "mala", "127.0.0.1", "Caja"), ct)).Error.Codigo);

        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", (await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.limite2", "mala", "127.0.0.1", "Caja"), ct)).Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal("BLOQUEADO", await cn.ExecuteScalarAsync<string>("SELECT estado FROM aud_usuario WHERE usuario_id = @id;", new { id = usuarioId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-3")]
    public async Task ValidadorSesion_TrasMinutosInactividadConfigurado_GrabaFinYRechazaConESegSesionVencida()
    {
        var ct = TestContext.Current.CancellationToken;
        var derivador = new DerivadorClaves();
        SembrarUsuario("usuario.vencimiento", derivador.Derivar("ClaveVence#1"), "0102030414");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 5);
        var abierta = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.vencimiento", "ClaveVence#1", "10.0.0.5", "Caja-3"),
            ct);
        Assert.True(abierta.EsExito);

        var fabrica = CrearFabricaSinCifrado();
        var validador = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 10 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(abierta.Valor.SesionUsuarioId);

        reloj.Advance(TimeSpan.FromMinutes(9));
        Assert.True((await validador.ValidarToken(abierta.Valor.TokenSesion, ct)).EsValida);

        // Ventana deslizante renovada por 10 minutos
        reloj.Advance(TimeSpan.FromMinutes(9));
        Assert.True((await validador.ValidarToken(abierta.Valor.TokenSesion, ct)).EsValida);

        // Supera los 10 minutos configurados desde la última actividad
        reloj.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));
        var expirada = await validador.ValidarToken(abierta.Valor.TokenSesion, ct);
        Assert.False(expirada.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", expirada.CodigoError);

        using var cn = AbrirConexion();
        var fin = await cn.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = abierta.Valor.SesionUsuarioId.ToString("D") });
        Assert.False(string.IsNullOrWhiteSpace(fin));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-3")]
    public async Task MainWindowViewModel_AlAutenticarFiltraMenuYAlVencerRetornaAInicioDeSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveUi = "UiClave#2026";
        var derivador = new DerivadorClaves();
        var claveCifrado = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaCifrada, _) = CrearBaseCifradaConUsuario(
            "login-ui.db",
            claveCifrado,
            nombreUsuario: "operador.ui",
            hashClave: derivador.Derivar(claveUi),
            cedula: "0102030415",
            rolId: RolCajeroId,
            permisosRol: ["d1.abrir_turno"]);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "login-ui.pfx");
        const string clavePfx = "pfx-ui";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCifrado}",
                "--Datos:Proteccion=Ninguna",
            ]);

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var composicion = new Composicion(
                new OpcionesCanalServicio
                {
                    DireccionServidor = direccion,
                    CertificadoCaInterna = certCa,
                    HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
                },
                typeof(ServicioIniciarSesionPruebas).Assembly);

            var verificacion = await SesionAvalonia.Ejecutar(() =>
            {
                var ventana = composicion.CrearVentanaPrincipal();
                ventana.Show();

                var modelo = composicion.ModeloPrincipal;
                Assert.False(modelo.EstaAutenticado);
                var loginVm = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.Single(modelo.Pantallas);

                // Verifica renderizado real de PantallaAdministracion dentro de MainWindow
                var contenido = ventana.GetLogicalDescendants()
                    .OfType<ContentControl>()
                    .First(c => ReferenceEquals(c.Content, loginVm));
                Assert.Same(loginVm, contenido.Content);
                var pantallaLogin = Assert.Single(ventana.GetLogicalDescendants().OfType<PantallaAdministracion>());
                var panelConexion = Assert.Single(pantallaLogin.GetLogicalDescendants().OfType<Expander>());
                panelConexion.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                var botonConexion = Assert.Single(panelConexion.GetLogicalDescendants().OfType<Button>());
                Assert.Same(loginVm.Conexion.VerificarConexionCommand, botonConexion.Command);
                Assert.NotNull(Assert.Single(pantallaLogin.GetLogicalDescendants().OfType<Image>()).Source);

                var usuario = Assert.Single(pantallaLogin.GetLogicalDescendants().OfType<TextBox>(),
                    c => c.PlaceholderText == "Nombre de usuario");
                var contrasenia = Assert.Single(pantallaLogin.GetLogicalDescendants().OfType<TextBox>(),
                    c => c.PlaceholderText == "Contraseña");
                var botonLogin = Assert.Single(pantallaLogin.GetLogicalDescendants().OfType<Button>(),
                    c => Equals(c.Content, "Iniciar sesión"));
                Assert.Same(loginVm.IniciarSesionCommand, botonLogin.Command);
                Assert.True(botonLogin.IsDefault);

                void EnviarYEsperar()
                {
                    Assert.True(botonLogin.Focus());
                    Assert.True(botonLogin.IsEnabled);
                    ventana.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    ventana.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    Dispatcher.UIThread.RunJobs();
                    var tareaLogin = Assert.IsAssignableFrom<Task>(loginVm.IniciarSesionCommand.ExecutionTask);
                    var limite = DateTimeOffset.UtcNow.AddSeconds(15);
                    while (!tareaLogin.IsCompleted && DateTimeOffset.UtcNow < limite)
                    {
                        Dispatcher.UIThread.RunJobs();
                        Thread.Sleep(5);
                    }

                    Dispatcher.UIThread.RunJobs();
                    Assert.True(tareaLogin.IsCompleted, "El comando IniciarSesion no finalizó dentro del plazo esperado.");
                    tareaLogin.GetAwaiter().GetResult();
                }

                usuario.Text = "operador.ui";
                contrasenia.Text = "clave incorrecta";
                Dispatcher.UIThread.RunJobs();
                EnviarYEsperar();
                Assert.False(modelo.EstaAutenticado);
                Assert.Same(loginVm, modelo.PantallaActiva);
                Assert.Equal("operador.ui", usuario.Text);
                Assert.True(string.IsNullOrEmpty(contrasenia.Text));
                Assert.False(string.IsNullOrWhiteSpace(loginVm.MensajeError));

                contrasenia.Text = claveUi;
                Dispatcher.UIThread.RunJobs();
                EnviarYEsperar();
                Assert.Null(loginVm.MensajeError);

                var autenticadoTrasLogin = modelo.EstaAutenticado;
                var claveLimpiada = loginVm.Contrasenia.Length == 0 && loginVm.NombreUsuario.Length == 0;
                var titulosMenu = modelo.Pantallas.Select(p => p.Titulo).ToArray();

                modelo.ManejarErrorSesion("E-SEG-SESION-VENCIDA");
                Dispatcher.UIThread.RunJobs();

                var autenticadoTrasVencer = modelo.EstaAutenticado;
                var activaTrasVencer = modelo.PantallaActiva;
                var menuTrasVencer = modelo.Pantallas.Count;

                ventana.Close();
                return (autenticadoTrasLogin, claveLimpiada, titulosMenu, autenticadoTrasVencer, activaTrasVencer, menuTrasVencer, loginVm);
            });

            Assert.True(verificacion.autenticadoTrasLogin);
            Assert.True(verificacion.claveLimpiada);
            Assert.Contains("Operación de prueba permitida", verificacion.titulosMenu);
            Assert.DoesNotContain("Administración restringida de prueba", verificacion.titulosMenu);
            Assert.DoesNotContain("Iniciar sesión", verificacion.titulosMenu);

            Assert.False(verificacion.autenticadoTrasVencer);
            Assert.Same(verificacion.loginVm, verificacion.activaTrasVencer);
            Assert.Equal(1, verificacion.menuTrasVencer);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-4")]
    public async Task DesbloquearUsuario_SoloAdministradorConPermisoHabilitaNuevoInicioDeSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "ClaveDesbloqueo#1";
        var derivador = new DerivadorClaves();
        SembrarUsuario("usuario.bloquear", derivador.Derivar(clave), "0102030416", rolId: RolAdminId, permisosRol: ["d13.desbloquear_usuario"]);

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 11, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 1);

        var bloqueo = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.bloquear", "erronea", "127.0.0.1", "Caja"),
            ct);
        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", bloqueo.Error.Codigo);

        var fabrica = CrearFabricaSinCifrado();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        var repoUsuarios = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var sesion = new SesionActual();

        using (sesion.AmbitoSistema())
        {
            await using var tx = await uow.Iniciar(ct);
            var usuario = await repoUsuarios.ObtenerPorNombreUsuario(tx, "usuario.bloquear", ct);
            Assert.NotNull(usuario);
            Assert.Equal(EstadoUsuario.Bloqueado, usuario.Estado);

            // Operador sin permiso no puede desbloquear
            var rechazoOperador = usuario.Desbloquear(["d1.abrir_turno"]);
            Assert.True(rechazoOperador.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoOperador.Error.Codigo);

            // Administrador con d13.desbloquear_usuario desbloquea
            var adminOk = usuario.Desbloquear(["d13.desbloquear_usuario"]);
            Assert.True(adminOk.EsExito);
            await repoUsuarios.ActualizarEstado(tx, usuario, ct);
            await tx.Confirmar(ct);
        }

        // Tras desbloqueo administrativo puede volver a iniciar sesión
        var reingreso = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.bloquear", clave, "127.0.0.1", "Caja"),
            ct);
        Assert.True(reingreso.EsExito);
        Assert.False(string.IsNullOrEmpty(reingreso.Valor.TokenSesion));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-5")]
    public async Task IniciarSesion_ComandoRepetido_EsIdempotenteSinDuplicarSesionNiExponerTokenEnBd()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "ClaveIdempotencia#1";
        var derivador = new DerivadorClaves();
        var usuarioId = SembrarUsuario("usuario.idem", derivador.Derivar(clave), "0102030417");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 11, 30, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 5);
        var comandoId = Guid.CreateVersion7();

        var primero = await servicio.IniciarSesion(
            new IniciarSesionComando(comandoId, "usuario.idem", clave, "127.0.0.1", "Caja-4"),
            ct);
        Assert.True(primero.EsExito);
        Assert.False(string.IsNullOrEmpty(primero.Valor.TokenSesion));

        var segundo = await servicio.IniciarSesion(
            new IniciarSesionComando(comandoId, "usuario.idem", clave, "127.0.0.1", "Caja-4"),
            ct);
        Assert.True(segundo.EsExito);
        Assert.Equal(primero.Valor.SesionUsuarioId, segundo.Valor.SesionUsuarioId);
        Assert.Equal(primero.Valor.UsuarioId, segundo.Valor.UsuarioId);
        Assert.Null(segundo.Valor.TokenSesion);

        using var cn = AbrirConexion();
        Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'EXITO';",
            new { id = usuarioId.ToString("D") }));
        var resultadoJson = await cn.ExecuteScalarAsync<string>(
            "SELECT resultado_json FROM aud_comando_procesado WHERE comando_id = @cmd;",
            new { cmd = comandoId.ToString("D") });
        Assert.DoesNotContain(primero.Valor.TokenSesion!, resultadoJson, StringComparison.Ordinal);

        // Reutilizar el mismo ComandoId para otro usuario rechaza sin filtrar metadatos
        var conflictoOtroUsuario = await servicio.IniciarSesion(
            new IniciarSesionComando(comandoId, "usuario.otro", clave, "127.0.0.1", "Caja-4"),
            ct);
        Assert.True(conflictoOtroUsuario.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoOtroUsuario.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_RolesFuturosOVencidosNoSeConceden()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "ClaveVigenciaRol#1";
        const string rolSecretarioId = "9ebd01bb-dc09-51e1-a43c-21ce36f442ea";
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar(clave);

        var usuarioId = SembrarUsuario(
            "usuario.vigencias",
            hashClave,
            "0102030420",
            rolId: RolCajeroId,
            permisosRol: ["d1.abrir_turno"]);

        // Segundo usuario para aislar rol vencido sin chocar con aud_incompatibilidad_rol
        var usuarioVencidoId = SembrarUsuario(
            "usuario.rol.vencido",
            hashClave,
            "0102030421");

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES
                    (@uVigencias, @rolSec, '2099-01-01', NULL, @sys),
                    (@uVencido, @rolSec, '2026-01-01', '2026-11-25', @sys);
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES
                    (@rolSec, 'd13.administrar_usuarios', 0);
                """,
                new
                {
                    uVigencias = usuarioId.ToString("D"),
                    uVencido = usuarioVencidoId.ToString("D"),
                    rolSec = rolSecretarioId,
                    sys = SesionActual.UsuarioSistemaId.ToString("D"),
                });
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 5);

        var resVigencias = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.vigencias", clave, "127.0.0.1", "Caja"),
            ct);

        Assert.True(resVigencias.EsExito);
        Assert.Equal(["CAJERO"], resVigencias.Valor.Roles);
        Assert.Equal(["d1.abrir_turno"], resVigencias.Valor.Permisos);

        var resVencido = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.rol.vencido", clave, "127.0.0.1", "Caja"),
            ct);

        Assert.True(resVencido.EsExito);
        Assert.Empty(resVencido.Valor.Roles);
        Assert.Empty(resVencido.Valor.Permisos);

        var validador = new ValidadorSesion(
            CrearFabricaSinCifrado(),
            Options.Create(new OpcionesSeguridad()),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(resVigencias.Valor.SesionUsuarioId);
        var valVigencias = await validador.ValidarToken(resVigencias.Valor.TokenSesion, ct);
        Assert.True(valVigencias.EsValida);
        Assert.Equal(["CAJERO"], valVigencias.Sesion!.Roles);

        validador.RegistrarActividad(resVencido.Valor.SesionUsuarioId);
        var valVencido = await validador.ValidarToken(resVencido.Valor.TokenSesion, ct);
        Assert.True(valVencido.EsValida);
        Assert.Empty(valVencido.Sesion!.Roles);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-6")]
    public async Task DisparadoresAudUsuarioYAudSesionUsuario_RechazanViolacionesYMantienenCadenaIntegra()
    {
        var ct = TestContext.Current.CancellationToken;
        var derivador = new DerivadorClaves();
        var usuarioId = SembrarUsuario("usuario.trig", derivador.Derivar("ClaveTrig#1"), "0102030418");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 5);
        var sesionOk = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.trig", "ClaveTrig#1", "127.0.0.1", "Caja-5"),
            ct);
        Assert.True(sesionOk.EsExito);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var ex001 = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_usuario SET nombre_usuario = 'renombrado' WHERE usuario_id = @id;", new { id = usuarioId.ToString("D") }));
        Assert.Contains("E-AUD-001", ex001.Message, StringComparison.Ordinal);

        var ex002 = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @id;", new { id = SesionActual.UsuarioSistemaId.ToString("D") }));
        Assert.Contains("E-AUD-002", ex002.Message, StringComparison.Ordinal);

        var ex003Sistema = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_sesion_usuario SET fin = '2026-11-27T12:05:00.000Z' WHERE sesion_usuario_id = @id;", new { id = SesionActual.SesionTecnicaSistemaId.ToString("D") }));
        Assert.Contains("E-AUD-003", ex003Sistema.Message, StringComparison.Ordinal);

        cn.Execute("UPDATE aud_sesion_usuario SET fin = '2026-11-27T12:10:00.000Z' WHERE sesion_usuario_id = @id;", new { id = sesionOk.Valor.SesionUsuarioId.ToString("D") });
        var ex003Repetido = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_sesion_usuario SET fin = '2026-11-27T12:11:00.000Z' WHERE sesion_usuario_id = @id;", new { id = sesionOk.Valor.SesionUsuarioId.ToString("D") }));
        Assert.Contains("E-AUD-003", ex003Repetido.Message, StringComparison.Ordinal);

        var usuarioBloqId = SembrarUsuario("usuario.bloq.sql", derivador.Derivar("ClaveBloq#1"), "0102030419", estado: "BLOQUEADO");
        var ex004 = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (@s, @u, '2026-11-27T12:00:00.000Z', '127.0.0.1', 'Caja', 'EXITO', @h);",
                new { s = Guid.CreateVersion7().ToString("D"), u = usuarioBloqId.ToString("D"), h = new string('b', 64) }));
        Assert.Contains("E-AUD-004", ex004.Message, StringComparison.Ordinal);

        var ex005 = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (@s, @u, '2026-11-27T12:00:00.000Z', '127.0.0.1', 'Srv', 'EXITO', @h);",
                new { s = Guid.CreateVersion7().ToString("D"), u = SesionActual.UsuarioSistemaId.ToString("D"), h = new string('c', 64) }));
        Assert.Contains("E-AUD-005", ex005.Message, StringComparison.Ordinal);

        var sesionMalaId = Guid.CreateVersion7().ToString("D");
        var huellaMala = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sesionMalaId)));
        var ex006 = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (@s, @u, '2026-11-27T12:00:00.000Z', '127.0.0.1', 'Caja', 'EXITO', @h);",
                new { s = sesionMalaId, u = usuarioId.ToString("D"), h = huellaMala }));
        Assert.Contains("E-AUD-006", ex006.Message, StringComparison.Ordinal);

        var exDelUsuario = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM aud_usuario WHERE usuario_id = @id;", new { id = usuarioId.ToString("D") }));
        Assert.Equal(19, exDelUsuario.SqliteErrorCode);

        var exDelSesion = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;", new { id = sesionOk.Valor.SesionUsuarioId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelSesion.Message, StringComparison.Ordinal);

        var exInmutable = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_sesion_usuario SET huella_token = @h WHERE sesion_usuario_id = @id;", new { h = new string('d', 64), id = sesionOk.Valor.SesionUsuarioId.ToString("D") }));
        Assert.Contains("E-DAT-002", exInmutable.Message, StringComparison.Ordinal);

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public async Task SeguridadAutenticacion_RechazaSistemaJuridicaYReusoDeSesionDeBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var derivador = new DerivadorClaves();
        SembrarUsuario("juridico.user", derivador.Derivar("ClaveJur#1"), "1790012345001", tipoPersona: "J");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 13, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioIniciarSesion(reloj, maxIntentosFallidos: 5);

        var resSistema = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "sistema", "cualquiera", "127.0.0.1", "PC"),
            ct);
        Assert.True(resSistema.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", resSistema.Error.Codigo);

        var resJuridico = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "juridico.user", "ClaveJur#1", "127.0.0.1", "PC"),
            ct);
        Assert.True(resJuridico.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", resJuridico.Error.Codigo);

        // Reuso de sesion_usuario_id leído de bitácora o sesión técnica falla con E-SEG-SESION
        var fabrica = CrearFabricaSinCifrado();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance, reloj);
        using var cn = AbrirConexion();
        var sesionDeBitacora = await cn.ExecuteScalarAsync<string>("SELECT sesion_usuario_id FROM aud_bitacora_auditoria LIMIT 1;");
        Assert.Equal("E-SEG-SESION", (await validador.ValidarToken(sesionDeBitacora, ct)).CodigoError);
        Assert.Equal("E-SEG-SESION", (await validador.ValidarToken(SesionActual.SesionTecnicaSistemaId.ToString("D"), ct)).CodigoError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public async Task IniciarSesion_SiUsuarioCambiaABajaAntesDeTransaccionSecuencial_RechazaConEstadoActualYNoSobrescribe()
    {
        var ct = TestContext.Current.CancellationToken;
        var derivador = new DerivadorClaves();
        var usuarioId = SembrarUsuario("usuario.concurrencia.baja", derivador.Derivar("ClaveConc#1"), "0102030422");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 14, 0, 0, TimeSpan.Zero));
        var fabrica = CrearFabricaSinCifrado();
        var uowReal = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        var uowConConcurrencia = new UnidadDeTrabajoConCambioEnSecuencial(
            uowReal,
            () =>
            {
                // Simula otro escritor que confirma la baja entre el ROLLBACK de tx y BEGIN IMMEDIATE de txSecuencial.
                SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
                using var cnOtro = AbrirConexion();
                using var txOtro = cnOtro.BeginTransaction(deferred: false);
                cnOtro.Execute(
                    "UPDATE aud_usuario SET estado = 'BAJA', fecha_baja = '2026-11-27' WHERE usuario_id = @id;",
                    new { id = usuarioId.ToString("D") },
                    txOtro);
                txOtro.Commit();
            });
        var repoReal = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var servicio = new ServicioIniciarSesion(
            uowConConcurrencia,
            repoReal,
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 1);

        var resultado = await servicio.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.concurrencia.baja", "clave-erronea", "127.0.0.1", "Caja-6"),
            ct);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-USUARIO-INACTIVO", resultado.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal("BAJA", await cn.ExecuteScalarAsync<string>(
            "SELECT estado FROM aud_usuario WHERE usuario_id = @id;",
            new { id = usuarioId.ToString("D") }));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado IN ('FALLO', 'BLOQUEO');",
            new { id = usuarioId.ToString("D") }));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_SiHashCambiaEntreLecturaYTransaccion_RecalculaArgon2idFueraDeTransaccion()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveVieja = "ClaveVieja#1";
        const string claveNueva = "ClaveNueva#2";
        var derivadorReal = new DerivadorClaves();
        var hashViejo = derivadorReal.Derivar(claveVieja);
        var hashNuevo = derivadorReal.Derivar(claveNueva);
        var hashOtro = derivadorReal.Derivar("ClaveOtra#3");

        SembrarUsuario("usuario.cambiohash", hashNuevo, "0102030423");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 14, 15, 0, TimeSpan.Zero));
        var fabrica = CrearFabricaSinCifrado();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        var repoReal = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var traza = new List<string>();
        var derivadorEspia = new DerivadorEspia(derivadorReal, traza);

        var repoCambioSimple = new RepositorioUsuarioCambioHash(
            repoReal,
            traza,
            hashesPorLectura: [hashViejo, hashNuevo, hashNuevo, hashNuevo]);
        var servicioExito = new ServicioIniciarSesion(
            uow,
            repoCambioSimple,
            new SesionUsuarioRepositorio(),
            derivadorEspia,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);

        var resExito = await servicioExito.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.cambiohash", claveNueva, "127.0.0.1", "Caja-7"),
            ct);

        Assert.True(resExito.EsExito);
        Assert.Equal(
            ["ObtenerSinTx", "Verificar", "ObtenerEnTx", "ObtenerSinTx", "Verificar", "ObtenerEnTx"],
            traza);

        // Si el hash vuelve a cambiar en el reintento, rechaza sin ejecutar KDF dentro de tx
        traza.Clear();
        var repoDobleCambio = new RepositorioUsuarioCambioHash(
            repoReal,
            traza,
            hashesPorLectura: [hashViejo, hashNuevo, hashNuevo, hashOtro]);
        var servicioConcurrencia = new ServicioIniciarSesion(
            uow,
            repoDobleCambio,
            new SesionUsuarioRepositorio(),
            derivadorEspia,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);

        var resConcurrencia = await servicioConcurrencia.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "usuario.cambiohash", claveNueva, "127.0.0.1", "Caja-7"),
            ct);

        Assert.True(resConcurrencia.EsFallo);
        Assert.Equal(SICAFIN.Dominio.Comun.TipoError.Tecnico, resConcurrencia.Error.Tipo);
        Assert.Equal("E-SEG-CONCURRENCIA-CLAVE", resConcurrencia.Error.Codigo);
        Assert.Equal(
            ["ObtenerSinTx", "Verificar", "ObtenerEnTx", "ObtenerSinTx", "Verificar", "ObtenerEnTx"],
            traza);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public async Task IniciarSesionGrpcAnonimo_RechazosDeCuenta_UnificaRespuestaPublicaYRegistraCausaInternaEnLog()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clavePrueba = "ClaveAnonima#2026";
        var derivador = new DerivadorClaves();
        var hashPrueba = derivador.Derivar(clavePrueba);

        var logs = new ConcurrentQueue<string>();
        var claveCifrado = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaCifrada, _) = CrearBaseCifradaConUsuario(
            "login-uniforme.db",
            claveCifrado,
            nombreUsuario: "cajero.bloqueado",
            hashClave: hashPrueba,
            cedula: "0102030424",
            rolId: RolCajeroId,
            permisosRol: ["d1.abrir_turno"]);

        var fabricaSiembra = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabricaSiembra.VerificarArranque().Estado);
        using (var cn = fabricaSiembra.Abrir())
        {
            using (var txBloq = cn.BeginTransaction(deferred: false))
            {
                cn.Execute(
                    "UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE nombre_usuario = 'cajero.bloqueado';",
                    transaction: txBloq);
                txBloq.Commit();
            }

            SembrarUsuarioEnConexion(
                cn,
                nombreUsuario: "cajero.baja",
                hashClave: hashPrueba,
                cedula: "0102030425",
                tipoPersona: "N",
                estado: "BAJA",
                rolId: null,
                permisosRol: null);
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "login-uniforme.pfx");
        const string clavePfx = "pfx-uniforme";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCifrado}",
                "--Datos:Proteccion=Ninguna",
                "--Seguridad:LimiteTasa:AutenticacionPorMinuto=25",
            ]);
        aplicacion.Services.GetRequiredService<ILoggerFactory>().AddProvider(new ProveedorLogsTexto(logs));

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });

            const string mensajeEsperado =
                "No se pudo iniciar sesión. Verifique sus credenciales. Si el problema persiste, contacte al administrador.";
            string[] usuariosPrueba = ["usuario.inexistente", "cajero.bloqueado", "cajero.baja", "sistema"];
            var clienteCrudo = canal.Cliente<ClienteSeguridadCrudo>();
            var loginVm = new PantallaAdministracionViewModel(canal);

            foreach (var nombre in usuariosPrueba)
            {
                loginVm.NombreUsuario = nombre;
                loginVm.Contrasenia = clavePrueba;
                await loginVm.IniciarSesionCommand.ExecuteAsync(null);
                Assert.Equal(mensajeEsperado, loginVm.MensajeError);

                var bytesRespuesta = clienteCrudo.IniciarSesion(Guid.CreateVersion7(), nombre, clavePrueba, "Estacion-UI");
                var textoWire = Encoding.UTF8.GetString(bytesRespuesta);
                Assert.Contains("E-SEG-CREDENCIALES", textoWire, StringComparison.Ordinal);
                Assert.Contains(mensajeEsperado, textoWire, StringComparison.Ordinal);
                Assert.DoesNotContain("E-SEG-USUARIO-BLOQUEADO", textoWire, StringComparison.Ordinal);
                Assert.DoesNotContain("E-SEG-USUARIO-INACTIVO", textoWire, StringComparison.Ordinal);
                Assert.DoesNotContain("E-SEG-CUENTA-TECNICA", textoWire, StringComparison.Ordinal);
            }

            var bytesInyeccionLog = clienteCrudo.IniciarSesion(Guid.CreateVersion7(), "malicioso\r\nFAKE_ENTRY", clavePrueba, "Estacion-UI");
            Assert.Contains("E-SEG-CREDENCIALES", Encoding.UTF8.GetString(bytesInyeccionLog), StringComparison.Ordinal);

            Assert.Contains(logs, m => m.Contains("usuario.inexistente", StringComparison.Ordinal) && m.Contains("E-SEG-CREDENCIALES", StringComparison.Ordinal));
            Assert.Contains(logs, m => m.Contains("cajero.bloqueado", StringComparison.Ordinal) && m.Contains("E-SEG-USUARIO-BLOQUEADO", StringComparison.Ordinal));
            Assert.Contains(logs, m => m.Contains("cajero.baja", StringComparison.Ordinal) && m.Contains("E-SEG-USUARIO-INACTIVO", StringComparison.Ordinal));
            Assert.Contains(logs, m => m.Contains("sistema", StringComparison.Ordinal) && m.Contains("E-SEG-CUENTA-TECNICA", StringComparison.Ordinal));
            var entradaMaliciosa = Assert.Single(logs, m => m.Contains("malicioso", StringComparison.Ordinal));
            Assert.Contains("malicioso  FAKE_ENTRY", entradaMaliciosa, StringComparison.Ordinal);
            Assert.DoesNotContain("\r", entradaMaliciosa, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", entradaMaliciosa, StringComparison.Ordinal);
            Assert.DoesNotContain(logs, m => m.Contains(clavePrueba, StringComparison.Ordinal));
            Assert.DoesNotContain(logs, m => m.Contains("$argon2id$", StringComparison.Ordinal));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Theory]
    [InlineData(StatusCode.OK, (int)EstadoConexionServidor.RespuestaInesperada, "El servidor no respondió con el contrato esperado de SICAFIN.")]
    [InlineData(StatusCode.Unimplemented, (int)EstadoConexionServidor.RespuestaInesperada, "El servidor no respondió con el contrato esperado de SICAFIN.")]
    [InlineData(StatusCode.ResourceExhausted, (int)EstadoConexionServidor.LimiteSolicitudes, "El servidor limitó las comprobaciones. Espere un momento y vuelva a intentarlo.")]
    [InlineData(StatusCode.Unavailable, (int)EstadoConexionServidor.SinConfirmar, "No se pudo confirmar la conexión. Revise la red y que el servicio esté iniciado.")]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task VerificarConexion_EstadoGrpcSimulado_MuestraDiagnostico(StatusCode codigo, int esperado, string mensaje)
    {
        using var canal = new CanalServicio(new ManejadorGrpcSimulado(codigo));
        Assert.Equal((EstadoConexionServidor)esperado, await canal.VerificarRespuestaServidorAsync(TestContext.Current.CancellationToken));
        var conexion = new PantallaAdministracionViewModel(canal).Conexion;
        await conexion.VerificarConexionCommand.ExecuteAsync(null);
        Assert.Equal(mensaje, conexion.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task VerificarConexion_CanalCerrado_MuestraMensajeDeCierre()
    {
        var canal = new CanalServicio(new ManejadorGrpcSimulado(StatusCode.Unavailable));
        var conexion = new PantallaAdministracionViewModel(canal).Conexion;
        canal.Dispose();
        await conexion.VerificarConexionCommand.ExecuteAsync(null);
        Assert.Equal("La conexión con el servidor se cerró durante la comprobación.", conexion.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task VerificarConexion_CierreDuranteSolicitud_MuestraMensajeDeCierre()
    {
        var manejador = new ManejadorGrpcSuspendido();
        using var canal = new CanalServicio(manejador);
        var conexion = new SICAFIN.Escritorio.Conexion.ConexionViewModel(canal);
        var comprobacion = conexion.VerificarConexionCommand.ExecuteAsync(null);
        await manejador.SolicitudIniciada.Task.WaitAsync(TestContext.Current.CancellationToken);
        canal.Dispose();
        await comprobacion;
        Assert.Equal("La conexión con el servidor se cerró durante la comprobación.", conexion.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void Conexion_ConCanalNulo_RechazaArgumento()
    {
        Assert.Throws<ArgumentNullException>(() => new SICAFIN.Escritorio.Conexion.ConexionViewModel(null!));
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_FalloTransporte_MuestraErrorYLimpiaContrasenia(StatusCode codigo)
    {
        using var canal = new CanalServicio(new ManejadorGrpcSimulado(codigo));
        var login = new PantallaAdministracionViewModel(canal) { NombreUsuario = "operador", Contrasenia = "clave" };
        var inicioEmitido = false;
        login.SesionIniciada += _ => inicioEmitido = true;
        await login.IniciarSesionCommand.ExecuteAsync(null);
        Assert.Equal("No se pudo completar el inicio de sesión. Compruebe la conexión con el servidor e intente nuevamente.", login.MensajeError);
        Assert.Empty(login.Contrasenia);
        Assert.False(login.Ocupado);
        Assert.False(inicioEmitido);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public async Task IniciarSesion_PlazoVencidoSegunRelojDelCanal_NoEnviaSolicitud()
    {
        var manejador = new ManejadorGrpcSimulado(StatusCode.Internal);
        using var canal = new CanalServicio(manejador, reloj: new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var login = new PantallaAdministracionViewModel(canal) { NombreUsuario = "operador", Contrasenia = "clave" };
        await login.IniciarSesionCommand.ExecuteAsync(null);
        Assert.False(manejador.RecibioSolicitud);
        Assert.Equal("No se pudo completar el inicio de sesión. Compruebe la conexión con el servidor e intente nuevamente.", login.MensajeError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-3")]
    public async Task Ventana_SesionSinModulos_MuestraAvisoEnlazado()
    {
        await SesionAvalonia.Ejecutar(() =>
        {
            using var modelo = new MainWindowViewModel();
            var ventana = new MainWindow { DataContext = modelo };
            ventana.Show();
            var aviso = Assert.Single(ventana.GetLogicalDescendants().OfType<TextBlock>(),
                t => t.Text == "No hay módulos disponibles para su sesión.");
            var panel = Assert.IsType<StackPanel>(aviso.Parent);
            Assert.False(modelo.MostrarSesionSinModulos);
            Assert.False(panel.IsVisible);
            modelo.EstaAutenticado = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(modelo.MostrarSesionSinModulos);
            Assert.True(panel.IsVisible);
            modelo.Pantallas = [new PantallaAutorizadaPrueba()];
            Dispatcher.UIThread.RunJobs();
            Assert.False(modelo.MostrarSesionSinModulos);
            Assert.False(panel.IsVisible);
            ventana.Close();
            return true;
        });
    }

    private sealed class ManejadorGrpcSimulado(StatusCode codigo) : HttpMessageHandler
    {
        public bool RecibioSolicitud { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RecibioSolicitud = true;
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(codigo == StatusCode.OK ? new byte[5] : []),
            };
            respuesta.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
            var encabezados = codigo == StatusCode.OK ? respuesta.TrailingHeaders : respuesta.Headers;
            encabezados.TryAddWithoutValidation("grpc-status", ((int)codigo).ToString(CultureInfo.InvariantCulture));
            return Task.FromResult(respuesta);
        }
    }

    private sealed class ManejadorGrpcSuspendido : HttpMessageHandler
    {
        public TaskCompletionSource SolicitudIniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SolicitudIniciada.SetResult();
            return new TaskCompletionSource<HttpResponseMessage>().Task.WaitAsync(cancellationToken);
        }
    }

    private FabricaConexiones CrearFabricaSinCifrado()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, int maxIntentosFallidos)
    {
        var fabrica = CrearFabricaSinCifrado();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        return new ServicioIniciarSesion(
            uow,
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            new DerivadorClaves(),
            new SesionActual(),
            reloj,
            maxIntentosFallidos);
    }

    private Guid SembrarUsuario(
        string nombreUsuario,
        string hashClave,
        string cedula,
        string tipoPersona = "N",
        string estado = "ACTIVO",
        string? rolId = null,
        IReadOnlyList<string>? permisosRol = null)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        return SembrarUsuarioEnConexion(cn, nombreUsuario, hashClave, cedula, tipoPersona, estado, rolId, permisosRol);
    }

    private (string RutaBase, Guid UsuarioId) CrearBaseCifradaConUsuario(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string? rolId = null,
        IReadOnlyList<string>? permisosRol = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        var cadenaDestino = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(destino, claveCifrado))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using (var destinoCn = new SqliteConnection(cadenaDestino))
        {
            destinoCn.Open();
            FuncionesSql.Registrar(destinoCn, () => SesionActual.SesionTecnicaSistemaId);
            EjecutarSqlDirecto(destinoCn, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            EjecutarSqlDirecto(destinoCn, $"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");

            using (var txSchema = destinoCn.BeginTransaction(deferred: false))
            using (var cmdSchema = destinoCn.CreateCommand())
            {
                cmdSchema.Transaction = txSchema;
                cmdSchema.CommandText = File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "schema_completo.sql"));
                cmdSchema.ExecuteNonQuery();
                txSchema.Commit();
            }

            EjecutarSqlDirecto(destinoCn, File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "05_semilla.sql")));
            EjecutarSqlDirecto(destinoCn, "PRAGMA auto_vacuum = INCREMENTAL; VACUUM; PRAGMA journal_mode = WAL;");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        var usuarioId = SembrarUsuarioEnConexion(cn, nombreUsuario, hashClave, cedula, "N", "ACTIVO", rolId, permisosRol);
        return (destino, usuarioId);
    }

    private static Guid SembrarUsuarioEnConexion(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string tipoPersona,
        string estado,
        string? rolId,
        IReadOnlyList<string>? permisosRol)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var tipoId = tipoPersona == "J" ? "R" : "C";

        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, @tipoPersona, @tipoId, @cedula, 'Usuario', @apellidos, @razonSocial,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                tipoPersona,
                tipoId,
                cedula,
                apellidos = tipoPersona == "N" ? "Prueba" : null,
                razonSocial = tipoPersona == "J" ? "Entidad Prueba" : null,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                estado,
            },
            tx);

        if (rolId is not null)
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);

            if (permisosRol is not null)
            {
                foreach (var permiso in permisosRol)
                {
                    cn.Execute(
                        """
                        INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                        VALUES (@rolId, @permiso, 0);
                        """,
                        new { rolId, permiso },
                        tx);
                }
            }
        }

        tx.Commit();
        return usuarioId;
    }

    private static void EjecutarSqlDirecto(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string ProtegerParaPrueba(string contrasenia) =>
        OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(contrasenia)
            : throw new PlatformNotSupportedException("DPAPI solo se prueba en Windows.");

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Prueba", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());

        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(30),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private static readonly Method<byte[], byte[]> MetodoConsultarEstadoComun = new(
        MethodType.Unary,
        "sicafin.comun.v1.ServicioComun",
        "ConsultarEstadoComando",
        Marshallers.Create(static b => b, static b => b),
        Marshallers.Create(static b => b, static b => b));

    private sealed class ClienteComunCrudo : ClientBase<ClienteComunCrudo>
    {
        public ClienteComunCrudo(CallInvoker invocador) : base(invocador)
        {
        }

        private ClienteComunCrudo(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClienteComunCrudo NewInstance(ClientBaseConfiguration configuration) => new(configuration);

        public byte[] ConsultarEstado(Guid comandoId, CancellationToken ct)
        {
            var uuid = Encoding.UTF8.GetBytes(comandoId.ToString("D"));
            var carga = new byte[4 + uuid.Length];
            carga[0] = 0x0A;
            carga[1] = (byte)(2 + uuid.Length);
            carga[2] = 0x0A;
            carga[3] = (byte)uuid.Length;
            Buffer.BlockCopy(uuid, 0, carga, 4, uuid.Length);
            return CallInvoker.BlockingUnaryCall(MetodoConsultarEstadoComun, null, new CallOptions(cancellationToken: ct), carga);
        }
    }

    private sealed class UnidadDeTrabajoConCambioEnSecuencial(
        IUnidadDeTrabajo interno,
        Action alEntrarASecuencial) : IUnidadDeTrabajo
    {
        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) =>
            interno.YaProcesado(comandoId, ct);

        public Task<SICAFIN.Dominio.Comun.Resultado<ComandoProcesado?>> YaProcesado(
            Guid comandoId,
            string operacionEsperada,
            CancellationToken ct = default) =>
            interno.YaProcesado(comandoId, operacionEsperada, ct);

        public Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default) =>
            interno.Iniciar(ct);

        public async Task<SICAFIN.Dominio.Comun.Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<SICAFIN.Dominio.Comun.Resultado<T>>> registroSecuencial,
            CancellationToken ct = default)
        {
            await transaccionRechazada.Deshacer(CancellationToken.None);
            await transaccionRechazada.DisposeAsync();
            alEntrarASecuencial();
            await using var txSecuencial = await interno.Iniciar(CancellationToken.None);
            return await registroSecuencial(txSecuencial, CancellationToken.None);
        }
    }

    private sealed class RepositorioUsuarioCambioHash(
        IUsuarioRepositorio interno,
        List<string> traza,
        IReadOnlyList<string> hashesPorLectura) : IUsuarioRepositorio
    {
        private int _indice;

        public async Task<Usuario?> ObtenerPorNombreUsuario(string nombreUsuario, CancellationToken ct = default)
        {
            traza.Add("ObtenerSinTx");
            var real = await interno.ObtenerPorNombreUsuario(nombreUsuario, ct);
            return ClonarConHash(real);
        }

        public async Task<Usuario?> ObtenerPorNombreUsuario(
            ITransaccionUnidadDeTrabajo transaccion,
            string nombreUsuario,
            CancellationToken ct = default)
        {
            traza.Add("ObtenerEnTx");
            var real = await interno.ObtenerPorNombreUsuario(transaccion, nombreUsuario, ct);
            return ClonarConHash(real);
        }

        public Task ActualizarEstado(ITransaccionUnidadDeTrabajo transaccion, Usuario usuario, CancellationToken ct = default) =>
            interno.ActualizarEstado(transaccion, usuario, ct);

        private Usuario? ClonarConHash(Usuario? original)
        {
            if (original is null)
            {
                return null;
            }

            var idx = Math.Min(Interlocked.Increment(ref _indice) - 1, hashesPorLectura.Count - 1);
            return new Usuario(
                original.UsuarioId,
                original.PersonaId,
                original.NombreUsuario,
                hashesPorLectura[idx],
                original.SegundoFactorActivo,
                original.Estado,
                original.FechaAlta,
                original.FechaBaja,
                original.EsPersonaNatural);
        }
    }

    private sealed class DerivadorEspia(IDerivadorClaves interno, List<string> traza) : IDerivadorClaves
    {
        public string Derivar(string contrasenia) => interno.Derivar(contrasenia);

        public bool Verificar(string contrasenia, string hashAlmacenado)
        {
            traza.Add("Verificar");
            return interno.Verificar(contrasenia, hashAlmacenado);
        }
    }

    private static readonly Method<byte[], byte[]> MetodoIniciarSesion = new(
        MethodType.Unary,
        "sicafin.d13.v1.ServicioSeguridadYAdministracion",
        "IniciarSesion",
        Marshallers.Create(static b => b, static b => b),
        Marshallers.Create(static b => b, static b => b));

    private sealed class ClienteSeguridadCrudo : ClientBase<ClienteSeguridadCrudo>
    {
        public ClienteSeguridadCrudo(CallInvoker invocador) : base(invocador)
        {
        }

        private ClienteSeguridadCrudo(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClienteSeguridadCrudo NewInstance(ClientBaseConfiguration configuration) => new(configuration);

        public byte[] IniciarSesion(Guid comandoId, string usuario, string contrasenia, string dispositivo)
        {
            var uuid = Encoding.UTF8.GetBytes(comandoId.ToString("D"));
            var userBytes = Encoding.UTF8.GetBytes(usuario);
            var passBytes = Encoding.UTF8.GetBytes(contrasenia);
            var dispBytes = Encoding.UTF8.GetBytes(dispositivo);

            using var ms = new MemoryStream();
            ms.WriteByte(0x0A);
            ms.WriteByte((byte)(2 + uuid.Length));
            ms.WriteByte(0x0A);
            ms.WriteByte((byte)uuid.Length);
            ms.Write(uuid);

            ms.WriteByte(0x12);
            ms.WriteByte((byte)userBytes.Length);
            ms.Write(userBytes);

            ms.WriteByte(0x1A);
            ms.WriteByte((byte)passBytes.Length);
            ms.Write(passBytes);

            ms.WriteByte(0x2A);
            ms.WriteByte((byte)dispBytes.Length);
            ms.Write(dispBytes);

            return CallInvoker.BlockingUnaryCall(MetodoIniciarSesion, null, new CallOptions(), ms.ToArray());
        }
    }

    private sealed class ProveedorLogsTexto(ConcurrentQueue<string> salida) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new LoggerTexto(salida);

        public void Dispose()
        {
        }

        private sealed class LoggerTexto(ConcurrentQueue<string> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                destino.Enqueue(formatter(state, exception));
        }
    }
}
