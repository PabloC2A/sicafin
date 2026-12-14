using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Identidad;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando de aprovisionamiento de un solo uso del primer administrador humano del sistema.</summary>
public sealed record RegistrarAdministradorInicialComando(
    string NombreUsuario,
    string Contrasenia,
    string Identificacion,
    string Nombres,
    string Apellidos,
    DateOnly FechaNacimiento,
    string Genero,
    string EstadoCivil,
    string Nacionalidad,
    string PaisNacimiento,
    string NivelInstruccion,
    string ActividadSujeto,
    string ActividadEconomica,
    long IngresoMensualCentavos,
    bool EnRegistroEmprendimiento,
    bool? EsPep,
    string? OrigenFondos,
    string? RucPersonaNatural,
    string TipoIdentificacion = "P",
    bool OmitirSiYaExiste = false,
    bool IncluirOperadorIntegral = false);

/// <summary>Proyección libre de secretos y tipos de dominio del administrador inicial aprovisionado.</summary>
public sealed record AdministradorInicialDto(
    bool Creado,
    bool YaExistiaUsuarioHumano,
    Guid? UsuarioId,
    string? NombreUsuario);

/// <summary>
/// Caso de uso de puesta en marcha inicial: crea el primer usuario humano con rol
/// <c>ADMINISTRADOR_SISTEMA</c> reutilizando <see cref="Persona.Crear(DatosIdentidadPersona, DatosPerfilSocioeconomicoPersona, DateTimeOffset)"/>,
/// <see cref="Usuario.Crear"/>, <see cref="Usuario.AsignarRol"/> y los repositorios existentes bajo
/// la sesión de instalación (<see cref="ISesion.AmbitoSistema"/>). Falla rápido si ya existe
/// cualquier usuario humano (un solo uso).
/// </summary>
public sealed class ServicioAprovisionarAdministradorInicial
{
    /// <summary>Longitud mínima de contraseña exigida por OWASP ASVS 5.0 V6.</summary>
    public const int LongitudMinimaContrasenia = 12;

    /// <summary>Longitud máxima de contraseña permitida.</summary>
    public const int LongitudMaximaContrasenia = 256;

    /// <summary>Código funcional cuando la base ya cuenta con al menos un usuario humano.</summary>
    public const string CodigoYaExisteAdministrador = "E-SEG-ADMIN-INICIAL-EXISTE";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IPersonaRepositorio _personas;
    private readonly IUsuarioAdministracionRepositorio _usuarios;
    private readonly IUsuarioAccesoRepositorio _acceso;
    private readonly IDerivadorClaves _derivadorClaves;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el caso de uso de aprovisionamiento del administrador inicial.</summary>
    public ServicioAprovisionarAdministradorInicial(
        IUnidadDeTrabajo unidadDeTrabajo,
        IPersonaRepositorio personas,
        IUsuarioAdministracionRepositorio usuarios,
        IUsuarioAccesoRepositorio acceso,
        IDerivadorClaves derivadorClaves,
        ISesion sesion,
        TimeProvider reloj,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(acceso);
        ArgumentNullException.ThrowIfNull(derivadorClaves);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _personas = personas;
        _usuarios = usuarios;
        _acceso = acceso;
        _derivadorClaves = derivadorClaves;
        _sesion = sesion;
        _reloj = reloj;
        _traductorErrores = traductorErrores;
    }

