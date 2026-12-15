using System.Data.Common;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Socios;

public sealed record RespuestaPadronSocios(PaginaPadronSocios? Pagina, string? CodigoError, string? MensajeError, bool EsErrorTecnico);

public sealed partial class ServicioRegistrarPersona
{
    /// <summary>Expone la consulta del padrón sin tipos del dominio al adaptador.</summary>
    public async Task<RespuestaPadronSocios> ListarPadronSociosParaServicioAsync(FiltroPadronSocios filtro, CancellationToken ct)
    {
        var resultado = await ListarPadronSociosAsync(filtro, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaPadronSocios(resultado.Valor, null, null, false)
            : new RespuestaPadronSocios(null, resultado.Error.Codigo, resultado.Error.Mensaje, resultado.Error.Tipo == TipoError.Tecnico);
    }

    private async Task<Resultado<PaginaPadronSocios>> ListarPadronSociosAsync(FiltroPadronSocios filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        var busqueda = filtro.Busqueda.Trim();
        var estado = filtro.Estado.Trim().ToUpperInvariant();
        if (busqueda.Length > 200 || filtro.Pagina < 0 || filtro.TamanoPagina < 0
            || estado is not ("" or "ACTIVO" or "RETIRADO" or "EXCLUIDO" or "FALLECIDO"))
        {
            return Error.Funcional("E-PER-PADRON-FILTRO", "Revise los filtros y la página solicitada.");
        }

        if (_padronSocios is null)
        {
            return Error.Tecnico("E-PER-PADRON", "No se pudo consultar el padrón de socios.");
        }

        var consulta = new FiltroPadronSocios(
            busqueda, estado, Math.Max(1, filtro.Pagina), filtro.TamanoPagina == 0 ? 20 : Math.Min(100, filtro.TamanoPagina));
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoBusquedaEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var pagina = await _padronSocios.ListarAsync(tx, consulta, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return pagina;
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }
}
