using System.Globalization;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.D13;

/// <summary>
/// Adaptador gRPC del módulo D13 Seguridad y administración (<c>SCRUM-31</c>, <c>SCRUM-32</c>,
/// <c>SCRUM-34</c>, <c>SCRUM-35</c>, <c>SCRUM-36</c>, <c>SCRUM-142</c>); delega toda la lógica de negocio en los
/// servicios de aplicación y mantiene el límite de tasa diferenciado entre autenticación anónima y
/// administración autenticada.
/// </summary>
public sealed partial class SeguridadYAdministracionGrpc(
    ServicioIniciarSesion servicioIniciarSesion,
    ServicioAdministrarUsuariosYRoles servicioAdministrarUsuariosYRoles,
    ServicioDesbloquearODarDeBajaAUnUsuario servicioDesbloquearODarDeBaja,
    ServicioConfigurarInstitucionYOficinas servicioConfigurarInstitucion,
    ServicioMantenerCatalogosExternos servicioCatalogosExternos,
    ServicioConfigurarCajasYTiposDeTransaccion servicioConfigurarCajasYTipos,
    ValidadorSesion validadorSesion,
    ILogger<SeguridadYAdministracionGrpc> logger) : ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionBase
{
    private const string CodigoErrorPorDefecto = "E-DAT-000";

    private static bool TryParsearUuid(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto, "D", out valor) && valor != Guid.Empty;

    private static bool TryParsearUuidEstricto(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto, "D", out valor);

    private static bool TryParsearUuidOpcional(
        string? texto,
        string codigoError,
        string mensajeError,
        out Guid? valor,
        out Error? error)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            error = null;
            return true;
        }

        if (TryParsearUuid(texto, out var parseado))
        {
            valor = parseado;
            error = null;
            return true;
        }

        valor = null;
        error = CrearErrorFuncional(codigoError, mensajeError);
        return false;
    }

    private static bool TryParsearFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    private static bool TryParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = null;
            return true;
        }

        if (TryParsearFecha(texto, out var parseada))
        {
            fecha = parseada;
            return true;
        }

        fecha = null;
        return false;
    }

    private static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatearFechaOpcional(DateOnly? fecha) =>
        fecha is { } valor ? FormatearFecha(valor) : string.Empty;

    private static string FormatearFechaHoraUtc(DateTimeOffset fechaUtc) =>
        fechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private static string? NormalizarTextoOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto;

    private static Error ErrorComandoId() =>
        CrearErrorFuncional("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.");

    private static Error CrearErrorFuncional(string codigo, string mensaje) => new()
    {
        Codigo = codigo,
        Mensaje = mensaje,
        Tipo = TipoError.Funcional,
    };

    private static Error CrearError(
        string? codigo,
        string? mensaje,
        bool esTecnico,
        string codigoPorDefecto,
        string mensajePorDefecto) => new()
        {
            Codigo = codigo ?? codigoPorDefecto,
            Mensaje = mensaje ?? mensajePorDefecto,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };
}
