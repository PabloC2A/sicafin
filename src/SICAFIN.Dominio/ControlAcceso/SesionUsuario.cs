using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.ControlAcceso;

/// <summary>Resultados posibles al intentar abrir una sesión de usuario (<c>aud_sesion_usuario.resultado</c>).</summary>
public enum ResultadoSesion
{
    /// <summary>Autenticación exitosa con sesión activa y huella de token opaco.</summary>
    Exito,

    /// <summary>Intento fallido por credenciales inválidas sin emitir token.</summary>
    Fallo,

    /// <summary>Intento rechazado que dispara o registra bloqueo del usuario.</summary>
    Bloqueo,
}

/// <summary>
/// Registro de sesión de usuario humana en bitácora y transporte gRPC.
/// </summary>
public sealed class SesionUsuario
{
    /// <summary>Identificador de la sesión técnica interna sembrada en base de datos.</summary>
    public static readonly Guid SesionTecnicaSistemaId = Guid.Parse("01920000-0000-7000-8000-000000000001");

    private SesionUsuario(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        DateTimeOffset? finUtc,
        string ip,
        string dispositivo,
        ResultadoSesion resultado,
        string? huellaToken)
    {
        SesionUsuarioId = sesionUsuarioId;
        UsuarioId = usuarioId;
        InicioUtc = inicioUtc.ToUniversalTime();
        FinUtc = finUtc?.ToUniversalTime();
        Ip = ip;
        Dispositivo = dispositivo;
        Resultado = resultado;
        HuellaToken = huellaToken;
    }

    /// <summary>Identificador único de la sesión (<c>aud_sesion_usuario.sesion_usuario_id</c>).</summary>
    public Guid SesionUsuarioId { get; }

    /// <summary>Identificador del usuario asociado.</summary>
    public Guid UsuarioId { get; }

    /// <summary>Marca temporal UTC de apertura o intento.</summary>
    public DateTimeOffset InicioUtc { get; }

    /// <summary>Marca temporal UTC de cierre; nula mientras permanezca abierta.</summary>
    public DateTimeOffset? FinUtc { get; private set; }

    /// <summary>Dirección IP desde la que se originó la solicitud (máximo 45 caracteres).</summary>
    public string Ip { get; }

    /// <summary>Descriptor del equipo o estación origen (máximo 2000 caracteres).</summary>
    public string Dispositivo { get; }

    /// <summary>Resultado del intento de autenticación.</summary>
    public ResultadoSesion Resultado { get; }

    /// <summary>Resumen SHA-256 hex minúsculo del token opaco, o <c>null</c> en fallos/bloqueos.</summary>
    public string? HuellaToken { get; }

    /// <summary>Devuelve el literal canónico persistido en <c>aud_sesion_usuario.resultado</c>.</summary>
    public string ResultadoComoTexto() => Resultado switch
    {
        ResultadoSesion.Exito => "EXITO",
        ResultadoSesion.Fallo => "FALLO",
        ResultadoSesion.Bloqueo => "BLOQUEO",
        _ => throw new InvalidOperationException("Resultado de sesión no soportado."),
    };

