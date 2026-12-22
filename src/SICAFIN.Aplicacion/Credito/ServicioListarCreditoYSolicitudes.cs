using System.Data.Common;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Credito;

public sealed record RespuestaListadoCredito(
    PaginaListadoCredito? Pagina, string? CodigoError, string? MensajeError, bool EsErrorTecnico);

public sealed class ServicioListarCreditoYSolicitudes(
    IUnidadDeTrabajo unidadDeTrabajo,
    IListadoCreditoRepositorio repositorio,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductor)
{
    private static readonly string[] EstadosSolicitudes = ["INGRESADA", "EN_ANALISIS", "APROBADA", "NEGADA", "DESISTIDA"];
    private static readonly string[] EstadosCreditos = ["CONCEDIDO", "VIGENTE", "CANCELADO", "CASTIGADO"];
    private static readonly string[] PermisosSolicitudes =
    [
        ServicioRecibirSolicitudDeCredito.PermisoRecibirSolicitudDeCredito,
        ServicioCompletarExpedienteDeCredito.PermisoCompletarExpedienteDeCredito,
        ServicioAnalizarCapacidadDePago.PermisoAnalizarCapacidadDePago,
        ServicioResolverSolicitudEnComite.PermisoResolverSolicitudEnComite,
        ServicioConcederCredito.PermisoConcederCredito,
        ServicioDesembolsarCredito.PermisoDesembolsarCredito,
    ];

    public async Task<RespuestaListadoCredito> ListarAsync(FiltroListadoCredito filtro, CancellationToken ct)
    {
        var resultado = await ConsultarAsync(filtro, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaListadoCredito(resultado.Valor, null, null, false)
            : new RespuestaListadoCredito(null, resultado.Error.Codigo, resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    private async Task<Resultado<PaginaListadoCredito>> ConsultarAsync(FiltroListadoCredito filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actor
            || actor == Guid.Empty || sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar créditos.");
        }

        var busqueda = filtro.Busqueda.Trim();
        var estado = filtro.Estado.Trim().ToUpperInvariant();
        if (busqueda.Length > 200 || filtro.Pagina < 0 || filtro.TamanoPagina < 0
            || (estado.Length > 0 && !(filtro.Solicitudes ? EstadosSolicitudes : EstadosCreditos).Contains(estado, StringComparer.Ordinal)))
        {
            return Error.Funcional("E-CRE-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
        }

        var consulta = filtro with
        {
            Busqueda = busqueda,
            Estado = estado,
            Pagina = Math.Max(1, filtro.Pagina),
            TamanoPagina = filtro.TamanoPagina == 0 ? 20 : Math.Min(100, filtro.TamanoPagina),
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

            var vigente = await sesiones.ObtenerRolesYPermisos(tx, actor, ct).ConfigureAwait(false);
            var capacidades = EvaluadorCapacidadesSesion.Calcular(vigente.Roles, vigente.Permisos);
            var permitido = filtro.Solicitudes
                ? PermisosSolicitudes.Any(p => capacidades.Contains(p, StringComparer.Ordinal))
                : capacidades.Contains(ServicioConcederCredito.PermisoConcederCredito, StringComparer.Ordinal)
                  || capacidades.Contains(ServicioDesembolsarCredito.PermisoDesembolsarCredito, StringComparer.Ordinal)
                  || capacidades.Contains(EvaluadorCapacidadesSesion.CobranzaLectura, StringComparer.Ordinal)
                  || capacidades.Contains(ServicioCastigarCredito.PermisoCastigarCredito, StringComparer.Ordinal)
                  || capacidades.Contains(ServicioRegistrarGarantia.PermisoRegistrarGarantia, StringComparer.Ordinal)
                  || capacidades.Contains(ServicioPrecancelarCredito.PermisoPrecancelarCredito, StringComparer.Ordinal)
                  || capacidades.Contains(ServicioCobrarCuotaDeCredito.PermisoCobrarCuota, StringComparer.Ordinal);
            if (!permitido)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", "No tiene permiso para consultar este listado.");
            }

            // La búsqueda por identificación requiere el mismo acceso explícito a personas.
            var consultaAutorizada = consulta with
            {
                BuscarIdentificacion = PoliticaAutorizacion.AlgunoDe(
                    "No tiene permiso para consultar identificaciones.",
                    ["AUDITOR", "ADMINISTRADOR_SISTEMA"],
                    [ServicioRegistrarPersona.PermisoRegistrarPersona]).Evaluar(vigente).EsExito,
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
