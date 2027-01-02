using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Regulacion;

public sealed class ServicioConsultarReferenciasRegulacion(
    IUnidadDeTrabajo unidad, ISesion sesion, ISesionUsuarioRepositorio sesiones,
    IReferenciasRegulacionRepositorio referencias, ITraductorErrores traductor)
{
    public async Task<RespuestaAplicacion<IReadOnlyList<ReferenciaRegulacion>>> Consultar(
        string tipo, int limite = 500, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(referencias);
        ArgumentNullException.ThrowIfNull(traductor);
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<ReferenciaRegulacion>>(
                "E-SEG-SESION", "Debe iniciar sesión para consultar referencias regulatorias.");
        }

        if (limite is < 0 or > 500)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<ReferenciaRegulacion>>(
                "E-REG-REFERENCIA-LIMITE", "El límite de referencias debe estar entre 1 y 500.");
        }

        var tope = limite == 0 ? 500 : limite;

        TipoReferenciaRegulacion clase;
        string[] permisos;
        switch (tipo)
        {
            case "SEGMENTOS":
                clase = TipoReferenciaRegulacion.Segmentos;
                permisos = [ServicioDefinirProductoDeCredito.PermisoDefinirProductoDeCredito,
                    ServicioVersionarParametroNormativo.PermisoVersionarParametroNormativo,
                    ServicioFijarPoliticasDeRiesgoYCumplimiento.PermisoFijarPoliticas];
                break;
            case "MATRICES":
                clase = TipoReferenciaRegulacion.Matrices;
                permisos = [ServicioFijarPoliticasDeRiesgoYCumplimiento.PermisoFijarPoliticas];
                break;
            case "GRUPOS":
                clase = TipoReferenciaRegulacion.Grupos;
                permisos = [ServicioVersionarParametroNormativo.PermisoVersionarParametroNormativo,
                    ServicioFijarPoliticasDeRiesgoYCumplimiento.PermisoFijarPoliticas];
                break;
            default:
                return RespuestaAplicacion.Fallo<IReadOnlyList<ReferenciaRegulacion>>(
                    "E-REG-REFERENCIA-TIPO", "Tipo de referencia regulatoria no válido.");
        }

        try
        {
            await using var tx = await unidad.Iniciar(ct).ConfigureAwait(false);
            var acceso = await sesiones.ObtenerRolesYPermisos(tx, usuarioId, ct).ConfigureAwait(false);
            var autorizado = permisos.Select(p => PoliticaAutorizacion.PermisoEfectivo(p,
                "Se requiere permiso para consultar estas referencias regulatorias.", excluirAuditor: false)
                .Evaluar(acceso)).Any(r => r.EsExito);
            if (!autorizado)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<IReadOnlyList<ReferenciaRegulacion>>(
                    "E-SEG-PERMISO-DENEGADO", "Se requiere permiso para consultar estas referencias regulatorias.");
            }

            var datos = await referencias.Listar(tx, clase, tope, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return RespuestaAplicacion.Exito(datos);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<ReferenciaRegulacion>>.Fallo(traductor.Traducir(ex)));
        }
    }
}