    /// <summary>Crea una sesión humana exitosa exigiendo huella opaca independiente de <paramref name="sesionUsuarioId"/>.</summary>
    public static Resultado<SesionUsuario> CrearExitosa(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        string ip,
        string dispositivo,
        string huellaToken)
    {
        if (ValidarDatosBase(sesionUsuarioId, usuarioId, inicioUtc, ip, dispositivo) is { EsFallo: true } baseInvalida)
        {
            return baseInvalida.Error;
        }

        if (string.IsNullOrWhiteSpace(huellaToken) || !EsSha256HexMinusculo(huellaToken))
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "La huella de sesión debe corresponder a un resumen SHA-256 hexadecimal válido.");
        }

        var huellaDeSesionId = CalcularSha256Hex(sesionUsuarioId.ToString("D"));
        if (string.Equals(huellaToken, huellaDeSesionId, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Aud006,
                "La huella del token debe provenir de un secreto aleatorio independiente del identificador de sesión.");
        }

        return new SesionUsuario(
            sesionUsuarioId,
            usuarioId,
            inicioUtc,
            finUtc: null,
            ip.Trim(),
            dispositivo.Trim(),
            ResultadoSesion.Exito,
            huellaToken);
    }

    /// <summary>Crea un evento de intento fallido (<c>huella_token IS NULL</c>) para registro secuencial.</summary>
    public static Resultado<SesionUsuario> CrearFallida(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        string ip,
        string dispositivo) =>
        CrearSinToken(sesionUsuarioId, usuarioId, inicioUtc, ip, dispositivo, ResultadoSesion.Fallo);

    /// <summary>Crea un evento de bloqueo de usuario (<c>huella_token IS NULL</c>) para registro secuencial.</summary>
    public static Resultado<SesionUsuario> CrearBloqueo(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        string ip,
        string dispositivo) =>
        CrearSinToken(sesionUsuarioId, usuarioId, inicioUtc, ip, dispositivo, ResultadoSesion.Bloqueo);

    /// <summary>Reconstruye una sesión ya persistida al leer desde base de datos.</summary>
    public static SesionUsuario Reconstruir(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        DateTimeOffset? finUtc,
        string ip,
        string dispositivo,
        ResultadoSesion resultado,
        string? huellaToken) =>
        new(sesionUsuarioId, usuarioId, inicioUtc, finUtc, ip, dispositivo, resultado, huellaToken);

    /// <summary>Cierra una sesión abierta por única vez (respalda regla <c>E-AUD-003</c> en dominio).</summary>
    public Resultado Cerrar(DateTimeOffset finUtc)
    {
        if (SesionUsuarioId == SesionTecnicaSistemaId || UsuarioId == Usuario.UsuarioSistemaId)
        {
            return Error.Funcional(
                CodigosError.Aud003,
                "La sesión técnica del sistema no puede cerrarse.");
        }

        if (Resultado != ResultadoSesion.Exito)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Solo una sesión exitosa admite registro de cierre.");
        }

        if (FinUtc is not null)
        {
            return Error.Funcional(
                CodigosError.Aud003,
                "La sesión ya registró su hora de cierre y es inmutable.");
        }

        var finNormalizado = finUtc.ToUniversalTime();
        if (finNormalizado == default || finNormalizado < InicioUtc)
        {
            return Error.Funcional(
                "E-SEG-FECHA-INVALIDA",
                "La hora de cierre no puede ser anterior al inicio de la sesión.");
        }

        FinUtc = finNormalizado;
        return Comun.Resultado.Exito();
    }

    private static Resultado<SesionUsuario> CrearSinToken(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        string ip,
        string dispositivo,
        ResultadoSesion resultado)
    {
        if (ValidarDatosBase(sesionUsuarioId, usuarioId, inicioUtc, ip, dispositivo) is { EsFallo: true } baseInvalida)
        {
            return baseInvalida.Error;
        }

        return new SesionUsuario(
            sesionUsuarioId,
            usuarioId,
            inicioUtc,
            finUtc: null,
            ip.Trim(),
            dispositivo.Trim(),
            resultado,
            huellaToken: null);
    }

    private static Comun.Resultado ValidarDatosBase(
        Guid sesionUsuarioId,
        Guid usuarioId,
        DateTimeOffset inicioUtc,
        string ip,
        string dispositivo)
    {
        if (inicioUtc == default)
        {
            return Error.Funcional("E-SEG-FECHA-INVALIDA", "La fecha de inicio de sesión es obligatoria.");
        }

        if (sesionUsuarioId == Guid.Empty || usuarioId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-DATOS-SESION", "Los identificadores de sesión y usuario son obligatorios.");
        }

        if (usuarioId == Usuario.UsuarioSistemaId || sesionUsuarioId == SesionTecnicaSistemaId)
        {
            return Error.Funcional(
                CodigosError.Aud005,
                "La cuenta técnica sistema solo admite su sesión técnica sembrada.");
        }

        if (string.IsNullOrWhiteSpace(ip) || ip.Trim().Length > 45)
        {
            return Error.Funcional("E-SEG-DATOS-SESION", "La dirección IP de origen es obligatoria y no puede superar 45 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(dispositivo) || dispositivo.Trim().Length > 2000)
        {
            return Error.Funcional("E-SEG-DATOS-SESION", "La identificación del dispositivo es obligatoria.");
        }

        return Comun.Resultado.Exito();
    }

    private static bool EsSha256HexMinusculo(string valor) =>
        HuellaSha256.EsMinuscula(valor);

    private static string CalcularSha256Hex(string texto) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
}
