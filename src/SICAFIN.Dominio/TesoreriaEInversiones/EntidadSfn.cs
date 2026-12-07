using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.TesoreriaEInversiones;

/// <summary>
/// Entidad del Sistema Financiero Nacional donde la caja mantiene cuentas o inversiones
/// (<c>tes_entidad_sfn</c>; <c>SCRUM-98</c> / <c>CU-D9.1</c>).
/// </summary>
public sealed class EntidadSfn
{
    public const string TipoBanco = "BANCO";
    public const string TipoCooperativa = "COOPERATIVA";
    public const string TipoMutualista = "MUTUALISTA";
    public const int LongitudMaximaCodigo = 10;
    public const string CodigoErrorDatos = "E-TES-ENTIDAD-DATOS";

    private EntidadSfn(
        Guid entidadSfnId,
        Guid personaId,
        string tipo,
        string codigoEntidad)
    {
        EntidadSfnId = entidadSfnId;
        PersonaId = personaId;
        Tipo = tipo;
        CodigoEntidad = codigoEntidad;
    }

    /// <summary>Identificador único de la entidad financiera (<c>tes_entidad_sfn.entidad_sfn_id</c>).</summary>
    public Guid EntidadSfnId { get; }

    /// <summary>Persona jurídica asociada en <c>per_persona</c>.</summary>
    public Guid PersonaId { get; }

    /// <summary>Tipo de entidad (<c>BANCO</c>, <c>COOPERATIVA</c> o <c>MUTUALISTA</c>).</summary>
    public string Tipo { get; }

    /// <summary>Código oficial corto de la entidad financiera (máximo 10 caracteres).</summary>
    public string CodigoEntidad { get; }

    /// <summary>Crea una entidad financiera validando sus invariantes normativas y de esquema.</summary>
    public static Resultado<EntidadSfn> Crear(
        Guid personaId,
        string tipo,
        string codigoEntidad,
        Guid? entidadSfnId = null)
    {
        if (personaId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La persona jurídica de la entidad financiera es obligatoria.");
        }

        if (entidadSfnId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la entidad financiera no es válido.");
        }

        var tipoRes = NormalizarTipo(tipo);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        var codigoRes = NormalizarCodigo(codigoEntidad);
        if (codigoRes.EsFallo)
        {
            return codigoRes.Error;
        }

        return new EntidadSfn(
            entidadSfnId ?? Guid.CreateVersion7(),
            personaId,
            tipoRes.Valor,
            codigoRes.Valor);
    }

    /// <summary>Reconstruye una entidad financiera desde almacenamiento confiable.</summary>
    public static EntidadSfn Reconstruir(
        Guid entidadSfnId,
        Guid personaId,
        string tipo,
        string codigoEntidad) =>
        new(entidadSfnId, personaId, tipo, codigoEntidad);

    /// <summary>Actualiza el tipo o el código oficial de la entidad financiera (<c>CA-3</c>).</summary>
    public Resultado<EntidadSfn> Actualizar(string? tipo, string? codigoEntidad)
    {
        var tipoNormalizado = string.IsNullOrWhiteSpace(tipo)
            ? Resultado<string>.Exito(Tipo)
            : NormalizarTipo(tipo);
        if (tipoNormalizado.EsFallo)
        {
            return tipoNormalizado.Error;
        }

        var codigoNormalizado = string.IsNullOrWhiteSpace(codigoEntidad)
            ? Resultado<string>.Exito(CodigoEntidad)
            : NormalizarCodigo(codigoEntidad);
        if (codigoNormalizado.EsFallo)
        {
            return codigoNormalizado.Error;
        }

        return new EntidadSfn(EntidadSfnId, PersonaId, tipoNormalizado.Valor, codigoNormalizado.Valor);
    }

    private static Resultado<string> NormalizarTipo(string? tipo) =>
        (tipo?.Trim().ToUpperInvariant()) switch
        {
            TipoBanco => TipoBanco,
            TipoCooperativa => TipoCooperativa,
            TipoMutualista => TipoMutualista,
            _ => Error.Funcional(
                CodigoErrorDatos,
                "El tipo de entidad financiera debe ser BANCO, COOPERATIVA o MUTUALISTA."),
        };

    private static Resultado<string> NormalizarCodigo(string? codigoEntidad)
    {
        var limpio = codigoEntidad?.Trim() ?? string.Empty;
        if (limpio.Length == 0 || limpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"El código de entidad financiera debe tener entre 1 y {LongitudMaximaCodigo} caracteres.");
        }

        return limpio;
    }
}
