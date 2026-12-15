using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.GestionDocumental;

/// <summary>Ámbito operativo de una política o manual institucional.</summary>
public enum AmbitoPolitica
{
    Credito,
    Captaciones,
    Tesoreria,
    Contabilidad,
    Pla,
    Operacion,
    General
}

/// <summary>Estado de ciclo de vida de una política institucional.</summary>
public enum EstadoPoliticaInstitucional
{
    Activa,
    Inactiva
}

/// <summary>
/// Política o manual institucional independiente del módulo PLA y de actas de gobierno
/// (<c>doc_politica_institucional</c>).
/// </summary>
public sealed class PoliticaInstitucional
{
    private PoliticaInstitucional(
        Guid politicaId,
        string codigo,
        AmbitoPolitica ambito,
        string nombre,
        EstadoPoliticaInstitucional estado)
    {
        PoliticaId = politicaId;
        Codigo = codigo;
        Ambito = ambito;
        Nombre = nombre;
        Estado = estado;
    }

    public Guid PoliticaId { get; }
    public string Codigo { get; }
    public AmbitoPolitica Ambito { get; }
    public string Nombre { get; }
    public EstadoPoliticaInstitucional Estado { get; }

    public static Resultado<PoliticaInstitucional> Crear(
        Guid politicaId,
        string codigo,
        AmbitoPolitica ambito,
        string nombre)
    {
        if (politicaId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-POL-ID", "El identificador de la política es obligatorio.");
        }

        var codVal = TextoObligatorio.Validar(codigo, 80, "E-DOC-POL-COD", "El código de la política");
        if (codVal.EsFallo)
        {
            return codVal.Error;
        }

        var nomVal = TextoObligatorio.Validar(nombre, 200, "E-DOC-POL-NOM", "El nombre de la política");
        if (nomVal.EsFallo)
        {
            return nomVal.Error;
        }

        return new PoliticaInstitucional(
            politicaId,
            codVal.Valor.ToUpperInvariant(),
            ambito,
            nomVal.Valor,
            EstadoPoliticaInstitucional.Activa);
    }

    public static PoliticaInstitucional Reconstruir(
        Guid politicaId,
        string codigo,
        AmbitoPolitica ambito,
        string nombre,
        EstadoPoliticaInstitucional estado) =>
        new(politicaId, codigo, ambito, nombre, estado);

    public static string AmbitoASql(AmbitoPolitica ambito) => ambito switch
    {
        AmbitoPolitica.Credito => "CREDITO",
        AmbitoPolitica.Captaciones => "CAPTACIONES",
        AmbitoPolitica.Tesoreria => "TESORERIA",
        AmbitoPolitica.Contabilidad => "CONTABILIDAD",
        AmbitoPolitica.Pla => "PLA",
        AmbitoPolitica.Operacion => "OPERACION",
        AmbitoPolitica.General => "GENERAL",
        _ => throw new ArgumentOutOfRangeException(nameof(ambito), ambito, "Ámbito de política no soportado.")
    };

    public static AmbitoPolitica AmbitoDesdeSql(string valor) => valor switch
    {
        "CREDITO" => AmbitoPolitica.Credito,
        "CAPTACIONES" => AmbitoPolitica.Captaciones,
        "TESORERIA" => AmbitoPolitica.Tesoreria,
        "CONTABILIDAD" => AmbitoPolitica.Contabilidad,
        "PLA" => AmbitoPolitica.Pla,
        "OPERACION" => AmbitoPolitica.Operacion,
        "GENERAL" => AmbitoPolitica.General,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Ámbito de política no reconocido.")
    };

    public static string EstadoASql(EstadoPoliticaInstitucional estado) => estado switch
    {
        EstadoPoliticaInstitucional.Activa => "ACTIVA",
        EstadoPoliticaInstitucional.Inactiva => "INACTIVA",
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de política no soportado.")
    };

