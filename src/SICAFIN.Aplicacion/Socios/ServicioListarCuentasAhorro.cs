using System.Data.Common;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Socios;

public sealed record RespuestaListadoCuentasAhorro(PaginaCuentasAhorro? Pagina, string? CodigoError,
    string? MensajeError, bool EsErrorTecnico);

/// <summary>Consulta autorizada del padrón de cuentas, sin modificar datos.</summary>
public sealed class ServicioListarCuentasAhorro(IUnidadDeTrabajo unidadDeTrabajo,
    IListadoCuentasAhorroRepositorio repositorio, IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones, ISesion sesion, ITraductorErrores traductor)
{
    private static readonly string[] Permisos = [ServicioAbrirCuentaDeAhorro.PermisoAbrirCuentaDeAhorro,
        ServicioDepositarAhorro.PermisoDepositarAhorro, ServicioRetirarAhorro.PermisoRetirarAhorro,
        ServicioTransferirEntreCuentas.PermisoTransferirEntreCuentas, ServicioAplicarOrdenJudicialACuenta.PermisoAplicarOrdenJudicial];
    private static readonly PoliticaAutorizacion Politica = PoliticaAutorizacion.AlgunoDe(
        "No tiene permiso para consultar cuentas de ahorro.", ["AUDITOR"], Permisos, excluirSoloAuditor: false);
    private static readonly PoliticaAutorizacion PoliticaIdentificacion = PoliticaAutorizacion.AlgunoDe(
        "No tiene permiso para consultar identificaciones.", ["AUDITOR", "ADMINISTRADOR_SISTEMA"],
        [ServicioRegistrarPersona.PermisoRegistrarPersona]);

    public async Task<RespuestaListadoCuentasAhorro> ListarAsync(FiltroListadoCuentasAhorro filtro, CancellationToken ct)
    {
        var resultado = await ConsultarAsync(filtro, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new(resultado.Valor, null, null, false)
            : new(null, resultado.Error.Codigo, resultado.Error.Mensaje, resultado.Error.Tipo == TipoError.Tecnico);
    }

    private async Task<Resultado<PaginaCuentasAhorro>> ConsultarAsync(FiltroListadoCuentasAhorro filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actor || actor == Guid.Empty
            || sesion.SesionId is not { } idSesion || idSesion == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar cuentas de ahorro.");
        }
        var busqueda = filtro.Busqueda.Trim();
        var estado = filtro.Estado.Trim().ToUpperInvariant();
        if (busqueda.Length > 200 || filtro.Pagina < 0 || filtro.TamanoPagina < 0
            || estado is not ("" or "ACTIVA" or "INACTIVA" or "BLOQUEADA" or "CANCELADA"))
        {
            return Error.Funcional("E-AHO-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
        }
        var consulta = filtro with
        {
            Busqueda = busqueda,
            Estado = estado,
            Pagina = Math.Max(1, filtro.Pagina),
            TamanoPagina = filtro.TamanoPagina == 0 ? 20 : Math.Min(100, filtro.TamanoPagina)
        };
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var usuario = await usuarios.ObtenerPorId(tx, actor, ct).ConfigureAwait(false);
            if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-SEG-SESION", "El usuario de la sesión no está activo.");
            }
            var roles = await sesiones.ObtenerRolesYPermisos(tx, actor, ct).ConfigureAwait(false);
            var permiso = Politica.Evaluar(roles);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }
            var consultaAutorizada = consulta with
            {
                BuscarIdentificacion = PoliticaIdentificacion.Evaluar(roles).EsExito,
            };
            var pagina = await repositorio.ListarAsync(tx, consultaAutorizada, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return pagina;
        }
        catch (DbException ex)
        {
            return traductor.Traducir(ex);
        }
    }
}
