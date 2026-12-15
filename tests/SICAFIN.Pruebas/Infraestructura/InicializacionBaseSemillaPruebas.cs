using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "Integracion")]
public sealed class InicializacionBaseSemillaPruebas : BaseDePrueba
{
    [Fact]
    public void InicializarBaseCifrada_DesdeEsquemaEmbebidoSinBinario_CifraVerificaArranqueYRechazaSobrescritura()
    {
        var destino = Path.Combine(CarpetaTemporal, "caja-desde-embebido.db");
        var clave = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var opciones = new OpcionesConexion
        {
            RutaBase = destino,
            ClaveBase = clave,
            Proteccion = ProteccionClave.Ninguna,
        };

        FabricaConexiones.InicializarBaseCifrada(opciones);

        Assert.True(File.Exists(destino));
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(destino));

        var fabrica = new FabricaConexiones(opciones, static () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var errorSobrescritura = Assert.Throws<ErrorConexion>(() =>
            FabricaConexiones.InicializarBaseCifrada(opciones));
        Assert.Contains("ya existe", errorSobrescritura.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InicializarBaseCifradaDesdeSemilla_CifraVerificaArranqueYRechazaSobrescritura()
    {
        var destino = Path.Combine(CarpetaTemporal, "caja-operativa.db");
        var clave = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var opciones = new OpcionesConexion
        {
            RutaBase = destino,
            ClaveBase = clave,
            Proteccion = ProteccionClave.Ninguna,
        };

        FabricaConexiones.InicializarBaseCifradaDesdeSemilla(RutaBase, opciones);

        Assert.True(File.Exists(destino));
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(destino));

        var fabrica = new FabricaConexiones(opciones, static () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var errorSobrescritura = Assert.Throws<ErrorConexion>(() =>
            FabricaConexiones.InicializarBaseCifradaDesdeSemilla(RutaBase, opciones));
        Assert.Contains("ya existe", errorSobrescritura.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HerramientasConsola_CalcularHuellaSpkiDesdeArchivo_RetornaSha256HexDe64Caracteres()
    {
        using var rsa = RSA.Create(2048);
        var solicitud = new CertificateRequest("CN=SICAFIN CA Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = solicitud.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var rutaCer = Path.Combine(CarpetaTemporal, "ca-prueba.cer");
        File.WriteAllBytes(rutaCer, cert.RawData);

        var huella = HerramientasConsola.CalcularHuellaSpkiDesdeArchivo(rutaCer);
        var esperada = Convert.ToHexStringLower(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo()));

        Assert.Equal(64, huella.Length);
        Assert.Equal(esperada, huella);
    }

    [Fact]
    public async Task HerramientasConsola_InicializarBase_RechazaProteccionNingunaFueraDeDevelopmentYValoresNumericos()
    {
        var destino = Path.Combine(CarpetaTemporal, "rechazada.db");

        var (ejecutadoProd, codigoProd) = await HerramientasConsola.IntentarEjecutarAsync(
            [
                "--inicializar-base",
                $"--Semilla={RutaBase}",
                $"--Datos:RutaBase={destino}",
                "--Datos:ClaveBase=clave-prueba",
                "--Datos:Proteccion=Ninguna",
            ], ct: TestContext.Current.CancellationToken);

        Assert.True(ejecutadoProd);
        Assert.Equal(2, codigoProd);
        Assert.False(File.Exists(destino));

        var (ejecutadoNum, codigoNum) = await HerramientasConsola.IntentarEjecutarAsync(
            [
                "--inicializar-base",
                $"--Semilla={RutaBase}",
                $"--Datos:RutaBase={destino}",
                "--Datos:ClaveBase=clave-prueba",
                "--Datos:Proteccion=1",
                "--environment=Development",
            ], ct: TestContext.Current.CancellationToken);

        Assert.True(ejecutadoNum);
        Assert.Equal(2, codigoNum);
        Assert.False(File.Exists(destino));
    }

    [Fact]
    public async Task HerramientasConsola_CrearAdministradorInicial_AprovisionaPermiteIniciarSesionYBloqueaSegundoIntento()
    {
        var destino = Path.Combine(CarpetaTemporal, "caja-bootstrap.db");
        var claveBase = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        FabricaConexiones.InicializarBaseCifradaDesdeSemilla(
            RutaBase,
            new OpcionesConexion
            {
                RutaBase = destino,
                ClaveBase = claveBase,
                Proteccion = ProteccionClave.Ninguna,
            });

        string[] baseArgs =
        [
            "--crear-administrador-inicial",
            "--environment=Development",
            $"--Datos:RutaBase={destino}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
            "--Usuario=admin.caja",
            "--Nombres=Administrador",
            "--Apellidos=Caja Comunal",
        ];

        // Los datos personales no proporcionados no deben reemplazarse por valores inventados.
        using (var entradaSinPerfil = new StringReader("ClaveFuerte#2026!"))
        {
            var (_, codigoSinPerfil) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--TipoIdentificacion=P", "--Identificacion=ADM-0001"],
                entradaSinPerfil, TestContext.Current.CancellationToken);
            Assert.Equal(2, codigoSinPerfil);
        }

        // Datos exclusivamente sintéticos para el administrador de esta base temporal.
        baseArgs =
        [
            .. baseArgs,
            "--FechaNacimiento=1988-04-18",
            "--Genero=NO_ESPECIFICA",
            "--EstadoCivil=CASADO",
            "--Nacionalidad=ECUATORIANA",
            "--PaisNacimiento=ECU",
            "--NivelInstruccion=SUPERIOR",
            "--ActividadSujeto=ADMINISTRACION",
            "--ActividadEconomica=ACTIVIDADES_FINANCIERAS",
            "--IngresoMensualCentavos=123456",
            "--EnRegistroEmprendimiento=false",
            "--EsPep=false",
        ];

        // 1. Rechaza contraseña pasada por argumentos de línea de comandos (sin fuga en Win32_Process).
        var (_, codigoArgClave) = await HerramientasConsola.IntentarEjecutarAsync(
            [.. baseArgs, "--TipoIdentificacion=P", "--Identificacion=ADM-0001", "--Contrasenia=ClaveProhibidaEnArgs!"], ct: TestContext.Current.CancellationToken);
        Assert.Equal(2, codigoArgClave);

        // 2. Rechaza contraseña débil (< 12 caracteres, OWASP ASVS 5.0 V6).
        using (var claveCorta = new StringReader("corta123"))
        {
            var (_, codigoCorta) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--TipoIdentificacion=P", "--Identificacion=ADM-0001"],
                claveCorta, TestContext.Current.CancellationToken);
            Assert.Equal(2, codigoCorta);
        }

        // 3. Rechaza cédula ecuatoriana inválida (dígito verificador Módulo 10 vía Persona.Crear).
        using (var claveValida = new StringReader("ClaveFuerte#2026!"))
        {
            var (_, codigoCedulaInvalida) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--TipoIdentificacion=C", "--Identificacion=1234567890"],
                claveValida, TestContext.Current.CancellationToken);
            Assert.Equal(2, codigoCedulaInvalida);
        }

        // 4. Crea administrador inicial válido por stdin (primera y única vez).
        const string contraseniaAdmin = "ClaveInicialSegura#2026!";
        using (var entradaOk = new StringReader(contraseniaAdmin))
        {
            var (ejecutado, codigoOk) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--TipoIdentificacion=P", "--Identificacion=ADM-0001"],
                entradaOk, TestContext.Current.CancellationToken);
            Assert.True(ejecutado);
            Assert.Equal(0, codigoOk);
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            static () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using (var conexion = fabrica.AbrirAdministracionTecnica())
        using (var consulta = conexion.CreateCommand())
        {
            consulta.CommandText = "SELECT fecha_nacimiento, estado_civil, ingreso_mensual, es_pep FROM per_persona WHERE identificacion = 'ADM-0001'";
            using var resultado = consulta.ExecuteReader();
            Assert.True(resultado.Read());
            Assert.Equal("1988-04-18", resultado.GetString(0));
            Assert.Equal("CASADO", resultado.GetString(1));
            Assert.Equal(123456L, resultado.GetInt64(2));
            Assert.Equal(0L, resultado.GetInt64(3));
            Assert.False(resultado.Read());
        }

        // 5. Bloquea segundo aprovisionamiento (un solo uso -> código 3) y soporta --OmitirSiYaExiste (-> código 0).
        using (var segunda = new StringReader("OtraClaveSegura#2026!"))
        {
            var (_, codigoDuplicado) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--Usuario=admin.segundo", "--TipoIdentificacion=P", "--Identificacion=ADM-0002"],
                segunda, TestContext.Current.CancellationToken);
            Assert.Equal(3, codigoDuplicado);
        }

        using (var omitida = new StringReader("OtraClaveSegura#2026!"))
        {
            var (_, codigoOmitido) = await HerramientasConsola.IntentarEjecutarAsync(
                [.. baseArgs, "--OmitirSiYaExiste", "--Usuario=admin.segundo", "--TipoIdentificacion=P", "--Identificacion=ADM-0002"],
                omitida, TestContext.Current.CancellationToken);
            Assert.Equal(0, codigoOmitido);
        }

        // 6. Prueba real de inicio de sesión y verificación de cadena SHA-256 de bitácora sobre la base cifrada.
        var hostBuilder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args =
            [
                "--environment=Development",
                $"--Datos:RutaBase={destino}",
                $"--Datos:ClaveBase={claveBase}",
                "--Datos:Proteccion=Ninguna",
            ],
        });
        hostBuilder.Logging.ClearProviders();
        RegistroServicios.Registrar(hostBuilder.Services, hostBuilder.Configuration);

        using var host = hostBuilder.Build();
        await using var ambito = host.Services.CreateAsyncScope();

        var login = ambito.ServiceProvider.GetRequiredService<ServicioIniciarSesion>();
        var sesion = await login.IniciarSesion(
            new IniciarSesionComando(
                Guid.CreateVersion7(),
                "admin.caja",
                contraseniaAdmin,
                "127.0.0.1",
                "PruebaBootstrap/1.0"),
            TestContext.Current.CancellationToken);

        Assert.True(sesion.EsExito, sesion.EsFallo ? $"{sesion.Error.Codigo}: {sesion.Error.Mensaje}" : null);
        Assert.Equal("admin.caja", sesion.Valor.NombreUsuario);
        Assert.False(string.IsNullOrWhiteSpace(sesion.Valor.TokenSesion));
        Assert.Contains(Rol.NombreAdministradorSistema, sesion.Valor.Roles);
        Assert.Contains(Rol.PermisoAdministrarUsuariosYRoles, sesion.Valor.Permisos);

        var bitacora = ambito.ServiceProvider.GetRequiredService<IBitacora>();
        var integridad = await bitacora.VerificarCadena(TestContext.Current.CancellationToken);
        Assert.True(integridad.EsExito);
        Assert.True(integridad.Valor);
    }

    [Fact]
    public void RutasOperativas_SeparaProgramDataEnProduccionRespetaPrecedenciaCliYNoContaminaDevelopment()
    {
        var programData = Path.Combine(CarpetaTemporal, "ProgramData");
        var rutaServicioJson = Path.Combine(programData, "SICAFIN", "configuracion", "servicio", "servicio.json");
        Directory.CreateDirectory(Path.GetDirectoryName(rutaServicioJson)!);
        File.WriteAllText(
            rutaServicioJson,
            """
            {
              "Datos": {
                "RutaBase": "C:\\ProgramData\\SICAFIN\\datos\\caja.db"
              },
              "Kestrel": {
                "Endpoints": {
                  "GrpcTls": {
                    "Url": "https://192.168.10.20:5443"
                  }
                }
              }
            }
            """);

        // En Development no carga ProgramData por defecto (evita contaminar dev/pruebas).
        Assert.Null(RutasOperativas.ResolverRutaConfiguracionServicio(null, programData, esDesarrollo: true));

        // En Production resuelve servicio.json desde ProgramData.
        Assert.Equal(
            rutaServicioJson,
            RutasOperativas.ResolverRutaConfiguracionServicio(null, programData, esDesarrollo: false));

        // Variable explícita inexistente falla rápido (Fail Fast).
        Assert.Throws<InvalidOperationException>(() =>
            RutasOperativas.ResolverRutaConfiguracionServicio(
                Path.Combine(CarpetaTemporal, "inexistente.json"),
                programData,
                esDesarrollo: true));

        // Precedencia real en WebApplication.CreateBuilder: appsettings.json < servicio.json < argumentos CLI.
        var contentRoot = Path.Combine(CarpetaTemporal, "app-bin");
        Directory.CreateDirectory(contentRoot);
        File.WriteAllText(
            Path.Combine(contentRoot, "appsettings.json"),
            """
            {
              "Logging": {
                "LogLevel": {
                  "Default": "Information"
                }
              },
              "Kestrel": {
                "Endpoints": {
                  "GrpcTls": {
                    "Url": "https://desde-appsettings:5443"
                  }
                }
              }
            }
            """);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = ["--Datos:RutaBase=C:\\override\\cli.db"],
            ContentRootPath = contentRoot,
            EnvironmentName = Environments.Production,
        });
        RutasOperativas.RegistrarConfiguracionExterna(
            builder.Configuration,
            builder.Environment,
            leerVariableEntorno: static _ => null,
            rutaProgramData: programData);

        Assert.Equal("Information", builder.Configuration["Logging:LogLevel:Default"]);
        Assert.Equal("https://192.168.10.20:5443", builder.Configuration["Kestrel:Endpoints:GrpcTls:Url"]);
        Assert.Equal(@"C:\override\cli.db", builder.Configuration["Datos:RutaBase"]);
    }
}
