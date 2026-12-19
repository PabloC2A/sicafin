using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Institucion;

/// <summary>
/// Parámetro financiero o de operación institucional versionado por vigencia
/// (<c>cfg_parametro_institucional</c>), desacoplado de bibliotecas jurídicas (<c>reg_articulo_norma</c>).
/// </summary>
public sealed class ParametroInstitucional
{
    private ParametroInstitucional(
        Guid parametroInstitucionalId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? referenciaOrigen,
        Guid? autorizacionId,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        ParametroInstitucionalId = parametroInstitucionalId;
        Codigo = codigo;
        Valor = valor;
        Unidad = unidad;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        ReferenciaOrigen = referenciaOrigen;
        AutorizacionId = autorizacionId;
        RegistradoPor = registradoPor;
        RegistradoEn = registradoEn;
    }

    public Guid ParametroInstitucionalId { get; }
    public string Codigo { get; }
    public long Valor { get; }
    public string Unidad { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; }
    public string? ReferenciaOrigen { get; }
    public Guid? AutorizacionId { get; }
    public Guid RegistradoPor { get; }
    public DateTimeOffset RegistradoEn { get; }

    /// <summary>Crea y valida una nueva versión de parámetro institucional.</summary>
    public static Resultado<ParametroInstitucional> Crear(
        Guid parametroInstitucionalId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? referenciaOrigen,
        Guid? autorizacionId,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        if (parametroInstitucionalId == Guid.Empty)
        {
            return Error.Funcional("E-CFG-PAR-ID", "El identificador del parámetro institucional es obligatorio.");
        }

        var codigoVal = TextoObligatorio.Validar(codigo, 200, "E-CFG-PAR-COD", "El código del parámetro");
        if (codigoVal.EsFallo)
        {
            return codigoVal.Error;
        }

        if (valor < 0)
        {
            return Error.Funcional("E-CFG-PAR-VAL", "El valor del parámetro institucional no puede ser negativo.");
        }

        var unidadVal = TextoObligatorio.Validar(unidad, 200, "E-CFG-PAR-UNI", "La unidad del parámetro");
        if (unidadVal.EsFallo)
        {
            return unidadVal.Error;
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-CFG-PAR-VIG", "La fecha de inicio de vigencia es obligatoria.");
        }

        if (vigenteHasta.HasValue && vigenteHasta.Value < vigenteDesde)
        {
            return Error.Funcional("E-CFG-PAR-VIG", "La fecha de fin de vigencia no puede ser anterior al inicio.");
        }

        string? refLimpia = null;
        if (!string.IsNullOrWhiteSpace(referenciaOrigen))
        {
            refLimpia = referenciaOrigen.Trim();
            if (refLimpia.Length > 300)
            {
                return Error.Funcional("E-CFG-PAR-REF", "La referencia de origen no puede superar 300 caracteres.");
            }
        }

        if (autorizacionId.HasValue && autorizacionId.Value == Guid.Empty)
        {
            return Error.Funcional("E-CFG-PAR-AUT", "El identificador de autorización externa no puede ser vacío.");
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional("E-CFG-PAR-USR", "El usuario que registra el parámetro es obligatorio.");
        }

        return new ParametroInstitucional(
            parametroInstitucionalId,
            codigoVal.Valor,
            valor,
            unidadVal.Valor,
            vigenteDesde,
            vigenteHasta,
            refLimpia,
            autorizacionId,
            registradoPor,
            registradoEn);
    }

    /// <summary>Reconstruye un parámetro institucional persistido en base de datos.</summary>
    public static ParametroInstitucional Reconstruir(
        Guid parametroInstitucionalId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? referenciaOrigen,
        Guid? autorizacionId,
        Guid registradoPor,
        DateTimeOffset registradoEn) =>
        new(
            parametroInstitucionalId,
            codigo,
            valor,
            unidad,
            vigenteDesde,
            vigenteHasta,
            referenciaOrigen,
            autorizacionId,
            registradoPor,
            registradoEn);
}
