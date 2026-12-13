using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;





namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>Estado de una transacción de caja y tesorería (<c>tes_transaccion.estado</c>).</summary>
public enum EstadoTransaccion
{
    Vigente,
    Revertida,
}

/// <summary>Definición normativa del tipo de transacción (<c>tes_tipo_transaccion</c>).</summary>
public sealed record TipoTransaccionDatos(
    Guid TipoId,
    string Codigo,
    string Modulo,
    string Naturaleza,
    bool AfectaEfectivo,
    bool PermitidaNorma,
    bool RequiereDobleFirma,
    Dinero MontoDobleFirma);

/// <summary>
/// Raíz de agregado de la transacción de caja y tesorería con vínculo obligatorio a su asiento
/// aprobado (<c>tes_transaccion</c>).
/// </summary>
public sealed class Transaccion
{
    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private Transaccion(
        Guid transaccionId,
        string comprobante,
        Guid? turnoId,
        Guid tipoId,
        Guid? socioId,
        Guid? proveedorId,
        string? documentoSoporte,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        Dinero valor,
        EstadoTransaccion estado,
        Guid registradoPor,
        Guid? aprobadoPor,
        Guid? solicitudAprobacionId,
        Guid? asientoId = null,
        string? hashRegistro = null)
    {
        TransaccionId = transaccionId;
        Comprobante = comprobante;
        TurnoId = turnoId;
        TipoId = tipoId;
        SocioId = socioId;
        ProveedorId = proveedorId;
        DocumentoSoporte = documentoSoporte;
        FechaContable = fechaContable;
        FechaHoraRealUtc = fechaHoraRealUtc.ToUniversalTime();
        Valor = valor;
        Estado = estado;
        RegistradoPor = registradoPor;
        AprobadoPor = aprobadoPor;
        SolicitudAprobacionId = solicitudAprobacionId;
        AsientoId = asientoId;
        HashRegistro = string.IsNullOrWhiteSpace(hashRegistro) ? CalcularHash() : hashRegistro;
    }

    /// <summary>Identificador único de la transacción.</summary>
    public Guid TransaccionId { get; }

    /// <summary>Número consecutivo de comprobante.</summary>
    public string Comprobante { get; }

    /// <summary>Turno de caja cuando la operación afecta efectivo; nulo en operaciones sin efectivo.</summary>
    public Guid? TurnoId { get; }

    /// <summary>Tipo de transacción aplicado.</summary>
    public Guid TipoId { get; }

    /// <summary>Socio titular de la operación cuando aplica.</summary>
    public Guid? SocioId { get; }

    /// <summary>Proveedor vinculado a la operación cuando aplica.</summary>
    public Guid? ProveedorId { get; }

    /// <summary>Referencia documental de respaldo.</summary>
    public string? DocumentoSoporte { get; }

    /// <summary>Fecha operativa contable de la operación.</summary>
    public DateOnly FechaContable { get; }

    /// <summary>Marca temporal UTC real del registro.</summary>
    public DateTimeOffset FechaHoraRealUtc { get; }

    /// <summary>Valor total de la transacción.</summary>
    public Dinero Valor { get; }

    /// <summary>Estado vigente o revertido de la transacción.</summary>
    public EstadoTransaccion Estado { get; private set; }

    /// <summary>Identificador del usuario humano que registra la transacción.</summary>
    public Guid RegistradoPor { get; }

    /// <summary>Usuario supervisor aprobador cuando aplica.</summary>
    public Guid? AprobadoPor { get; }

    /// <summary>Solicitud de aprobación de doble firma vinculada cuando aplica.</summary>
    public Guid? SolicitudAprobacionId { get; }

    /// <summary>Identificador del asiento contable aprobado asociado.</summary>
    public Guid? AsientoId { get; private set; }

    /// <summary>Huella SHA-256 hex minúscula sobre los campos inmutables de la transacción.</summary>
    public string HashRegistro { get; private set; }

