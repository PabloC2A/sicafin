using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Globalization;
using System.Text;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Operacion;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Utilidades administrativas explícitas de línea de comandos para aprovisionamiento local y despliegue
/// (<c>--inicializar-base</c>, <c>--migrar-base</c>, <c>--crear-administrador-inicial</c> y <c>--huella-spki</c>), sin iniciar Kestrel.
/// </summary>
internal static class HerramientasConsola
{
    internal static async Task<(bool Ejecutado, int CodigoSalida)> IntentarEjecutarAsync(
        string[] args,
        TextReader? entradaContrasenia = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Any(static a => string.Equals(a, "--inicializar-base", StringComparison.OrdinalIgnoreCase)))
        {
            return (true, EjecutarInicializarBase(args));
        }

        if (args.Any(static a => string.Equals(a, "--migrar-base", StringComparison.OrdinalIgnoreCase)))
        {
            var codigo = await EjecutarMigrarBaseAsync(args, ct).ConfigureAwait(false);
            return (true, codigo);
        }

        if (args.Any(static a => string.Equals(a, "--crear-administrador-inicial", StringComparison.OrdinalIgnoreCase)))
        {
            var codigo = await EjecutarCrearAdministradorInicialAsync(args, entradaContrasenia, ct).ConfigureAwait(false);
            return (true, codigo);
        }

        if (args.Any(static a => string.Equals(a, "--huella-spki", StringComparison.OrdinalIgnoreCase)))
        {
            return (true, EjecutarHuellaSpki(args));
        }

