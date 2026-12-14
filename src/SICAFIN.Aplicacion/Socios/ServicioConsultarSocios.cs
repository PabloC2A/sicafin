using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Socios;

/// <summary>Página del padrón. El cursor queda vacío al terminar la consulta.</summary>
public sealed record PaginaPadronSocios(IReadOnlyList<FilaPadronSocios> Socios, string SiguienteCursor);

/// <summary>Consulta de solo lectura del padrón para Secretaría con el permiso de consulta.</summary>
public sealed class ServicioConsultarSocios(
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    IPadronSociosRepositorio padron,
    ITraductorErrores traductorErrores,
    TimeProvider reloj)
{
    /// <summary>Permiso independiente que Administración asigna mediante un rol complementario.</summary>
    public const string PermisoConsultarSocios = "d3.consultar_socios";

    private const string RolSecretario = "SECRETARIO";
    private const int TamanoPredeterminado = 8;
    private const int TamanoMaximo = 100;
    private const int LongitudMaximaCursor = 200;

    /// <summary>Lee una página y comprueba los permisos vigentes en la misma transacción.</summary>
    public async Task<Resultado<PaginaPadronSocios>> Consultar(
        int tamanoPagina,
        string cursor,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Inicie sesión para consultar el padrón de socios.");
        }

        try
        {
            await using var transaccion = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var acceso = await sesiones.ObtenerRolesYPermisos(transaccion, actorId, ct).ConfigureAwait(false);
            if (!acceso.Roles.Contains(RolSecretario, StringComparer.Ordinal) ||
                !acceso.Permisos.Contains(PermisoConsultarSocios, StringComparer.Ordinal))
            {
                await transaccion.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "Solo Secretaría con el permiso de consulta puede acceder al padrón de socios.");
            }

            var tamano = tamanoPagina == 0 ? TamanoPredeterminado : tamanoPagina;
            if (tamano < 1 || tamano > TamanoMaximo || cursor.Length > LongitudMaximaCursor)
            {
                await transaccion.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-SOC-PAGINA-INVALIDA",
                    "Seleccione un tamaño de página entre 1 y 100 y use el cursor devuelto por la consulta anterior.");
            }

            var filas = await padron.Consultar(transaccion, cursor, tamano + 1, RelojNegocio.FechaActual(reloj), ct)
                .ConfigureAwait(false);
            await transaccion.Deshacer(ct).ConfigureAwait(false);

            return filas.Count <= tamano
                ? new PaginaPadronSocios(filas, string.Empty)
                : new PaginaPadronSocios(filas.Take(tamano).ToArray(), filas[tamano - 1].NumeroSocio);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }
}