    /// <summary>Código de estado persistido en SQLite (<c>V</c> o <c>R</c>).</summary>
    public string EstadoCodigo => Estado switch
    {
        EstadoTransaccion.Vigente => "V",
        EstadoTransaccion.Revertida => "R",
        _ => throw new InvalidOperationException("Estado de transacción no reconocido."),
    };

    /// <summary>
    /// Construye y valida una nueva transacción antes de su contabilización.
    /// Cuando el tipo exige doble firma para el monto indicado, requiere simultáneamente
    /// <paramref name="solicitudAprobacionId"/> y <paramref name="aprobadoPor"/> distinto de
    /// <paramref name="registradoPor"/> (<c>E-TES-013</c>).
    /// </summary>
    public static Resultado<Transaccion> Registrar(
        TipoTransaccionDatos tipo,
        string comprobante,
        Dinero valor,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        Guid registradoPor,
        Guid? turnoId = null,
        Guid? socioId = null,
        Guid? proveedorId = null,
        string? documentoSoporte = null,
        Guid? aprobadoPor = null,
        Guid? solicitudAprobacionId = null,
        Guid? transaccionId = null)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        if (!tipo.PermitidaNorma)
        {
            return Error.Funcional(CodigosError.Tes010, "Este tipo de operación no está permitido por la normativa vigente.");
        }

        if (tipo.AfectaEfectivo && (turnoId is null || turnoId == Guid.Empty))
        {
            return Error.Funcional(CodigosError.Tes012, "Las operaciones que afectan efectivo requieren un turno de caja abierto.");
        }

        if (valor.Centavos <= 0 || valor.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El valor de la transacción debe ser positivo.");
        }

