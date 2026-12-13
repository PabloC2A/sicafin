using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Regulacion;

/// <summary>Estrategia de dominio para evaluar un límite normativo o prudencial individual.</summary>
public interface IReglaLimiteNormativo
{
    /// <summary>Tipo de límite evaluado por la estrategia.</summary>
    TipoLimiteNormativo Tipo { get; }

    /// <summary>Indica si el contexto contiene información para evaluar la regla.</summary>
    bool Aplica(ContextoLimitesPrudenciales contexto);

    /// <summary>Evalúa el límite contra los parámetros normativos vigentes.</summary>
    Resultado<EvaluacionLimite> Evaluar(
        ContextoLimitesPrudenciales contexto,
        ParametrosLimitesNormativos parametros);
}