    public static EstadoPoliticaInstitucional EstadoDesdeSql(string valor) => valor switch
    {
        "ACTIVA" => EstadoPoliticaInstitucional.Activa,
        "INACTIVA" => EstadoPoliticaInstitucional.Inactiva,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Estado de política no reconocido.")
    };
}

/// <summary>
/// Versión fechada y auditable de una política institucional (<c>doc_version_politica</c>).
/// </summary>
public sealed class VersionPoliticaInstitucional
{
    private VersionPoliticaInstitucional(
        Guid versionPoliticaId,
        Guid politicaId,
        int numeroVersion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? autorizacionId,
        Guid? archivoId,
        string? resumenCambios,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        VersionPoliticaId = versionPoliticaId;
        PoliticaId = politicaId;
        NumeroVersion = numeroVersion;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        AutorizacionId = autorizacionId;
        ArchivoId = archivoId;
        ResumenCambios = resumenCambios;
        RegistradoPor = registradoPor;
        RegistradoEn = registradoEn;
    }

    public Guid VersionPoliticaId { get; }
    public Guid PoliticaId { get; }
    public int NumeroVersion { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; }
    public Guid? AutorizacionId { get; }
    public Guid? ArchivoId { get; }
    public string? ResumenCambios { get; }
    public Guid RegistradoPor { get; }
    public DateTimeOffset RegistradoEn { get; }

    public static Resultado<VersionPoliticaInstitucional> Crear(
        Guid versionPoliticaId,
        Guid politicaId,
        int numeroVersion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? autorizacionId,
        Guid? archivoId,
        string? resumenCambios,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        if (versionPoliticaId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-VPOL-ID", "El identificador de la versión de política es obligatorio.");
        }

        if (politicaId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-VPOL-POL", "El identificador de la política es obligatorio.");
        }

        if (numeroVersion < 1)
        {
            return Error.Funcional("E-DOC-VPOL-NUM", "El número de versión debe ser mayor o igual a 1.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-DOC-VPOL-VIG", "La fecha de inicio de vigencia es obligatoria.");
        }

        if (vigenteHasta.HasValue && vigenteHasta.Value < vigenteDesde)
        {
            return Error.Funcional("E-DOC-VPOL-VIG", "La fecha de fin de vigencia no puede ser anterior al inicio.");
        }

        if (autorizacionId.HasValue && autorizacionId.Value == Guid.Empty)
        {
            return Error.Funcional("E-DOC-VPOL-AUT", "El identificador de autorización externa no puede ser vacío.");
        }

        if (archivoId.HasValue && archivoId.Value == Guid.Empty)
        {
            return Error.Funcional("E-DOC-VPOL-ARC", "El identificador de archivo digital no puede ser vacío.");
        }

        string? resumenLimpio = null;
        if (!string.IsNullOrWhiteSpace(resumenCambios))
        {
            resumenLimpio = resumenCambios.Trim();
            if (resumenLimpio.Length > 1000)
            {
                return Error.Funcional("E-DOC-VPOL-RES", "El resumen de cambios no puede superar 1000 caracteres.");
            }
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional("E-DOC-VPOL-USR", "El usuario que registra la versión es obligatorio.");
        }

        return new VersionPoliticaInstitucional(
            versionPoliticaId,
            politicaId,
            numeroVersion,
            vigenteDesde,
            vigenteHasta,
            autorizacionId,
            archivoId,
            resumenLimpio,
            registradoPor,
            registradoEn);
    }

    public static VersionPoliticaInstitucional Reconstruir(
        Guid versionPoliticaId,
        Guid politicaId,
        int numeroVersion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? autorizacionId,
        Guid? archivoId,
        string? resumenCambios,
        Guid registradoPor,
        DateTimeOffset registradoEn) =>
        new(
            versionPoliticaId,
            politicaId,
            numeroVersion,
            vigenteDesde,
            vigenteHasta,
            autorizacionId,
            archivoId,
            resumenCambios,
            registradoPor,
            registradoEn);
}
