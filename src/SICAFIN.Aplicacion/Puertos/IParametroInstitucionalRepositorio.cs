using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Puerto de persistencia para parámetros institucionales versionados (<c>cfg_parametro_institucional</c>).</summary>
public interface IParametroInstitucionalRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo tx, ParametroInstitucional parametro, CancellationToken ct = default);

    Task<ParametroInstitucional?> ObtenerVigente(string codigo, DateOnly fechaOperativa, CancellationToken ct = default);

    Task<IReadOnlyList<ParametroInstitucional>> Listar(string? codigo = null, int limite = 200, CancellationToken ct = default);
}