        if (string.IsNullOrWhiteSpace(comprobante) || comprobante.Trim().Length > 200)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Ingrese un número de comprobante válido.");
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para registrar la transacción.");
        }

        var requiereDobleFirma = tipo.RequiereDobleFirma &&
            (tipo.MontoDobleFirma.Centavos == 0 || valor.Centavos >= tipo.MontoDobleFirma.Centavos);

        if (requiereDobleFirma &&
            (solicitudAprobacionId is null ||
             solicitudAprobacionId == Guid.Empty ||
             aprobadoPor is null ||
             aprobadoPor == Guid.Empty ||
             aprobadoPor == registradoPor))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La operación exige doble firma mediante una solicitud aprobada y un supervisor aprobador distinto de quien registra.");
        }

        if (aprobadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para registrar la transacción.");
        }

        if (aprobadoPor == registradoPor)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El aprobador debe ser distinto de quien registra la transacción.");
        }

        if ((socioId is not null && proveedorId is not null) ||
            turnoId == Guid.Empty ||
            socioId == Guid.Empty ||
            proveedorId == Guid.Empty ||
            solicitudAprobacionId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Verifique el titular o la solicitud de la transacción.");
        }

        var documentoLimpio = string.IsNullOrWhiteSpace(documentoSoporte) ? null : documentoSoporte.Trim();
        if (documentoLimpio is { Length: > 200 })
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El documento de soporte supera los 200 caracteres.");
        }

        var id = transaccionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la transacción no es válido.");
        }

        return new Transaccion(
            id,
            comprobante.Trim(),
            turnoId,
            tipo.TipoId,
            socioId,
            proveedorId,
            documentoLimpio,
            fechaContable,
            fechaHoraRealUtc,
            valor,
            EstadoTransaccion.Vigente,
            registradoPor,
            aprobadoPor,
            solicitudAprobacionId);
    }

    /// <summary>Reconstruye una transacción persistida validando sus invariantes mínimos.</summary>
    public static Resultado<Transaccion> Reconstruir(
        Guid transaccionId,
        string comprobante,
        Guid? turnoId,
        Guid tipoId,
        Guid? socioId,
        Guid? proveedorId,
        string? documentoSoporte,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        Dinero valor,
        EstadoTransaccion estado,
        Guid registradoPor,
        Guid? aprobadoPor,
        Guid? solicitudAprobacionId,
        Guid? asientoId,
        string hashRegistro)
    {
        if (transaccionId == Guid.Empty || tipoId == Guid.Empty || registradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los identificadores obligatorios de la transacción no son válidos.");
        }

        if (string.IsNullOrWhiteSpace(comprobante) || valor.Centavos <= 0 || valor.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El comprobante y valor de la transacción persistida son inválidos.");
        }

        if (estado is not (EstadoTransaccion.Vigente or EstadoTransaccion.Revertida))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El estado de la transacción persistida no es válido.");
        }

        if (string.IsNullOrWhiteSpace(hashRegistro))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La huella hash de la transacción persistida es obligatoria.");
        }

        return new Transaccion(
            transaccionId,
            comprobante.Trim(),
            turnoId,
            tipoId,
            socioId,
            proveedorId,
            string.IsNullOrWhiteSpace(documentoSoporte) ? null : documentoSoporte.Trim(),
            fechaContable,
            fechaHoraRealUtc,
            valor,
            estado,
            registradoPor,
            aprobadoPor,
            solicitudAprobacionId,
            asientoId,
            hashRegistro.Trim());
    }

    /// <summary>Marca la transacción vigente como revertida verificando trazabilidad y separación de funciones.</summary>
    public Resultado Revertir(
        Guid transaccionReversoId,
        Guid revertidoPor,
        Guid? aprobadoPor = null,
        Guid? solicitudAprobacionId = null)
    {
        if (Estado != EstadoTransaccion.Vigente)
        {
            return Error.Funcional(
                "E-TES-YA-REVERTIDA",
                "Solo una transacción en estado VIGENTE puede ser revertida.");
        }

        if (transaccionReversoId == Guid.Empty || transaccionReversoId == TransaccionId)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La transacción de reverso debe tener un identificador válido y distinto de la original.");
        }

        if (revertidoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para revertir la transacción.");
        }

        if (aprobadoPor is { } aprobador && (aprobador == Guid.Empty || aprobador == revertidoPor))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El supervisor que aprueba el reverso debe ser distinto de quien lo ejecuta.");
        }

        if (solicitudAprobacionId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Tes013, "La solicitud de aprobación del reverso no es válida.");
        }

        Estado = EstadoTransaccion.Revertida;
        return Resultado.Exito();
    }

    /// <summary>Vincula la transacción al asiento contable aprobado por su mismo valor y fecha.</summary>
    public Resultado Contabilizar(AsientoContable asiento)
    {
        ArgumentNullException.ThrowIfNull(asiento);

        if (Estado != EstadoTransaccion.Vigente)
        {
            return Error.Funcional(CodigosError.Tes005, "Solo puede contabilizar una transacción vigente.");
        }

        if (AsientoId is not null)
        {
            return Error.Funcional(
                CodigosError.Tes005,
                "La transacción ya se encuentra vinculada a un asiento contable.");
        }

        if (asiento.Estado != EstadoAsiento.Aprobado ||
            !asiento.Cuadra ||
            asiento.TotalDebe != Valor ||
            asiento.Fecha != FechaContable)
        {
            return Error.Funcional(
                CodigosError.Tes005,
                "La transacción debe vincularse con un asiento aprobado por su mismo valor y fecha contable.");
        }

        AsientoId = asiento.AsientoId;
        HashRegistro = CalcularHash();
        return Resultado.Exito();
    }

    private string CalcularHash()
    {
        var texto = string.Join(
            '|',
            TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            Comprobante,
            TurnoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            TipoId.ToString("D", CultureInfo.InvariantCulture),
            SocioId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            ProveedorId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            DocumentoSoporte ?? string.Empty,
            FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaHoraRealUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            Valor.Centavos.ToString(CultureInfo.InvariantCulture),
            RegistradoPor.ToString("D", CultureInfo.InvariantCulture),
            AprobadoPor?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            AsientoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            SolicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
