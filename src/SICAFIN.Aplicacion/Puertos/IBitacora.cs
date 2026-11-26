using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Puerto de bitácora encadenada SHA-256, registro de acceso a datos personales y sellado diario
/// (U-01 CA-3, LOPDP).
/// </summary>
public interface IBitacora
{
    /// <summary>Registra en bitácora la consulta de un dato personal o reservado con su finalidad.</summary>
    Task<Resultado> RegistrarConsultaSensible(Guid usuarioId, string dato, string finalidad, CancellationToken ct = default);

    /// <summary>Genera el sello diario criptográfico de la bitácora para <paramref name="dia"/>.</summary>
    Task<Resultado<string>> SellarDia(DateOnly dia, CancellationToken ct = default);

    /// <summary>Verifica la integridad continua de la cadena SHA-256 mediante <c>v_aud_cadena_rota</c>.</summary>
    Task<Resultado<bool>> VerificarCadena(CancellationToken ct = default);
}
