using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Regulacion;

/// <summary>
/// Consulta de solo lectura de tasas máximas, medidas de alivio y requisitos de cargo,
/// autorizada con las mismas capacidades que la pantalla de parámetros y feriados.
/// </summary>
public sealed class ServicioConsultarTasasAlivioYRequisitos(
    IUnidadDeTrabajo unidad,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IUsuarioAccesoRepositorio usuarios,
    IConsultarTasasAlivioYRequisitosRepositorio repositorio,
    ITraductorErrores traductor,
    TimeProvider? reloj = null)
{
    private static readonly string[] PermisosLectura =
    [
        ServicioVersionarParametroNormativo.PermisoVersionarParametroNormativo,
        PermisosSistema.ConfigurarCapacidades,
    ];

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    private const string MensajeDenegado =
        "Se requiere permiso para consultar tasas, medidas de alivio y requisitos de cargo.";

    /// <summary>
    /// Consulta la configuración registrada. Si <paramref name="fechaReferencia"/> está vacía se usa
    /// la fecha actual del reloj del servicio.
    /// </summary>
    public async Task<RespuestaAplicacion<TasasAlivioYRequisitosConsulta>> Consultar(
        string? fechaReferencia,
        bool soloVigentes,
        int limite = 500,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(traductor);
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<TasasAlivioYRequisitosConsulta>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar tasas, medidas de alivio y requisitos de cargo.");
        }

        if (limite is < 0 or > 500)
        {
            return RespuestaAplicacion.Fallo<TasasAlivioYRequisitosConsulta>(
                "E-REG-LIMITE",
                "El límite de consulta debe estar entre 1 y 500.");
        }

        var tope = limite == 0 ? 500 : limite;

        DateOnly fecha;
        if (string.IsNullOrWhiteSpace(fechaReferencia))
        {
            fecha = RelojNegocio.FechaActual(_reloj);
        }
        else if (!DateOnly.TryParseExact(
            fechaReferencia.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha))
        {
            return RespuestaAplicacion.Fallo<TasasAlivioYRequisitosConsulta>(
                "E-REG-FECHA",
                "La fecha de referencia debe tener el formato AAAA-MM-DD.");
        }

        try
        {
            await using var tx = await unidad.Iniciar(ct).ConfigureAwait(false);
            var usuario = await usuarios.ObtenerPorId(tx, usuarioId, ct).ConfigureAwait(false);
            if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<TasasAlivioYRequisitosConsulta>(
                    "E-SEG-SESION", "El usuario de la sesión no está activo.");
            }

            var acceso = await sesiones.ObtenerRolesYPermisos(tx, usuarioId, ct).ConfigureAwait(false);
            var autorizado = acceso.Roles.Contains("AUDITOR", StringComparer.Ordinal)
                || PermisosLectura.Any(p => PoliticaAutorizacion.PermisoEfectivo(
                    p, MensajeDenegado, excluirAuditor: false).Evaluar(acceso).EsExito);
            if (!autorizado)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<TasasAlivioYRequisitosConsulta>(
                    "E-SEG-PERMISO-DENEGADO", MensajeDenegado);
            }

            var datos = await repositorio.Consultar(tx, fecha, soloVigentes, tope, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return RespuestaAplicacion.Exito(datos);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(
                Resultado<TasasAlivioYRequisitosConsulta>.Fallo(traductor.Traducir(ex)));
        }
    }
}
