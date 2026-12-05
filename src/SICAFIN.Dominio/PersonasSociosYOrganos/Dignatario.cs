using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Datos de una verificación de requisito, pendientes de persistencia.</summary>
public sealed record VerificacionRequisito(
    Guid DignatarioId,
    Guid RequisitoId,
    DateOnly Fecha,
    bool Cumple,
    Guid ArchivoId,
    Guid ResponsableId,
    string? Observacion);

/// <summary>Dignatario y correspondencia de requisitos de su cargo.</summary>
public sealed class Dignatario
{
    private Dignatario(Guid dignatarioId, string cargo, Organo organo)
    {
        DignatarioId = dignatarioId;
        Cargo = cargo;
        Organo = organo;
    }

    public Guid DignatarioId { get; }
    public string Cargo { get; }
    public Organo Organo { get; }

    /// <summary>Construye la identidad y el cargo necesarios para verificar requisitos.</summary>
    public static Resultado<Dignatario> Crear(Guid dignatarioId, string cargo, Organo organo)
    {
        if (dignatarioId == Guid.Empty || organo is null || cargo is not ("PRESIDENTE" or "VICEPRESIDENTE" or "SECRETARIO" or "VOCAL" or "REPRESENTANTE_ASAMBLEA" or "REPRESENTANTE_LEGAL" or "OFICIAL_CUMPLIMIENTO"))
        {
            return Error.Funcional("E-GOB-DIGNATARIO", "Los datos del dignatario no son válidos.");
        }

        return new Dignatario(dignatarioId, cargo, organo);
    }

    /// <summary>
    /// Devuelve la categoría normativa en <c>reg_requisito_cargo.cargo</c> aplicable al dignatario,
    /// o <c>null</c> si su cargo u órgano no requiere verificación en <c>reg_requisito_cargo</c>.
    /// </summary>
    public string? CargoRequisitoAplicable()
    {
        if (Cargo == "REPRESENTANTE_LEGAL")
        {
            return "REPRESENTANTE_LEGAL";
        }

        if (Organo.Tipo is TipoOrgano.Directivo or TipoOrgano.Control
            && Cargo is "PRESIDENTE" or "VICEPRESIDENTE" or "SECRETARIO" or "VOCAL")
        {
            return "VOCAL";
        }

        return null;
    }

    /// <summary>Verifica correspondencia, vigencia y observación con respaldo y fecha explícitos.</summary>
    public Resultado<VerificacionRequisito> VerificarRequisito(
        RequisitoCargo requisito, bool cumple, ArchivoDigital respaldo, DateOnly fecha, Guid responsableId, string? observacion)
    {
        if (requisito is null || respaldo is null || responsableId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-VERIFICACION", "El requisito, respaldo y responsable son obligatorios.");
        }

        var cargoAplicable = CargoRequisitoAplicable();
        if (cargoAplicable is null
            || requisito.Cargo != cargoAplicable
            || requisito.VigenteDesde > fecha
            || (requisito.VigenteHasta is not null && requisito.VigenteHasta < fecha))
        {
            return Error.Funcional("E-GOB-001", "El requisito no corresponde al cargo del dignatario o no está vigente a la fecha.");
        }

        var validacion = VerificadorRequisitosCargo.ValidarObservacion(cumple, observacion);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        if (observacion is not null && observacion.EnumerateRunes().Count() > 2000)
        {
            return Error.Funcional("E-GOB-OBSERVACION", "La observación no debe superar los 2000 caracteres.");
        }

        return new VerificacionRequisito(DignatarioId, requisito.RequisitoId, fecha, cumple, respaldo.ArchivoId, responsableId, observacion);
    }
}