    /// <summary>Ejecuta <see cref="Registrar"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<AdministradorInicialDto>> RegistrarParaServicio(
        RegistrarAdministradorInicialComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Registrar(comando, ct).ConfigureAwait(false));

    /// <summary>
    /// Crea atómicamente la persona natural, el usuario con hash Argon2id PHC y su rol
    /// <c>ADMINISTRADOR_SISTEMA</c> únicamente si la base aún no posee usuarios humanos.
    /// </summary>
    public async Task<Resultado<AdministradorInicialDto>> Registrar(
        RegistrarAdministradorInicialComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.FechaNacimiento == default)
        {
            return Error.Funcional("E-PER-DATOS-OBLIGATORIOS", "Ingrese la fecha de nacimiento del administrador inicial.");
        }

        if (string.IsNullOrWhiteSpace(comando.Contrasenia)
            || comando.Contrasenia.Length < LongitudMinimaContrasenia
            || comando.Contrasenia.Length > LongitudMaximaContrasenia)
        {
            return Error.Funcional(
                "E-SEG-CREDENCIALES",
                $"La contraseña del administrador inicial debe tener entre {LongitudMinimaContrasenia} y {LongitudMaximaContrasenia} caracteres.");
        }

        var ahoraUtc = _reloj.GetUtcNow();
        var personaId = Guid.CreateVersion7();
        var personaResultado = Persona.Crear(
            new DatosIdentidadPersona(
                PersonaId: personaId,
                TipoPersona: "N",
                TipoIdentificacion: comando.TipoIdentificacion,
                Identificacion: comando.Identificacion,
                Nombres: comando.Nombres,
                Apellidos: comando.Apellidos,
                RazonSocial: null,
                FechaNacimiento: comando.FechaNacimiento,
                Genero: comando.Genero,
                EstadoCivil: comando.EstadoCivil),
            new DatosPerfilSocioeconomicoPersona(
                Nacionalidad: comando.Nacionalidad,
                PaisNacimiento: comando.PaisNacimiento,
                NivelInstruccion: comando.NivelInstruccion,
                ActividadSujeto: comando.ActividadSujeto,
                ActividadEconomica: comando.ActividadEconomica,
                IngresoMensual: Dinero.DeCentavos(comando.IngresoMensualCentavos),
                OrigenFondos: comando.OrigenFondos,
                RucPersonaNatural: comando.RucPersonaNatural,
                EnRegistroEmprendimiento: comando.EnRegistroEmprendimiento,
                EsPep: comando.EsPep),
            ahoraUtc);

        if (personaResultado.EsFallo)
        {
            return personaResultado.Error;
        }

        // Pre-verificación en solo lectura para evitar derivar Argon2id (64 MiB) si ya existe administrador.
        if (await _usuarios.ExistenUsuariosHumanos(ct).ConfigureAwait(false))
        {
            return ResponderUsuarioExistente(comando.OmitirSiYaExiste);
        }

        var hashClave = _derivadorClaves.Derivar(comando.Contrasenia);
        var usuarioId = Guid.CreateVersion7();

        // Validar reglas de dominio de Usuario antes de abrir BEGIN IMMEDIATE.
        var validacionPrevia = Usuario.Crear(
            usuarioId,
            personaId,
            comando.NombreUsuario,
            hashClave,
            FechaInstitucional.DesdeUtc(ahoraUtc));
        if (validacionPrevia.EsFallo)
        {
            return validacionPrevia.Error;
        }

        using var ambitoSistema = _sesion.AmbitoSistema();
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            if (await _usuarios.ExistenUsuariosHumanos(tx, ct).ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResponderUsuarioExistente(comando.OmitirSiYaExiste);
            }

            var fechaOperativa = await _acceso.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                ?? FechaInstitucional.DesdeUtc(ahoraUtc);

            var usuarioResultado = Usuario.Crear(
                usuarioId,
                personaId,
                comando.NombreUsuario,
                hashClave,
                fechaOperativa);
            if (usuarioResultado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return usuarioResultado.Error;
            }

            var usuario = usuarioResultado.Valor;
            var asignacionResultado = usuario.AsignarRol(
                Rol.AdministradorSistemaId,
                desde: fechaOperativa,
                hasta: null,
                asignadoPor: Usuario.UsuarioSistemaId,
                rolesIncompatibles: new HashSet<Guid>());
            if (asignacionResultado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return asignacionResultado.Error;
            }

            await _personas.Insertar(tx, personaResultado.Valor, ct).ConfigureAwait(false);
            await _usuarios.Insertar(tx, usuario, ct).ConfigureAwait(false);
            await _usuarios.GuardarAsignacionRol(tx, usuario.UsuarioId, asignacionResultado.Valor, ct).ConfigureAwait(false);

            if (comando.IncluirOperadorIntegral)
            {
                var rolOperadorIntegralId = Guid.Parse("01920000-0000-7000-8000-00000000a100");
                var asignacionIntegral = usuario.AsignarRol(
                    rolOperadorIntegralId,
                    desde: fechaOperativa,
                    hasta: null,
                    asignadoPor: Usuario.UsuarioSistemaId,
                    rolesIncompatibles: new HashSet<Guid>());
                if (asignacionIntegral.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return asignacionIntegral.Error;
                }

                await _usuarios.GuardarAsignacionRol(tx, usuario.UsuarioId, asignacionIntegral.Valor, ct).ConfigureAwait(false);
            }

            await tx.Confirmar(ct).ConfigureAwait(false);
            return new AdministradorInicialDto(
                Creado: true,
                YaExistiaUsuarioHumano: false,
                UsuarioId: usuario.UsuarioId,
                NombreUsuario: usuario.NombreUsuario);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        catch
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static Resultado<AdministradorInicialDto> ResponderUsuarioExistente(bool omitirSiYaExiste) =>
        omitirSiYaExiste
            ? new AdministradorInicialDto(
                Creado: false,
                YaExistiaUsuarioHumano: true,
                UsuarioId: null,
                NombreUsuario: null)
            : Error.Funcional(
                CodigoYaExisteAdministrador,
                "La base de datos ya cuenta con al menos un usuario humano registrado; " +
                "el aprovisionamiento inicial solo se ejecuta una vez. Cree usuarios adicionales desde la sesión de administrador.");
}