        return (false, 0);
    }

    internal static string CalcularHuellaSpkiDesdeArchivo(string rutaCertificado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaCertificado);
        var ruta = Path.GetFullPath(rutaCertificado);
        if (!File.Exists(ruta))
        {
            throw new FileNotFoundException("No se encontró el archivo de certificado público indicado.", ruta);
        }

        using var certificado = X509CertificateLoader.LoadCertificateFromFile(ruta);
        var spki = certificado.PublicKey.ExportSubjectPublicKeyInfo();
        return Convert.ToHexStringLower(SHA256.HashData(spki));
    }

    private static int EjecutarInicializarBase(string[] args)
    {
        var configuracion = ConstruirConfiguracionCli(args, "--inicializar-base");
        var rutaSemilla = configuracion["Semilla"];
        var rutaBase = configuracion["Datos:RutaBase"];
        var claveBase = configuracion["Datos:ClaveBase"];
        var proteccionTexto = configuracion["Datos:Proteccion"] ?? nameof(ProteccionClave.Dpapi);
        var entorno = configuracion["environment"]
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environments.Production;

        if (string.IsNullOrWhiteSpace(rutaBase))
        {
            Console.Error.WriteLine("Uso: SICAFIN.Servicio --inicializar-base --Datos:RutaBase=<destino> --Datos:ClaveBase=<clave> [--Datos:Proteccion=Dpapi|Ninguna] [--Semilla=<ruta>]");
            return 2;
        }

        var proteccionNormalizada = proteccionTexto.Trim();
        if (!Enum.GetNames<ProteccionClave>().Any(n => string.Equals(n, proteccionNormalizada, StringComparison.OrdinalIgnoreCase))
            || !Enum.TryParse<ProteccionClave>(proteccionNormalizada, ignoreCase: true, out var proteccion))
        {
            Console.Error.WriteLine("Valor no válido en Datos:Proteccion; use 'Dpapi' o 'Ninguna'.");
            return 2;
        }

        if (proteccion == ProteccionClave.Ninguna
            && !string.Equals(entorno, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("No se permite Datos:Proteccion=Ninguna fuera del entorno Development; proteja Datos:ClaveBase con DPAPI.");
            return 2;
        }

        var opciones = new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = claveBase,
            Proteccion = proteccion,
            VersionEsquemaEsperada = configuracion.GetValue("Datos:VersionEsquemaEsperada", FabricaConexiones.VersionEsquemaActual),
        };

        if (string.IsNullOrWhiteSpace(rutaSemilla))
        {
            FabricaConexiones.InicializarBaseCifrada(opciones);
        }
        else
        {
            FabricaConexiones.InicializarBaseCifradaDesdeSemilla(rutaSemilla, opciones);
        }

        Console.WriteLine($"Base cifrada SQLite3MC inicializada y verificada en: {Path.GetFullPath(rutaBase)}");
        return 0;
    }

    private static async Task<int> EjecutarMigrarBaseAsync(string[] args, CancellationToken ct)
    {
        var configuracion = ConstruirConfiguracionCli(args, "--migrar-base");
        var rutaBase = configuracion["Datos:RutaBase"];
        var claveBase = configuracion["Datos:ClaveBase"];
        var proteccionTexto = configuracion["Datos:Proteccion"] ?? nameof(ProteccionClave.Dpapi);
        var entorno = configuracion["environment"]
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environments.Production;

        if (string.IsNullOrWhiteSpace(rutaBase))
        {
            Console.Error.WriteLine("Uso: SICAFIN.Servicio --migrar-base --Datos:RutaBase=<ruta> --Datos:ClaveBase=<clave> [--Datos:Proteccion=Dpapi|Ninguna]");
            return 2;
        }

        var proteccionNormalizada = proteccionTexto.Trim();
        if (!Enum.GetNames<ProteccionClave>().Any(n => string.Equals(n, proteccionNormalizada, StringComparison.OrdinalIgnoreCase))
            || !Enum.TryParse<ProteccionClave>(proteccionNormalizada, ignoreCase: true, out var proteccion))
        {
            Console.Error.WriteLine("Valor no válido en Datos:Proteccion; use 'Dpapi' o 'Ninguna'.");
            return 2;
        }

        if (proteccion == ProteccionClave.Ninguna
            && !string.Equals(entorno, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("No se permite Datos:Proteccion=Ninguna fuera del entorno Development; proteja Datos:ClaveBase con DPAPI.");
            return 2;
        }

        var versionObjetivo = configuracion.GetValue("Datos:VersionEsquemaEsperada", FabricaConexiones.VersionEsquemaActual);
        var opciones = new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = claveBase,
            Proteccion = proteccion,
            VersionEsquemaEsperada = versionObjetivo,
        };

        try
        {
            var fabrica = new FabricaConexiones(opciones, static () => Guid.Parse("01920000-0000-7000-8000-000000000001"));
            var arranque = fabrica.VerificarArranque();
            if (arranque.Estado == EstadoArranque.Fallido)
            {
                Console.Error.WriteLine($"E-DAT-ARRANQUE: {string.Join(" | ", arranque.Fallas)}");
                return 2;
            }

            var carpetaRespaldos = configuracion["Datos:RutaRespaldos"]
                ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(rutaBase))!, "respaldos-migracion");

            var actualizadorConsulta = new ActualizadorBase(fabrica);
            var versionAntes = await actualizadorConsulta.ObtenerVersionActual(ct).ConfigureAwait(false);
            if (versionAntes >= versionObjetivo)
            {
                Console.WriteLine($"La base ya se encuentra en la versión de esquema {versionAntes} (esperada {versionObjetivo}).");
                return 0;
            }

            var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
                fabrica,
                versionObjetivo,
                carpetaRespaldos,
                TimeProvider.System,
                ct).ConfigureAwait(false);
            if (!resultado.Exito)
            {
                Console.Error.WriteLine($"{resultado.CodigoError}: {resultado.MensajeError}");
                return 2;
            }

            Console.WriteLine($"Base SQLite3MC migrada correctamente de versión {versionAntes} a {versionObjetivo} (respaldo previo: {resultado.RutaRespaldoPrevio}).");
            return 0;
        }
        catch (ErrorConexion ex)
        {
            Console.Error.WriteLine($"E-DAT-CONEXION: {ex.Message}");
            return 2;
        }
    }

    private static async Task<int> EjecutarCrearAdministradorInicialAsync(
        string[] args,
        TextReader? entradaContrasenia,
        CancellationToken ct)
    {
        var omitirSiYaExiste = args.Any(static a => string.Equals(a, "--OmitirSiYaExiste", StringComparison.OrdinalIgnoreCase));
        var incluirOperadorIntegral = args.Any(static a =>
            string.Equals(a, "--OperadorIntegral", StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, "--OperadorIntegral=true", StringComparison.OrdinalIgnoreCase));
        var filtrados = FiltrarBanderas(args, "--crear-administrador-inicial", "--OmitirSiYaExiste", "--OperadorIntegral", "--OperadorIntegral=true", "--OperadorIntegral=false");

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = filtrados,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        RutasOperativas.RegistrarConfiguracionExterna(builder.Configuration, builder.Environment);

        if (!string.IsNullOrEmpty(builder.Configuration["Contrasenia"]) || !string.IsNullOrEmpty(builder.Configuration["Password"]))
        {
            Console.Error.WriteLine("Por seguridad no se acepta --Contrasenia en argumentos de línea de comandos; ingrésela por entrada estándar (stdin) o de forma interactiva.");
            return 2;
        }

        var usuario = builder.Configuration["Usuario"];
        var identificacion = builder.Configuration["Identificacion"];
        var tipoIdentificacion = builder.Configuration["TipoIdentificacion"] ?? "P";
        var nombres = builder.Configuration["Nombres"];
        var apellidos = builder.Configuration["Apellidos"];
        var genero = builder.Configuration["Genero"];
        var estadoCivil = builder.Configuration["EstadoCivil"];
        var nacionalidad = builder.Configuration["Nacionalidad"];
        var paisNacimiento = builder.Configuration["PaisNacimiento"];
        var nivelInstruccion = builder.Configuration["NivelInstruccion"];
        var actividadSujeto = builder.Configuration["ActividadSujeto"];
        var actividadEconomica = builder.Configuration["ActividadEconomica"];
        var pepTexto = builder.Configuration["EsPep"];

        if (string.IsNullOrWhiteSpace(usuario)
            || string.IsNullOrWhiteSpace(identificacion)
            || string.IsNullOrWhiteSpace(nombres)
            || string.IsNullOrWhiteSpace(apellidos)
            || string.IsNullOrWhiteSpace(genero)
            || string.IsNullOrWhiteSpace(estadoCivil)
            || string.IsNullOrWhiteSpace(nacionalidad)
            || string.IsNullOrWhiteSpace(paisNacimiento)
            || string.IsNullOrWhiteSpace(nivelInstruccion)
            || string.IsNullOrWhiteSpace(actividadSujeto)
            || string.IsNullOrWhiteSpace(actividadEconomica)
            || !DateOnly.TryParseExact(builder.Configuration["FechaNacimiento"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaNacimiento)
            || fechaNacimiento == default
            || !long.TryParse(builder.Configuration["IngresoMensualCentavos"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ingresoMensualCentavos)
            || !bool.TryParse(builder.Configuration["EnRegistroEmprendimiento"], out var enRegistroEmprendimiento)
            || !(bool.TryParse(pepTexto, out _) || string.Equals(pepTexto, "desconocido", StringComparison.OrdinalIgnoreCase)))
        {
            Console.Error.WriteLine(
                "Uso: SICAFIN.Servicio --crear-administrador-inicial --Usuario=<login> --Identificacion=<id> " +
                "--Nombres=<nombres> --Apellidos=<apellidos> --FechaNacimiento=aaaa-MM-dd --Genero=<genero> " +
                "--EstadoCivil=<estado> --Nacionalidad=<nacionalidad> --PaisNacimiento=<pais> --NivelInstruccion=<nivel> " +
                "--ActividadSujeto=<actividad> --ActividadEconomica=<actividad> --IngresoMensualCentavos=<centavos> " +
                "--EnRegistroEmprendimiento=true|false --EsPep=true|false|desconocido " +
                "[--OrigenFondos=<origen>] [--RucPersonaNatural=<ruc>] [--TipoIdentificacion=C|P] [--OmitirSiYaExiste] " +
                "[--Datos:RutaBase=<ruta> --Datos:ClaveBase=<clave> --Datos:Proteccion=Dpapi|Ninguna]");
            return 2;
        }

        RegistroServicios.Registrar(builder.Services, builder.Configuration);

        using var host = builder.Build();
        await using var ambito = host.Services.CreateAsyncScope();

        var contrasenia = LeerContraseniaSegura(entradaContrasenia);
        if (contrasenia is null)
        {
            Console.Error.WriteLine("No se recibió una contraseña válida para el administrador inicial.");
            return 2;
        }

        var servicio = ambito.ServiceProvider.GetRequiredService<ServicioAprovisionarAdministradorInicial>();
        try
        {
            var respuesta = await servicio.RegistrarParaServicio(
                new RegistrarAdministradorInicialComando(
                    NombreUsuario: usuario,
                    Contrasenia: contrasenia,
                    Identificacion: identificacion,
                    Nombres: nombres,
                    Apellidos: apellidos,
                    FechaNacimiento: fechaNacimiento,
                    Genero: genero,
                    EstadoCivil: estadoCivil,
                    Nacionalidad: nacionalidad,
                    PaisNacimiento: paisNacimiento,
                    NivelInstruccion: nivelInstruccion,
                    ActividadSujeto: actividadSujeto,
                    ActividadEconomica: actividadEconomica,
                    IngresoMensualCentavos: ingresoMensualCentavos,
                    EnRegistroEmprendimiento: enRegistroEmprendimiento,
                    EsPep: bool.TryParse(pepTexto, out var esPep) ? esPep : null,
                    OrigenFondos: builder.Configuration["OrigenFondos"],
                    RucPersonaNatural: builder.Configuration["RucPersonaNatural"],
                    TipoIdentificacion: tipoIdentificacion,
                    OmitirSiYaExiste: omitirSiYaExiste,
                    IncluirOperadorIntegral: incluirOperadorIntegral),
                ct).ConfigureAwait(false);

            if (!respuesta.Exito)
            {
                Console.Error.WriteLine($"{respuesta.Error!.Codigo}: {respuesta.Error.Mensaje}");
                return string.Equals(respuesta.Error.Codigo, ServicioAprovisionarAdministradorInicial.CodigoYaExisteAdministrador, StringComparison.Ordinal)
                    ? 3
                    : 2;
            }

            var dto = respuesta.Datos!;
            if (dto.YaExistiaUsuarioHumano)
            {
                Console.WriteLine("La base ya cuenta con al menos un usuario humano registrado; no se realizaron cambios.");
                return 0;
            }

            Console.WriteLine($"Administrador inicial '{dto.NombreUsuario}' creado con rol ADMINISTRADOR_SISTEMA (id: {dto.UsuarioId}).");
            return 0;
        }
        catch (ErrorConexion ex)
        {
            Console.Error.WriteLine($"E-DAT-CONEXION: {ex.Message}");
            return 2;
        }
    }

    private static int EjecutarHuellaSpki(string[] args)
    {
        var configuracion = ConstruirConfiguracionCli(args, "--huella-spki");
        var ruta = configuracion["Certificado"];
        if (string.IsNullOrWhiteSpace(ruta))
        {
            Console.Error.WriteLine("Uso: SICAFIN.Servicio --huella-spki --Certificado=<ruta.cer>");
            return 2;
        }

        Console.WriteLine(CalcularHuellaSpkiDesdeArchivo(ruta));
        return 0;
    }

    private static string[] FiltrarBanderas(string[] args, params string[] banderasSinValor) =>
        args.Where(a => !banderasSinValor.Any(b => string.Equals(a, b, StringComparison.OrdinalIgnoreCase))).ToArray();

    private static IConfigurationRoot ConstruirConfiguracionCli(string[] args, params string[] banderasSinValor)
    {
        var filtrados = FiltrarBanderas(args, banderasSinValor);
        var preliminar = new ConfigurationBuilder().AddCommandLine(filtrados).Build();
        var entorno = preliminar["environment"]
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environments.Production;

        var builder = new ConfigurationBuilder();
        var rutaMaquina = RutasOperativas.ResolverRutaConfiguracionServicio(
            Environment.GetEnvironmentVariable(RutasOperativas.VariableConfiguracionServicio),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            string.Equals(entorno, Environments.Development, StringComparison.OrdinalIgnoreCase));

        if (rutaMaquina is not null)
        {
            builder.AddJsonFile(rutaMaquina, optional: false, reloadOnChange: false);
        }

        builder.AddCommandLine(filtrados);
        return builder.Build();
    }

    private static string? LeerContraseniaSegura(TextReader? entradaContrasenia)
    {
        if (entradaContrasenia is not null)
        {
            return entradaContrasenia.ReadLine();
        }

        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine();
        }

        var primera = LeerClaveOcultaConsola($"Contraseña del administrador inicial (mínimo {ServicioAprovisionarAdministradorInicial.LongitudMinimaContrasenia} caracteres): ");
        var confirmacion = LeerClaveOcultaConsola("Confirme la contraseña: ");
        if (!string.Equals(primera, confirmacion, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Las contraseñas ingresadas no coinciden.");
            return null;
        }

        return primera;
    }

    private static string LeerClaveOcultaConsola(string indicador)
    {
        Console.Write(indicador);
        var buffer = new StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return buffer.ToString();
            }

            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                }

                continue;
            }

            if (!char.IsControl(tecla.KeyChar))
            {
                buffer.Append(tecla.KeyChar);
            }
        }
    }
}
