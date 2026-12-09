using Grpc.Core;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Presentacion.Formatos;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Resultado resumido de búsqueda rápida de socio por identificación.</summary>
public sealed record SocioRapidoEncontrado(
    string PersonaId,
    string NombreCompleto,
    string Identificacion,
    string Iniciales,
    string? SocioId = null,
    string? NumeroSocio = null,
    string? EstadoSocio = null)
{
    /// <summary>Indica si la persona encontrada cuenta con registro vigente como socio.</summary>
    public bool EsSocio => !string.IsNullOrWhiteSpace(SocioId);
}

/// <summary>Resultado resumido de producto de crédito activo para selección en pantalla.</summary>
public sealed record OpcionProductoCreditoCatalogo(
    string ProductoId,
    string Codigo,
    string Nombre,
    string Metodo,
    long TasaNominalAnualMillonesimas,
    long MontoMinimoCentavos,
    long MontoMaximoCentavos,
    int PlazoMaxMeses,
    int GarantesRequeridos)
{
    /// <summary>Etiqueta legible para listas desplegables.</summary>
    public string Etiqueta =>
        $"{Nombre} ({ParseadorMontos.FormatearPorcentaje(TasaNominalAnualMillonesimas)} · {Metodo})";
}

/// <summary>
/// Consultas auxiliares no bloqueantes compartidas entre pantallas operativas (socios y productos vigentes).
/// Degrada con seguridad cuando el perfil del usuario no tiene permiso de consulta transversal.
/// </summary>
internal static class ConsultasRapidasCanal
{
    public static readonly IReadOnlyList<string> TiposIdentificacionBusqueda = ["Cédula", "RUC", "Pasaporte", "Refugiado"];

    internal static string NormalizarCodigoTipoIdentificacion(string? tipo) =>
        (tipo ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "R" or "RUC" => "R",
            "P" or "PASAPORTE" => "P",
            "F" or "REFUGIADO" => "F",
            _ => "C",
        };

    public static async Task<(SocioRapidoEncontrado? Socio, string? Aviso)> BuscarPersonaPorIdentificacionAsync(
        CanalServicio canal,
        string tipoIdentificacion,
        string identificacion,
        DateTime deadline,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identificacion))
        {
            return (null, "Ingrese el número de cédula, RUC o pasaporte para buscar.");
        }

        try
        {
            using var llamada = canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .BuscarPersonaAsync(
                    new BuscarPersonaSolicitud
                    {
                        TipoIdentificacion = NormalizarCodigoTipoIdentificacion(tipoIdentificacion),
                        Identificacion = identificacion.Trim(),
                    },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return (null, respuesta.Error?.Mensaje ?? "No se pudo consultar el socio.");
            }

            if (!respuesta.Encontrada || respuesta.Persona is null)
            {
                return (null, "No se encontró ninguna persona registrada con esa identificación.");
            }

            var p = respuesta.Persona;
            var nombre = !string.IsNullOrWhiteSpace(p.RazonSocial)
                ? p.RazonSocial.Trim()
                : $"{p.Nombres} {p.Apellidos}".Trim();
            return (
                new SocioRapidoEncontrado(
                    p.PersonaId,
                    string.IsNullOrWhiteSpace(nombre) ? p.Identificacion : nombre,
                    p.Identificacion,
                    ConstruirIniciales(nombre),
                    string.IsNullOrWhiteSpace(p.SocioId) ? null : p.SocioId.Trim(),
                    string.IsNullOrWhiteSpace(p.NumeroSocio) ? null : p.NumeroSocio.Trim(),
                    string.IsNullOrWhiteSpace(p.EstadoSocio) ? null : p.EstadoSocio.Trim()),
                null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return (null, "Su rol actual no permite buscar por documento; ingrese o precargue el identificador del socio directamente.");
        }
        catch (RpcException)
        {
            return (null, "No se pudo consultar el socio en este momento. Puede ingresar el identificador manualmente.");
        }
    }

    public static async Task<(List<OpcionProductoCreditoCatalogo> Productos, string? Aviso)> ListarProductosCreditoActivosAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                .ConsultarProductosCreditoAsync(
                    new ConsultarProductosCreditoSolicitud { SoloActivos = true },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron cargar las líneas de crédito.");
            }

            var lista = respuesta.Productos
                .Select(p => new OpcionProductoCreditoCatalogo(
                    p.ProductoId,
                    p.Codigo,
                    p.Nombre,
                    p.Metodo,
                    p.TasaNominalAnualMillonesimas,
                    p.MontoMinimoCentavos,
                    p.MontoMaximoCentavos,
                    p.PlazoMaxMeses,
                    p.GarantesRequeridos))
                .ToList();
            return (lista, lista.Count == 0 ? "No existen líneas de crédito activas configuradas." : null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su rol actual no lista líneas de crédito automáticamente; ingrese o precargue el identificador del producto.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron cargar las líneas de crédito en este momento.");
        }
    }

    private static string ConstruirIniciales(string nombre)
    {
        var partes = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return partes.Length switch
        {
            0 => "?",
            1 => partes[0][..1].ToUpperInvariant(),
            _ => string.Concat(char.ToUpperInvariant(partes[0][0]), char.ToUpperInvariant(partes[1][0])),
        };
    }
}
