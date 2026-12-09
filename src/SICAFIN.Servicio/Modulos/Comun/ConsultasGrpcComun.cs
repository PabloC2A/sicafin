using Grpc.Core;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Servicio.Modulos.Comun;

/// <summary>
/// Utilitarios compartidos por las proyecciones gRPC de solo lectura (gobierno, contabilidad,
/// prevención de lavado y control de acceso): resolución centralizada de <see cref="ConsultaSql"/>, reloj
/// institucional y normalización segura de filtros <c>LIKE</c>.
/// </summary>
internal static class ConsultasGrpcComun
{
    internal const int LimiteConsultaFilas = 500;

    /// <summary>
    /// Resuelve <see cref="ConsultaSql"/> priorizando la dependencia inyectada en el constructor;
    /// si no fue provista, consulta el contenedor de la petición HTTP o reconstruye el ejecutor
    /// cuando <see cref="FabricaConexiones"/> está registrada (evitando silencios si faltó registrar
    /// <see cref="ConsultaSql"/>), o retorna <c>null</c> para degradación controlada cuando el servicio
    /// se invoca de forma directa sin contenedor DI.
    /// </summary>
    public static ConsultaSql? ResolverConsultas(ConsultaSql? consultasInyectadas, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (consultasInyectadas is not null)
        {
            return consultasInyectadas;
        }

        try
        {
            var servicios = context.GetHttpContext()?.RequestServices;
            if (servicios is null)
            {
                return null;
            }

            return servicios.GetService<ConsultaSql>()
                ?? (servicios.GetService<FabricaConexiones>() is { } fabrica
                    ? new ConsultaSql(fabrica)
                    : null);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Resuelve <see cref="TimeProvider"/> desde el contenedor de la petición cuando está disponible,
    /// o retorna <see cref="TimeProvider.System"/> como respaldo determinista.
    /// </summary>
    public static TimeProvider ResolverReloj(ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return context.GetHttpContext()?.RequestServices?.GetService<TimeProvider>()
                ?? TimeProvider.System;
        }
        catch (InvalidOperationException)
        {
            return TimeProvider.System;
        }
    }

    /// <summary>
    /// Normaliza un texto de búsqueda para cláusulas <c>LIKE ... ESCAPE '\'</c> escapando
    /// comodines SQLite (<c>\</c>, <c>%</c>, <c>_</c>).
    /// </summary>
    public static string? NormalizarFiltroLike(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var escapado = texto.Trim()
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        return $"%{escapado}%";
    }
}
