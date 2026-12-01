using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.RegulacionYLimites;

/// <summary>
/// Puerto de persistencia para los niveles de jerarquía normativa
/// (<c>reg_jerarquia_normativa</c>; SCRUM-36 Flujo 1a, ADR-035).
/// </summary>
public interface IJerarquiaNormativaRepositorio
{
    /// <summary>Obtiene un nivel de jerarquía normativa por su número de orden.</summary>
    Task<JerarquiaNormativa?> ObtenerPorNivel(
        ITransaccionUnidadDeTrabajo transaccion,
        int nivel,
        CancellationToken ct = default);

    /// <summary>Lista todos los niveles de jerarquía normativa ordenados ascendentemente.</summary>
    Task<IReadOnlyList<JerarquiaNormativa>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo nivel de jerarquía normativa dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        JerarquiaNormativa jerarquia,
        CancellationToken ct = default);
}
