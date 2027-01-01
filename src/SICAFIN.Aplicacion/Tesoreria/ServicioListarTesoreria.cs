using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Tesoreria;

public sealed class ServicioListarTesoreria(
    IUnidadDeTrabajo unidadDeTrabajo,
    IListadoTesoreriaRepositorio repositorio,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductor)
{
    private const string MensajeDenegado = "No tiene permiso para consultar este listado.";

    private static readonly PoliticaAutorizacion s_entidades = PoliticaAutorizacion.AlgunoDe(MensajeDenegado, [],
        [ServicioConciliarCuentaBancaria.PermisoConciliarCuentaBancaria, ServicioRegistrarInversion.PermisoRegistrarInversion],
        excluirSoloAuditor: true);
    private static readonly PoliticaAutorizacion s_bancos = PoliticaAutorizacion.PermisoEfectivo(
        ServicioConciliarCuentaBancaria.PermisoConciliarCuentaBancaria, MensajeDenegado);
    private static readonly PoliticaAutorizacion s_inversiones = PoliticaAutorizacion.PermisoEfectivo(
        ServicioRegistrarInversion.PermisoRegistrarInversion, MensajeDenegado);
    private static readonly PoliticaAutorizacion s_ordenIngreso = PoliticaAutorizacion.PermisoEfectivo(
        ServicioRegistrarOrdenDeIngreso.PermisoRegistrarOrdenDeIngreso, MensajeDenegado);
    private static readonly PoliticaAutorizacion s_ordenPago = PoliticaAutorizacion.PermisoEfectivo(
        ServicioRegistrarOrdenDePago.PermisoRegistrarOrdenDePago, MensajeDenegado);
    private static readonly PoliticaAutorizacion s_identificacion = PoliticaAutorizacion.AlgunoDe(
        MensajeDenegado, ["ADMINISTRADOR_SISTEMA"], [ServicioRegistrarPersona.PermisoRegistrarPersona]);

    public async Task<RespuestaAplicacion<PaginaListadoTesoreria>> ListarAsync(
        RecursoListadoTesoreria recurso, FiltroListadoTesoreria filtro, CancellationToken cancellationToken) =>
        RespuestaAplicacion.Desde(await ConsultarAsync(recurso, filtro, cancellationToken).ConfigureAwait(false));

    private async Task<Resultado<PaginaListadoTesoreria>> ConsultarAsync(
        RecursoListadoTesoreria recurso, FiltroListadoTesoreria filtro, CancellationToken cancellationToken)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actor || actor == Guid.Empty
            || sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar tesorería.");
        }

        FiltroListadoTesoreria consulta = filtro with
        {
            Busqueda = filtro.Busqueda.Trim(),
            Estado = filtro.Estado.Trim().ToUpperInvariant(),
            Tipo = filtro.Tipo.Trim().ToUpperInvariant(),
            EntidadSfnId = filtro.EntidadSfnId.Trim().ToLowerInvariant(),
            CuentaInstId = filtro.CuentaInstId.Trim().ToLowerInvariant(),
            Periodo = filtro.Periodo.Trim(),
            Pagina = Math.Max(1, filtro.Pagina),
            TamanoPagina = filtro.TamanoPagina == 0 ? 8 : filtro.TamanoPagina,
        };
        if (filtro.Pagina is < 0 or > 1_000_000 || consulta.TamanoPagina is < 1 or > 8 || !FiltroValido(recurso, consulta))
        {
            return Error.Funcional("E-TES-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
        }

        try
        {
            await using ITransaccionUnidadDeTrabajo tx = await unidadDeTrabajo.Iniciar(cancellationToken).ConfigureAwait(false);
            var usuario = await usuarios.ObtenerPorId(tx, actor, cancellationToken).ConfigureAwait(false);
            if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
            {
                await tx.Deshacer(cancellationToken).ConfigureAwait(false);
                return Error.Funcional("E-SEG-SESION", "El usuario de la sesión no está activo.");
            }

            var vigente = await sesiones.ObtenerRolesYPermisos(tx, actor, cancellationToken).ConfigureAwait(false);
            bool ingreso = recurso == RecursoListadoTesoreria.Ordenes && s_ordenIngreso.Evaluar(vigente).EsExito;
            bool pago = recurso == RecursoListadoTesoreria.Ordenes && s_ordenPago.Evaluar(vigente).EsExito;
            bool permitido = recurso switch
            {
                RecursoListadoTesoreria.Entidades => s_entidades.Evaluar(vigente).EsExito,
                RecursoListadoTesoreria.Cuentas or RecursoListadoTesoreria.Conciliaciones => s_bancos.Evaluar(vigente).EsExito,
                RecursoListadoTesoreria.Inversiones => s_inversiones.Evaluar(vigente).EsExito,
                RecursoListadoTesoreria.Ordenes => consulta.Tipo switch { "ORDEN_INGRESO" => ingreso, "ORDEN_PAGO" => pago, _ => ingreso || pago },
                _ => false,
            };
            if (!permitido)
            {
                await tx.Deshacer(cancellationToken).ConfigureAwait(false);
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", MensajeDenegado);
            }

            var acceso = new AccesoListadoTesoreria(
                recurso == RecursoListadoTesoreria.Entidades && s_identificacion.Evaluar(vigente).EsExito,
                ingreso, pago);
            PaginaListadoTesoreria pagina = await repositorio.ListarAsync(tx, recurso, consulta, acceso, cancellationToken)
                .ConfigureAwait(false);
            await tx.Deshacer(cancellationToken).ConfigureAwait(false);
            return pagina;
        }
        catch (DbException error)
        {
            return traductor.Traducir(error);
        }
    }

    private static bool FiltroValido(RecursoListadoTesoreria recurso, FiltroListadoTesoreria filtro)
    {
        if (filtro.Busqueda.Length > 200
            || (filtro.EntidadSfnId.Length > 0 && (recurso is not (RecursoListadoTesoreria.Cuentas or RecursoListadoTesoreria.Inversiones)
                || !Guid.TryParseExact(filtro.EntidadSfnId, "D", out Guid entidadId) || entidadId == Guid.Empty))
            || (filtro.CuentaInstId.Length > 0 && (recurso != RecursoListadoTesoreria.Conciliaciones
                || !Guid.TryParseExact(filtro.CuentaInstId, "D", out Guid cuentaId) || cuentaId == Guid.Empty))
            || (filtro.Periodo.Length > 0 && (recurso != RecursoListadoTesoreria.Conciliaciones
                || filtro.Periodo.Length != 7 || !DateOnly.TryParseExact(filtro.Periodo + "-01", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            || (filtro.Tipo.Length > 0 && (recurso != RecursoListadoTesoreria.Ordenes
                || filtro.Tipo is not ("ORDEN_INGRESO" or "ORDEN_PAGO"))))
        {
            return false;
        }

        return filtro.Estado.Length == 0 || recurso switch
        {
            RecursoListadoTesoreria.Entidades or RecursoListadoTesoreria.Cuentas => filtro.Estado == "REGISTRADA",
            RecursoListadoTesoreria.Ordenes => filtro.Estado is "V" or "R",
            RecursoListadoTesoreria.Conciliaciones => filtro.Estado is "PENDIENTE" or "REVISADA",
            RecursoListadoTesoreria.Inversiones => filtro.Estado is "VIGENTE" or "VENCIDA" or "RENOVADA" or "CANCELADA",
            _ => false,
        };
    }
}
